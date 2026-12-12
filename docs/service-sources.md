# Service sources and persistent storage

These settings require Railway integration version 17.1.0 or later. Use the same Aspire resources for local development and add deployment settings with `PublishAsRailwayService`. Pick one source per service.

| Source | How to select it | What Railway receives |
| --- | --- | --- |
| Container image | Leave source settings unset | The image published through your [container registry](publish-and-deploy.md) |
| [Website](websites-and-databases.md) | `WebsiteRepository` | A Website built from GitHub with automatic static or server detection |
| GitHub service | `GitHubRepository` | An ordinary service built from GitHub |
| [Function](https://docs.railway.com/functions) | `FunctionSourcePath` | A Bun runtime image and an encoded TypeScript file |

## Build from GitHub

The [database AppHost](../samples/Databases.AppHost/AppHost.cs) builds its API on Railway. For your own project, use a repository the Railway GitHub App can read.

```csharp
builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .PublishAsRailwayService(service =>
    {
        service.GitHubRepository = "example/api";
        service.Branch = "main";
        service.DockerfilePath = "Api/Dockerfile";
        service.WatchPatterns.Add("/Api/**");
        service.TracingEnabled = true;
    });
```

Both GitHub sources support `Branch`, `RootDirectory`, `BuildCommand`, `RailwayConfigFile`, `WatchPatterns`, `WaitForChecks` and `AutoDeploy`. Omit settings to preserve the Railway defaults or existing configuration. Watch patterns replace the list when supplied. Include shared files needed by your build. [GitHub checks and automatic deployments](https://docs.railway.com/deployments/github-autodeploys) govern pushes. An explicit Aspire deploy still requests a deployment. The provider verifies the connected repository on adoption. Branch and check changes require a single matching deployment trigger. Setting `AutoDeploy = false` removes the trigger, so omit `Branch` and `WaitForChecks` when disabling it.

Use `TracingEnabled`, `AutoInstrumentationEnabled` and `IPv6EgressEnabled` on compute services to opt into Railway runtime settings. Feature availability depends on Railway and the deployed runtime.

## Run a Function

Install Bun for local development. The [Function example](../samples/Functions.AppHost/AppHost.cs) runs [counter.ts](../samples/Functions.AppHost/counter.ts) locally and publishes the same file to Railway.

```csharp
builder.AddExecutable("counter", "bun", ".", "run", "counter.ts")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithVolume("counts", "/data", "DATA_DIR")
    .PublishAsRailwayService(service =>
    {
        service.FunctionSourcePath = "counter.ts";
        service.FunctionRuntimeVersion = "1.4.0";
    });
```

Use a single UTF-8 TypeScript file under the AppHost directory. The plan records its relative path. Deploy reads the file, so keep it with the AppHost in CI. The encoded command must be smaller than 96 KiB. No bundler runs. Railway can read the encoded source. Keep secrets out of source and literal settings. Use secret parameters for runtime values.

The sample pins the official Bun image. Without a version, apply asks Railway for the latest runtime. Some tokens receive `Not Authorized` for this lookup. Pin a published version in that case.

## Persist data

Aspire's `WithVolume` binds a writable [Railway volume](https://docs.railway.com/volumes/reference) at the absolute mount path. The third argument in the example tells the program where to write. Test with a GET, a POST, then another GET at the counter URL. Redeploy and check that the count survives.

Use one volume and one replica per service. Shared, read-only and host bind mounts are unsupported. Railway requires the mount and service in the same region. Apply verifies existing attachments and recorded IDs before reuse. Review conflicts in Railway. Destroy never calls a volume deletion operation. Back up data separately before removing a service or environment.
