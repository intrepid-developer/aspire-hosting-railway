var builder = DistributedApplication.CreateBuilder(args);
builder.AddRailwayEnvironment("railway");

builder.AddExecutable("counter", "bun", ".", "run", "counter.ts")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithVolume("counts", "/data", "DATA_DIR")
    .PublishAsRailwayService(service =>
    {
        service.FunctionSourcePath = "counter.ts";
        service.FunctionRuntimeVersion = "1.4.0";
        service.TracingEnabled = true;
    });

builder.Build().Run();
