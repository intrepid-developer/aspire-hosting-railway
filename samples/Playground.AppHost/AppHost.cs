using Aspire.Hosting.Railway;

var builder = DistributedApplication.CreateBuilder(args);

var railway = builder.AddRailwayEnvironment("railway");

var region = RailwayRegion.EuropeWest4;

var db = builder.AddPostgres("postgres")
    .PublishAsRailwayPostgres(p => p.Region = region);

var cache = builder.AddRedis("redis")
    .PublishAsRailwayRedis(r => r.Region = region);

var uploads = builder.AddRailwayBucket("uploads")
    .WithRegion(RailwayBucketRegion.Ams);

builder.AddDotnetProject("api", "../Playground.Api/Api.csproj")
    .WithReplicas(2)
    .WithHttpHealthCheck("/health")
    .WithReference(db)
    .WithReference(cache)
    .WithReference(uploads)
    .WaitFor(db)
    .WaitFor(cache)
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(s =>
    {
        s.Region = region;
        s.Cpu = 1;
        s.MemoryGb = 2;
        s.HealthcheckTimeoutSeconds = 120;
        s.RestartPolicy = RailwayRestartPolicy.OnFailure;
        s.RestartPolicyMaxRetries = 10;
        s.CustomDomains.Add("api.example.com");
    });

if (builder.ExecutionContext.IsPublishMode)
{
    var registry = builder.AddContainerRegistry("ghcr", "ghcr.io", "example/playground")
        .WithUsername(builder.AddParameter("ghcr-username"))
        .WithPassword(builder.AddParameter("ghcr-password", secret: true));
    railway.WithContainerRegistry(registry);
}

builder.Build().Run();
