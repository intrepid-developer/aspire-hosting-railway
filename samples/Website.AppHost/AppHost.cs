using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);
builder.AddRailwayEnvironment("railway");

var site = builder.AddExecutable("site", "python3", "../../site", "-m", "http.server")
    .WithHttpEndpoint(name: "http")
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(s =>
    {
        s.WebsiteRepository = "intrepid-developer/aspire-hosting-railway";
        s.RootDirectory = "/site";
    });

site.WithArgs(site.GetEndpoint("http").Property(EndpointProperty.TargetPort), "--bind", "127.0.0.1");

builder.Build().Run();
