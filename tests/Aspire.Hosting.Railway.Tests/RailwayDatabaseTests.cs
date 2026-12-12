using System.Text.Json;

using Aspire.Hosting.ApplicationModel;

namespace Aspire.Hosting.Railway.Tests;

public class RailwayDatabaseTests
{
    [Fact]
    public void LocalServers_KeepAspireConnectionStrings()
    {
        var builder = TestAppBuilder.CreateRun();
        var mysql = builder.AddMySql("mysql").PublishAsRailwayMySql();
        var mongo = builder.AddMongoDB("mongo").PublishAsRailwayMongoDB();

        Assert.False(mysql.Resource.TryGetLastAnnotation<ConnectionStringRedirectAnnotation>(out _));
        Assert.False(mongo.Resource.TryGetLastAnnotation<ConnectionStringRedirectAnnotation>(out _));
    }

    [Fact]
    public void Publish_UsesOfficialTemplatesAndPrivateReferences()
    {
        var builder = TestAppBuilder.CreatePublish();
        var railway = builder.AddRailwayEnvironment("railway");
        var mysql = builder.AddMySql("mysql").PublishAsRailwayMySql(s => s.Region = RailwayRegion.UsWest2);
        var mongo = builder.AddMongoDB("mongo").PublishAsRailwayMongoDB();
        builder.AddTestProject().WithReference(mysql.AddDatabase("catalog")).WithReference(mongo);
        builder.AddContainer("worker", "nginx").WithReference(mysql).WithReference(mongo);

        using var app = builder.Build();
        var plan = RailwayPlanBuilder.Create(TestAppBuilder.GetModel(app), railway.Resource, "Production");
        Assert.Equal(2, plan.ManagedServices.Count);
        Assert.Equal(2, plan.Services.Count);
        Assert.Equal("us-west2", Assert.Single(plan.ManagedServices, m => m.TemplateCode == "mysql").Region);
        Assert.Null(Assert.Single(plan.ManagedServices, m => m.TemplateCode == "mongo").Region);
        var api = Assert.Single(plan.Services, s => s.Name == "api");
        var worker = Assert.Single(plan.Services, s => s.Name == "worker");
        Assert.Equal("Server=${{mysql.MYSQLHOST}};Port=${{mysql.MYSQLPORT}};User ID=${{mysql.MYSQLUSER}};" +
            "Password=${{mysql.MYSQLPASSWORD}};Database=${{mysql.MYSQLDATABASE}}", api.Environment["ConnectionStrings__catalog"]);
        Assert.Equal("${{mysql.MYSQL_URL}}", worker.Environment["ConnectionStrings__mysql"]);
        Assert.All(plan.Services, s => Assert.Equal("${{mongo.MONGO_URL}}", s.Environment["ConnectionStrings__mongo"]));
        Assert.DoesNotContain("mysql-password", RailwayPlanBuilder.ToJson(plan));
    }

