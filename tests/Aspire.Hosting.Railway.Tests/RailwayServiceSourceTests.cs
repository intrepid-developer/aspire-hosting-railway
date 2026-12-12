using System.Text;
using System.Text.Json.Nodes;

namespace Aspire.Hosting.Railway.Tests;

public class RailwayServiceSourceTests
{
    [Fact]
    public async Task Function_UsesAspireExecutableAndVolumeBindingWithoutSourceInPlan()
    {
        var builder = TestAppBuilder.CreatePublish();
        var railway = builder.AddRailwayEnvironment("railway");
        builder.AddExecutable("api", "bun", ".", "run", "api.ts")
            .WithHttpEndpoint(env: "PORT")
            .WithExternalHttpEndpoints()
            .WithVolume("data", "/data", "DATA_DIR")
            .PublishAsRailwayService(s => s.FunctionSourcePath = "api.ts");

        using var app = builder.Build();
        await TestAppBuilder.ExecuteBeforeStartHooksAsync(app);
        var plan = RailwayPlanBuilder.Create(TestAppBuilder.GetModel(app), railway.Resource, "Production");
        var entry = Assert.Single(plan.Services);
        Assert.Null(entry.Image);
        Assert.Null(entry.StartCommand);
        Assert.Equal("api.ts", entry.FunctionSourcePath);
        Assert.Equal("/data", entry.VolumeMountPath);
        Assert.Equal("/data", entry.Environment["DATA_DIR"]);

        var handler = NewService();
        handler.Enqueue("functionRuntime", """
            {"data":{"functionRuntime":{"latestVersion":{"image":"ghcr.io/railwayapp/function-bun:1.4.0"}}}}
            """);
        handler.Enqueue("environment", GraphQLFixtures.EnvironmentVolumeInstancesEmpty);
        handler.Enqueue("volumeCreate", """{"data":{"volumeCreate":{"id":"vol_placeholder"}}}""");
        handler.Enqueue("environment", Volume("/data"));
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("variableCollectionUpsert", GraphQLFixtures.ScalarSuccess);
        GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        var request = GraphQLFixtures.CreateRequest(includeApiImage: false);
        request.FunctionCommands["api"] = "./run.sh c291cmNl";
        var state = new MemoryDeploymentStateManager();
        var result = await Apply(handler, plan, request, state);
        Assert.Equal("instance_placeholder", result.VolumeInstanceIds["api"]);
        var update = Input(handler, "serviceInstanceUpdate");
        Assert.Equal(request.FunctionCommands["api"], update["startCommand"]!.GetValue<string>());
        Assert.Equal("ghcr.io/railwayapp/function-bun:1.4.0", update["source"]!["image"]!.GetValue<string>());
        Assert.Equal("/data", Input(handler, "volumeCreate")["mountPath"]!.GetValue<string>());
        Assert.Equal(0, handler.Count("environmentStageChanges"));
        Assert.DoesNotContain("c291cmNl", RailwayPlanBuilder.ToJson(plan));
        var snapshot = await RailwayDeploymentStateStore.LoadAsync(state, "railway", "production", default);
        Assert.Equal("vol_placeholder", snapshot.VolumeIds["api"]);

        entry.FunctionRuntimeVersion = "1.4.0";
        handler.Enqueue("project", GraphQLFixtures.ProjectWithApi);
        handler.Enqueue("serviceInstance", """
            {"data":{"serviceInstance":{"source":{"image":"ghcr.io/railwayapp/function-bun:1.4.0"}}}}
            """);
        handler.Enqueue("environment", Volume("/data"));
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("variableCollectionUpsert", GraphQLFixtures.ScalarSuccess);
        GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        await Apply(handler, plan, request, state);
        Assert.Equal(1, handler.Count("volumeCreate"));
        Assert.Equal(1, handler.Count("functionRuntime"));
        Assert.Equal(1, handler.Count("serviceCreate"));
    }

