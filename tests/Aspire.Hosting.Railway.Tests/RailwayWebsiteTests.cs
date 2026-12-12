using System.Text.Json;
using System.Text.Json.Nodes;

using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Pipelines;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspire.Hosting.Railway.Tests;

public class RailwayWebsiteTests
{
    [Fact]
    public async Task Website_DeploysGitHubSourceWithoutImageOrRegistry_AndAdoptsOnRepeat()
    {
        var builder = TestAppBuilder.CreatePublish();
        builder.Configuration["RAILWAY_TOKEN"] = GraphQLFixtures.Token;
        var railway = builder.AddRailwayEnvironment("railway");
        builder.AddExecutable("api", "npm", ".", "run", "dev")
            .WithHttpEndpoint(targetPort: 5173)
            .WithExternalHttpEndpoints()
            .PublishAsRailwayService(s =>
            {
                s.WebsiteRepository = "example/site";
                s.RootDirectory = "/web";
                s.BuildCommand = "npm run build";
            });

        using var app = builder.Build();
        await TestAppBuilder.ExecuteBeforeStartHooksAsync(app);
        var model = TestAppBuilder.GetModel(app);
        var plan = RailwayPlanBuilder.Create(model, railway.Resource, "Production");
        var site = Assert.Single(plan.Services);
        Assert.Null(site.Image);
        Assert.Null(site.TargetPort);
        Assert.Equal("example/site", site.WebsiteRepository);
        Assert.DoesNotContain(GraphQLFixtures.Token, RailwayPlanBuilder.ToJson(plan));

        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("projectCreate", GraphQLFixtures.ProjectCreate);
        handler.Enqueue("serviceCreate", GraphQLFixtures.ServiceCreateApi);
        var existing = JsonNode.Parse(GraphQLFixtures.ProjectWithApi)!;
        existing["data"]!["project"]!["services"]!["edges"]![0]!["node"]!["kind"] = "WEBSITE";
        handler.Enqueue("project", existing.ToJsonString());
        handler.Enqueue("serviceInstance", """{"data":{"serviceInstance":{"source":{"repo":"example/site"}}}}""");
        for (var i = 0; i < 2; i++)
        {
            handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
            handler.Enqueue("domains", GraphQLFixtures.DomainsWithService);
            GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        }

        var state = new MemoryDeploymentStateManager();
        using var provider = new ServiceCollection()
            .AddSingleton(model)
            .AddSingleton<IHostEnvironment>(new FakeHostEnvironment())
            .AddSingleton<IDeploymentStateManager>(state)
            .AddSingleton(new RailwayGraphQLClient(new HttpClient(handler)))
            .BuildServiceProvider();
        var context = RailwayGraphQLApplyTests.CreatePipelineContext(model, provider);
        await railway.Resource.DeployAsync(context);
        await railway.Resource.DeployAsync(context);

        Assert.Equal(1, handler.Count("serviceCreate"));
        Assert.Equal(0, handler.Count("environmentStageChanges"));
        Assert.Equal(0, handler.Count("serviceDomainCreate"));
        Assert.Equal(2, handler.Count("serviceInstanceDeployV2"));
        using var create = JsonDocument.Parse(handler.Bodies[handler.Operations.IndexOf("serviceCreate")]);
        var input = create.RootElement.GetProperty("variables").GetProperty("input");
        Assert.Equal("WEBSITE", input.GetProperty("kind").GetString());
        Assert.Equal(GraphQLFixtures.ProductionEnvironmentId, input.GetProperty("environmentId").GetString());
        Assert.Equal("example/site", input.GetProperty("source").GetProperty("repo").GetString());
        Assert.All(GraphQLFixtures.GetServiceInstanceUpdateVariables(handler.Bodies), variables =>
        {
            var update = variables.GetProperty("input");
            Assert.Equal("/web", update.GetProperty("rootDirectory").GetString());
            Assert.Equal("npm run build", update.GetProperty("buildCommand").GetString());
            Assert.Equal("example/site", update.GetProperty("source").GetProperty("repo").GetString());
            Assert.DoesNotContain("image", update.GetRawText());
        });
    }

