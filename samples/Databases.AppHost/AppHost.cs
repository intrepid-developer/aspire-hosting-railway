using Aspire.Hosting.Railway;

var builder = DistributedApplication.CreateBuilder(args);
builder.AddRailwayEnvironment("railway");

var region = RailwayRegion.EuropeWest4;

var mysql = builder.AddMySql("mysql")
    .PublishAsRailwayMySql(s => s.Region = region);
var mongo = builder.AddMongoDB("mongo")
    .PublishAsRailwayMongoDB(s => s.Region = region);

builder.AddDotnetProject("api", "../Databases.Api/Databases.Api.csproj")
    .WithReference(mysql)
    .WithReference(mongo)
    .WaitFor(mysql)
    .WaitFor(mongo)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(service =>
    {
        service.GitHubRepository = "intrepid-developer/aspire-hosting-railway";
        service.Branch = "main";
        service.DockerfilePath = "samples/Databases.Api/Dockerfile";
        service.WatchPatterns.Add("/samples/Databases.Api/**");
        service.WatchPatterns.Add("/Directory.*.props");
        service.Region = region;
        service.TracingEnabled = true;
    });

builder.Build().Run();