    [Theory]
    [InlineData("../api.ts")]
    [InlineData("code/../api.ts")]
    [InlineData("/tmp/api.ts")]
    [InlineData("C:\\tmp\\api.ts")]
    [InlineData(".env")]
    public void Function_RejectsUntrustedPaths(string path) =>
        Assert.Throws<InvalidOperationException>(() => RailwayFunction.ValidatePath(path));

    [Fact]
    public async Task Function_ChecksFinalCommandSizeAndEncoding()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(directory.FullName, "api.ts");
            await File.WriteAllTextAsync(file, "console.log(42)");
            var command = await RailwayFunction.ReadCommandAsync(directory.FullName, "api.ts", default);
            Assert.Equal("./run.sh " + Convert.ToBase64String(Encoding.UTF8.GetBytes("console.log(42)")), command);
            await File.WriteAllTextAsync(file, new string('x', 72 * 1024));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                RailwayFunction.ReadCommandAsync(directory.FullName, "api.ts", default));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task Function_DoesNotEchoSourceOnGraphQLError()
    {
        var handler = NewService();
        handler.Enqueue("serviceInstanceUpdate", """{"errors":[{"message":"bad command ./run.sh c291cmNl"}]}""");
        var request = GraphQLFixtures.CreateRequest(includeApiImage: false);
        request.FunctionCommands["api"] = "./run.sh c291cmNl";
        var plan = GraphQLFixtures.CreatePlan(includeApi: false);
        plan.Services.Add(new() { Name = "api", FunctionSourcePath = "api.ts", FunctionRuntimeVersion = "1.4.0" });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Apply(handler, plan, request));
        Assert.DoesNotContain("c291cmNl", error.ToString());
        Assert.Equal(1, handler.Count("serviceInstanceUpdate"));
    }

    [Fact]
    public async Task GitHub_ManagesOnlySpecifiedTriggerAndBuildSettings()
    {
        var handler = NewService();
        handler.Enqueue("serviceInstanceAutoDeployStatus", """
            {"data":{"serviceInstanceAutoDeployStatus":{"enabled":false,"canEnable":true}}}
            """);
        handler.Enqueue("serviceInstanceAutoDeployUpdate", """
            {"data":{"serviceInstanceAutoDeployUpdate":{"enabled":true}}}
            """);
        handler.Enqueue("deploymentTriggers", """
            {"data":{"deploymentTriggers":{"pageInfo":{"hasNextPage":false},"edges":[
              {"node":{"id":"trigger_placeholder","repository":"example/api","branch":"main","checkSuites":false}}
            ]}}}
            """);
        handler.Enqueue("deploymentTriggerUpdate", """
            {"data":{"deploymentTriggerUpdate":{"id":"trigger_placeholder","repository":"example/api","branch":"main","checkSuites":true}}}
            """);
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        GraphQLFixtures.EnqueueSuccessfulDeployment(handler);
        var plan = GraphQLFixtures.CreatePlan(includeApi: false);
        plan.Services.Add(new()
        {
            Name = "api", GitHubRepository = "example/api", Branch = "main", WaitForChecks = true,
            AutoDeploy = true, WatchPatterns = ["/api/**"], DockerfilePath = "api/Dockerfile",
            RailwayConfigFile = "/api/railway.toml", IPv6EgressEnabled = false, AutoInstrumentationEnabled = true
        });
        await Apply(handler, plan, GraphQLFixtures.CreateRequest(includeApiImage: false));

        var create = Input(handler, "serviceCreate");
        Assert.Equal("main", create["branch"]!.GetValue<string>());
        Assert.Null(create["kind"]);
        Assert.Equal("example/api", create["source"]!["repo"]!.GetValue<string>());
        var update = Input(handler, "serviceInstanceUpdate");
        Assert.True(update["tracingEnabled"]!.GetValue<bool>());
        Assert.True(update["autoInstrumentationEnabled"]!.GetValue<bool>());
        Assert.False(update["ipv6EgressEnabled"]!.GetValue<bool>());
        Assert.Equal("api/Dockerfile", update["dockerfilePath"]!.GetValue<string>());
        Assert.Equal("/api/**", update["watchPatterns"]![0]!.GetValue<string>());
        var trigger = Input(handler, "deploymentTriggerUpdate");
        Assert.True(trigger["checkSuites"]!.GetValue<bool>());
        Assert.False(trigger.AsObject().ContainsKey("branch"));
        Assert.True(Input(handler, "serviceInstanceAutoDeployUpdate")["enabled"]!.GetValue<bool>());
    }

    [Theory]
    [InlineData("main", null)]
    [InlineData(null, false)]
    public void GitHub_DisabledAutoDeployHasNoTrigger(string? branch, bool? checks) =>
        Assert.Throws<InvalidOperationException>(() => RailwayServiceComputeSettings.Validate(new()
        {
            Name = "api", GitHubRepository = "example/api", AutoDeploy = false,
            Branch = branch, WaitForChecks = checks
        }));

    [Fact]
    public async Task GitHub_RefusesToReplaceDifferentRepository()
    {
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("project", GraphQLFixtures.ProjectWithApi);
        handler.Enqueue("serviceInstance", """{"data":{"serviceInstance":{"source":{"repo":"example/other"}}}}""");
        var plan = GraphQLFixtures.CreatePlan(includeApi: false, adoptExisting: true);
        plan.Services.Add(new() { Name = "api", GitHubRepository = "example/api" });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Apply(handler, plan,
            GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId)));
        Assert.Contains("different source", error.Message);
        Assert.Equal(["project", "serviceInstance"], handler.Operations);
    }

    [Theory]
    [InlineData("/data", 2)]
    [InlineData("relative", 1)]
    [InlineData("/var/../etc", 1)]
    [InlineData("/", 1)]
    public void Volume_RejectsInvalidMountsAndScaling(string target, int replicas) =>
        Assert.Throws<InvalidOperationException>(() =>
            RailwayServiceComputeSettings.Validate(new() { Name = "api", VolumeMountPath = target, Replicas = replicas }));

    [Fact]
    public async Task Volume_RefusesToReplaceExistingMountOnLaterPage()
    {
        var handler = NewService();
        handler.Enqueue("environment", GraphQLFixtures.EnvironmentVolumeInstancesPage([], true, "next"));
        handler.Enqueue("environment", Volume("/other"));
        var plan = GraphQLFixtures.CreatePlan();
        plan.Services[0].VolumeMountPath = "/data";
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Apply(handler, plan, GraphQLFixtures.CreateRequest()));
        Assert.Contains("does not match", error.Message);
        Assert.Equal(0, handler.Count("volumeCreate"));
        Assert.Equal(0, handler.Count("serviceInstanceUpdate"));
    }

    private static ScriptedGraphQLHandler NewService()
    {
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("projectCreate", GraphQLFixtures.ProjectCreate);
        handler.Enqueue("serviceCreate", GraphQLFixtures.ServiceCreateApi);
        return handler;
    }

    private static string Volume(string path)
    {
        var data = JsonNode.Parse(GraphQLFixtures.EnvironmentVolumeInstances(("instance_placeholder", GraphQLFixtures.ApiServiceId)))!;
        var node = data["data"]!["environment"]!["volumeInstances"]!["edges"]![0]!["node"]!;
        node["mountPath"] = path;
        node["isPendingDeletion"] = false;
        return data.ToJsonString();
    }

    private static JsonNode Input(ScriptedGraphQLHandler handler, string operation) =>
        JsonNode.Parse(handler.Bodies[handler.Operations.IndexOf(operation)])!["variables"]!["input"]!;

    private static Task<RailwayApplyResult> Apply(ScriptedGraphQLHandler handler, RailwayPlan plan,
        RailwayApplyRequest request, MemoryDeploymentStateManager? state = null) =>
        GraphQLFixtures.CreateApplyService(handler).ApplyAsync(plan, request, new RecordingReportingStep(), state);
}
