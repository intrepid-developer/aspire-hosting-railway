using System.Text.Json.Nodes;

namespace Aspire.Hosting.Railway.Tests;

public class RailwayDeploymentTests
{
    [Theory]
    [InlineData("SUCCESS")]
    [InlineData("SLEEPING")]
    public async Task Apply_WaitsForTheSubmittedDeployment(string completed)
    {
        var handler = SubmitDeployment();
        foreach (var status in new[] { "WAITING", "QUEUED", "INITIALIZING", "BUILDING", "DEPLOYING", completed })
        {
            handler.Enqueue("deployment", Status(status));
        }

        await ApplyAsync(handler);

        Assert.Equal(6, handler.Count("deployment"));
        foreach (var body in handler.Bodies.TakeLast(6))
        {
            Assert.Equal("deployment_placeholder", JsonNode.Parse(body)!["variables"]!["id"]!.GetValue<string>());
        }
        Assert.Equal(0, handler.Count("environmentPatchCommitStaged"));
    }

    [Theory]
    [InlineData("FAILED")]
    [InlineData("CRASHED")]
    [InlineData("NEEDS_APPROVAL")]
    [InlineData("SKIPPED")]
    [InlineData("REMOVED")]
    [InlineData("UNKNOWN")]
    [InlineData(null)]
    public async Task Apply_RejectsFailedOrUnconfirmedDeployment(string? status)
    {
        var handler = SubmitDeployment();
        handler.Enqueue("deployment", status is null ? """{"data":{"deployment":null}}""" : Status(status));

        if (status is "FAILED" or "CRASHED")
        {
            handler.Enqueue("deploymentEvents", """
                {"data":{"deploymentEvents":{"edges":[
                  {"node":{"step":"SNAPSHOT_CODE","completedAt":"2026-01-01T00:00:00Z"}},
                  {"node":{"step":"BUILD_IMAGE","completedAt":null}}
                ]}}}
                """);
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(handler));
        if (status is "FAILED" or "CRASHED")
        {
            Assert.Contains("BUILD_IMAGE", error.Message);
            Assert.DoesNotContain("SNAPSHOT_CODE", error.Message);
        }
        Assert.Contains("api", error.Message);
        Assert.Contains(status ?? "missing status", error.Message);
        Assert.Equal(1, handler.Count("deployment"));
    }