    [Theory]
    [InlineData("mysql", "MySQL", "MYSQL_URL")]
    [InlineData("mongo", "MongoDB", "MONGO_URL")]
    public async Task Apply_ResolvesTemplateNameAndId_OnlyCreatesAndSetsRegionOnce(
        string code, string liveName, string variable)
    {
        var builder = TestAppBuilder.CreatePublish();
        var railway = builder.AddRailwayEnvironment("railway");
        var api = builder.AddContainer("api", "nginx");
        if (code == "mysql")
        {
            api.WithReference(builder.AddMySql("data").PublishAsRailwayMySql(s => s.Region = RailwayRegion.UsWest2));
        }
        else
        {
            api.WithReference(builder.AddMongoDB("data").PublishAsRailwayMongoDB(s => s.Region = RailwayRegion.UsWest2));
        }

        using var app = builder.Build();
        var plan = RailwayPlanBuilder.Create(TestAppBuilder.GetModel(app), railway.Resource, "Production");
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("projectCreate", GraphQLFixtures.ProjectCreate);
        handler.Enqueue("template", JsonSerializer.Serialize(new
        {
            data = new { template = new { id = "tpl_placeholder", code, serializedConfig = new { services = new { data = new { } } } } }
        }));
        handler.Enqueue("templateDeployV2", GraphQLFixtures.TemplateDeployV2);
        handler.Enqueue("workflowStatus", GraphQLFixtures.WorkflowComplete);
        handler.Enqueue("project", GraphQLFixtures.ProjectQuery(("db_placeholder", liveName)));
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("serviceCreate", GraphQLFixtures.ServiceCreateApi);
        handler.Enqueue("project", GraphQLFixtures.ProjectQuery(("db_placeholder", liveName), (GraphQLFixtures.ApiServiceId, "api")));
        var state = new MemoryDeploymentStateManager();
        var apply = GraphQLFixtures.CreateApplyService(handler);
        for (var i = 0; i < 2; i++)
        {
            GraphQLFixtures.EnqueueRegistryCredentials(handler);
            handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
            handler.Enqueue("variableCollectionUpsert", GraphQLFixtures.ScalarSuccess);
            GraphQLFixtures.EnqueueSuccessfulDeployment(handler);

            var result = await apply.ApplyAsync(plan, GraphQLFixtures.CreateRequest(), new RecordingReportingStep(), state);
            Assert.Equal("db_placeholder", result.CreatedServiceIds["data"]);
            Assert.Equal("db_placeholder", result.ServiceIds["data"]);
            var body = handler.Bodies[handler.Operations.LastIndexOf("variableCollectionUpsert")];
            Assert.Contains(RailwayReferenceExpressions.PrivateServiceVariable(liveName, variable), body);
        }

        Assert.Equal(1, handler.Count("templateDeployV2"));
        Assert.Equal(1, handler.Count("serviceCreate"));
        Assert.Contains($"\"code\":\"{code}\"", handler.Bodies[handler.Operations.IndexOf("template")]);
        var region = Assert.Single(GraphQLFixtures.GetServiceInstanceUpdateVariables(handler.Bodies),
            update => update.GetProperty("serviceId").GetString() == "db_placeholder");
        Assert.Equal("us-west2", region.GetProperty("input").GetProperty("region").GetString());
        Assert.Equal(1, region.GetProperty("input").GetProperty("numReplicas").GetInt32());
        Assert.Equal(2, region.GetProperty("input").EnumerateObject().Count());
    }

    [Fact]
    public async Task Apply_RejectsAmbiguousAdoptionBeforeMutations()
    {
        var plan = GraphQLFixtures.CreatePlan(includeApi: false);
        plan.ManagedServices.Add(new() { Name = "data", Kind = "mongo", TemplateCode = "mongo" });
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("project", GraphQLFixtures.ProjectQuery(("db_a", "data"), ("db_b", "MongoDB")));
        var request = GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GraphQLFixtures.CreateApplyService(handler).ApplyAsync(plan, request, new RecordingReportingStep(), null));
        Assert.Contains("conflicting service matches", error.Message);
        Assert.Equal(["project"], handler.Operations);
    }

    [Fact]
    public void Publish_RejectsDuplicateTemplateAndScaling()
    {
        var builder = TestAppBuilder.CreatePublish();
        var railway = builder.AddRailwayEnvironment("railway");
        builder.AddMongoDB("one").PublishAsRailwayMongoDB();
        builder.AddMongoDB("two").PublishAsRailwayMongoDB();
        using var app = builder.Build();
        Assert.Contains("only be used once", Assert.Throws<InvalidOperationException>(() =>
            RailwayPlanBuilder.Create(TestAppBuilder.GetModel(app), railway.Resource, "Production")).Message);

        var plan = GraphQLFixtures.CreatePlan(includeApi: false);
        var service = new RailwayPlanManagedService { Name = "data", Kind = "mysql", TemplateCode = "mysql", Region = "iad" };
        plan.ManagedServices.Add(service);
        Assert.Throws<InvalidOperationException>(() => RailwayManagedRegion.ValidatePlan(plan));
        service.VolumeBackupScheduleKinds = ["DAILY"];
        Assert.Throws<InvalidOperationException>(() => RailwayVolumeBackupSchedule.ValidatePlan(plan));
        plan.Services.Add(new() { Name = "data", Replicas = 2 });
        Assert.Throws<InvalidOperationException>(() => RailwayServiceComputeSettings.ValidatePlanServices(plan));
    }
}