    [Fact]
    public async Task Website_InMixedPlan_RegistryCredentialsOnlyGoToTheImageService()
    {
        var plan = GraphQLFixtures.CreatePlan();
        plan.Services.Add(new RailwayPlanService { Name = "site", WebsiteRepository = "example/site" });
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("projectCreate", GraphQLFixtures.ProjectCreate);
        handler.Enqueue("serviceCreate", GraphQLFixtures.ServiceCreateApi);
        GraphQLFixtures.EnqueueRegistryCredentials(handler);
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("variableCollectionUpsert", GraphQLFixtures.ScalarSuccess);
        GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        handler.Enqueue("serviceCreate", """{"data":{"serviceCreate":{"id":"site_placeholder","name":"site"}}}""");
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        GraphQLFixtures.EnqueueGeneratedServiceDomainCreate(handler);
        GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        var request = GraphQLFixtures.CreateRequest();
        request.ExternalHttpServices.Add("site");
        await GraphQLFixtures.CreateApplyService(handler).ApplyAsync(plan, request, new RecordingReportingStep(), null);

        Assert.Equal(1, handler.Count("environmentStageChanges"));
        Assert.Equal(1, handler.Count("environmentPatchCommit"));
        Assert.DoesNotContain("site_placeholder", handler.Bodies[handler.Operations.IndexOf("environmentStageChanges")]);
        Assert.DoesNotContain("\"kind\"", handler.Bodies[handler.Operations.IndexOf("serviceCreate")]);
        Assert.DoesNotContain("\"targetPort\"", handler.Bodies[handler.Operations.IndexOf("serviceDomainCreate")]);
        Assert.Equal(2, handler.Count("serviceInstanceDeployV2"));
    }

    [Theory]
    [InlineData("serviceInstanceUpdate", """{"serviceInstanceUpdate":false}""")]
    [InlineData("serviceInstanceDeployV2", """{"serviceInstanceDeployV2":""}""")]
    [InlineData("serviceInstanceDeployV2", "{}")]
    [InlineData("serviceDelete", """{"serviceDelete":false}""")]
    public void ScalarMutations_RequireAnAffirmativeResult(string operation, string payload)
    {
        var response = new RailwayGraphQLResponse<JsonElement> { Data = JsonSerializer.Deserialize<JsonElement>(payload) };
        Assert.Contains(operation, Assert.Throws<InvalidOperationException>(() =>
            RailwayGraphQLClient.ThrowIfFailed(response, operation)).Message);
    }

    [Fact]
    public async Task Website_CannotSilentlyConvertAnExistingService()
    {
        var plan = GraphQLFixtures.CreatePlan();
        plan.Services[0].Image = null;
        plan.Services[0].WebsiteRepository = "example/site";
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("project", GraphQLFixtures.ProjectWithApi);
        var request = GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GraphQLFixtures.CreateApplyService(handler).ApplyAsync(plan, request, new RecordingReportingStep(), null));
        Assert.Contains("different service kind", error.Message);
        Assert.Equal(["project"], handler.Operations);
    }

    [Theory]
    [InlineData("https://user:password@example.com/owner/site")]
    [InlineData("owner/repo/extra")]
    [InlineData(" ")]
    public void Website_RejectsMalformedOrCredentialBearingRepositories(string repository)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            RailwayServiceComputeSettings.Validate(new() { Name = "api", WebsiteRepository = repository }));
        Assert.DoesNotContain("password", error.Message);
    }

    [Fact]
    public void Website_RejectsContainerSettingsAndMissingExternalEndpoint()
    {
        var site = new RailwayPlanService { Name = "api", WebsiteRepository = "example/site", Replicas = 2 };
        Assert.Throws<InvalidOperationException>(() => RailwayServiceComputeSettings.Validate(site));
        site.Replicas = null;
        site.Image = "nginx";
        Assert.Throws<InvalidOperationException>(() => RailwayServiceComputeSettings.Validate(site));

        var builder = TestAppBuilder.CreatePublish();
        var railway = builder.AddRailwayEnvironment("railway");
        builder.AddContainer("api", "nginx").PublishAsRailwayService(s => s.WebsiteRepository = "example/site");
        using var app = builder.Build();
        Assert.Contains("WithExternalHttpEndpoints", Assert.Throws<InvalidOperationException>(() =>
            RailwayPlanBuilder.Create(TestAppBuilder.GetModel(app), railway.Resource, "Production")).Message);
    }
}