    [Fact]
    public async Task Apply_TimesOutWithPendingDeploymentId()
    {
        var handler = SubmitDeployment();
        handler.Enqueue("deployment", Status("BUILDING"));
        var apply = new RailwayGraphQLApplyService(new RailwayGraphQLClient(new HttpClient(handler)),
            new RailwayApplyOptions { DeploymentTimeout = TimeSpan.Zero });
        var error = await Assert.ThrowsAsync<TimeoutException>(() => ApplyAsync(handler, apply));
        Assert.Contains("deployment_placeholder", error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_ProtectsStagedChangesInTheTargetEnvironment(bool target)
    {
        var handler = new ScriptedGraphQLHandler();
        var canvas = JsonNode.Parse(GraphQLFixtures.ProjectCanvas([], environments:
            [(GraphQLFixtures.ProductionEnvironmentId, "production"), ("other_placeholder", "staging")]))!;
        canvas["data"]!["project"]!["environments"]!["edges"]![target ? 0 : 1]!["node"]!["unmergedChangesCount"] = 1;
        handler.Enqueue("project", canvas.ToJsonString());

        var apply = GraphQLFixtures.CreateApplyService(handler);
        var task = apply.ApplyAsync(GraphQLFixtures.CreatePlan(adoptExisting: true, includeApi: target),
            GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId),
            new RecordingReportingStep(), new MemoryDeploymentStateManager());
        if (target)
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => task);
            Assert.Contains("staged changes", error.Message);
        }
        else
        {
            await task;
        }
        Assert.Equal(["project"], handler.Operations);
    }

    [Fact]
    public async Task Project_AdvancesOnlyUnfinishedConnections()
    {
        var handler = new ScriptedGraphQLHandler();
        var canvas = JsonNode.Parse(GraphQLFixtures.ProjectWithApi)!;
        var project = canvas["data"]!["project"]!;
        project["services"]!["pageInfo"] = Next("service_cursor");
        project["buckets"]!["pageInfo"] = Next("bucket_cursor");
        handler.Enqueue("project", canvas.ToJsonString());
        handler.Enqueue("project", """
            {"data":{"project":{
              "services":{"edges":[{"node":{"id":"db_placeholder","name":"db"}}],"pageInfo":{"hasNextPage":false}},
              "buckets":{"edges":[],"pageInfo":{"hasNextPage":true,"endCursor":"another_cursor"}}
            }}}
            """);
        handler.Enqueue("project", """
            {"data":{"project":{"buckets":{"edges":[{"node":{"id":"bucket_placeholder","name":"uploads"}}],
            "pageInfo":{"hasNextPage":false}}}}}
            """);
        var result = await new RailwayGraphQLClient(new HttpClient(handler)).ProjectAsync(GraphQLFixtures.ProjectId, "test");
        var inventory = result.Data!.Project!;
        Assert.Equal(2, inventory.Services!.Edges!.Count);
        Assert.Single(inventory.Environments!.Edges!);
        Assert.Equal("uploads", Assert.Single(inventory.Buckets!.Edges!).Node!.Name);
        var second = JsonNode.Parse(handler.Bodies[1])!["variables"]!;
        Assert.False(second["environments"]!.GetValue<bool>());
        Assert.Equal("service_cursor", second["servicesAfter"]!.GetValue<string>());
        Assert.Equal("bucket_cursor", second["bucketsAfter"]!.GetValue<string>());
        var third = JsonNode.Parse(handler.Bodies[2])!["variables"]!;
        Assert.False(third["services"]!.GetValue<bool>());
        Assert.Null(third["servicesAfter"]);
        Assert.Equal("another_cursor", third["bucketsAfter"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("same_cursor")]
    public async Task Project_RejectsBrokenCursors(string? cursor)
    {
        var handler = new ScriptedGraphQLHandler();
        var canvas = JsonNode.Parse(GraphQLFixtures.ProjectEmpty)!;
        canvas["data"]!["project"]!["environments"]!["pageInfo"] = Next(cursor);
        handler.Enqueue("project", canvas.ToJsonString());
        handler.Enqueue("project", canvas.ToJsonString());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new RailwayGraphQLClient(new HttpClient(handler)).ProjectAsync(GraphQLFixtures.ProjectId, "test"));
        Assert.Contains("cursor", error.Message);
    }

    [Fact]
    public async Task Apply_StopsIfTheTargetIsAbsentFromTheInventory()
    {
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("project", GraphQLFixtures.ProjectCanvas([], environments: []));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GraphQLFixtures.CreateApplyService(handler).ApplyAsync(
                GraphQLFixtures.CreatePlan(adoptExisting: true),
                GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId),
                new RecordingReportingStep(), new MemoryDeploymentStateManager()));

        Assert.Contains("target environment", error.Message);
        Assert.Equal(["project"], handler.Operations);
    }

    [Fact]
    public async Task Apply_StopsOnSecondPageErrorInsteadOfUsingPartialInventory()
    {
        var handler = new ScriptedGraphQLHandler();
        var canvas = JsonNode.Parse(GraphQLFixtures.ProjectEmpty)!;
        canvas["data"]!["project"]!["services"]!["pageInfo"] = Next("next_cursor");
        handler.Enqueue("project", canvas.ToJsonString());
        handler.Enqueue("project", """{"errors":[{"message":"inventory unavailable"}]}""");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            GraphQLFixtures.CreateApplyService(handler).ApplyAsync(
                GraphQLFixtures.CreatePlan(adoptExisting: true),
                GraphQLFixtures.CreateRequest(GraphQLFixtures.ProjectId, GraphQLFixtures.ProductionEnvironmentId),
                new RecordingReportingStep(), new MemoryDeploymentStateManager()));

        Assert.Contains("inventory unavailable", error.Message);
        Assert.Equal(["project", "project"], handler.Operations);
    }

    private static JsonObject Next(string? cursor) => new() { ["hasNextPage"] = true, ["endCursor"] = cursor };

    private static string Status(string status) =>
        new JsonObject { ["data"] = new JsonObject { ["deployment"] = new JsonObject { ["status"] = status } } }.ToJsonString();

    private static ScriptedGraphQLHandler SubmitDeployment()
    {
        var handler = new ScriptedGraphQLHandler();
        handler.Enqueue("projectCreate", GraphQLFixtures.ProjectCreate);
        handler.Enqueue("serviceCreate", GraphQLFixtures.ServiceCreateApi);
        GraphQLFixtures.EnqueueRegistryCredentials(handler);
        handler.Enqueue("serviceInstanceUpdate", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("variableCollectionUpsert", GraphQLFixtures.ScalarSuccess);
        handler.Enqueue("serviceInstanceDeployV2", GraphQLFixtures.ScalarSuccess);
        return handler;
    }

    private static Task ApplyAsync(ScriptedGraphQLHandler handler, RailwayGraphQLApplyService? apply = null) =>
        (apply ?? GraphQLFixtures.CreateApplyService(handler)).ApplyAsync(
            GraphQLFixtures.CreatePlan(), GraphQLFixtures.CreateRequest(),
            new RecordingReportingStep(), new MemoryDeploymentStateManager());
}
