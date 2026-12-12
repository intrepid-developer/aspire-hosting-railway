# Railway Websites, MySQL and MongoDB

Use version 17.1.0 of core and the satellite packages with Aspire 17.0.1. Local `aspire run` keeps the original Aspire resources.

## Railway Websites

Use `IntrepidDeveloper.Aspire.Hosting.Railway`. A local executable can run a development server while Railway builds a GitHub repository.

```csharp
var builder = DistributedApplication.CreateBuilder(args);
builder.AddRailwayEnvironment("railway");

builder.AddExecutable("site", "npm", "../web", "run", "dev")
    .WithHttpEndpoint(targetPort: 5173)
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(s =>
    {
        s.WebsiteRepository = "example/site";
        s.RootDirectory = "/web";
        s.BuildCommand = "npm run build";
    });

builder.Build().Run();
```

Replace `example/site` with a GitHub owner and repository Railway can access. The local path and repository root are independent. Omit `RootDirectory` for a repository-root build and omit `BuildCommand` for Railpack defaults. Both settings are written verbatim to the plan. Keep credentials out of them. Use only public values in client-side assets.

- `aspire publish` writes `websiteRepository`, optional build settings and environment references. The development port stays local. No image registry is needed for a Website. Image services in the same model still require one.
- `aspire deploy` creates or adopts a Website, configures the source and build, applies variables and domains, and requests a deployment. Local uncommitted files are never uploaded. An existing ordinary service with the same name stops deployment. Use a different name or convert it in Railway first.
- Keep `WithExternalHttpEndpoints()`. Generated and custom domains follow the [normal domain flow](graphql.md). Add a hostname with `s.CustomDomains.Add("www.example.com")`.
- Railway [detects static or dynamic output on each build](https://docs.railway.com/websites). For static hosting, produce static files without a server start command. Check the resulting mode in Railway. Server builds can incur compute charges. Configure forced mode, output directory and fallback file in the dashboard if needed. This path rejects container runtime settings such as replicas, health checks, limits, cron and start commands.

## MySQL and MongoDB

| NuGet package | Official resource | Railway template |
| --- | --- | --- |
| `IntrepidDeveloper.Aspire.Hosting.Railway.MySql` | `AddMySql` | `mysql` |
| `IntrepidDeveloper.Aspire.Hosting.Railway.MongoDB` | `AddMongoDB` | `mongo` |

Each package brings its official Aspire hosting integration and Railway core. Add servers to an AppHost with a Railway environment. The snippet below assumes an [image registry](getting-started.md). The [runnable API example](../samples/Databases.AppHost/AppHost.cs) instead uses a [GitHub build](service-sources.md).

```csharp
using Aspire.Hosting.Railway;

var mysql = builder.AddMySql("mysql")
    .PublishAsRailwayMySql(s => s.Region = RailwayRegion.EuropeWest4);
var mongo = builder.AddMongoDB("mongo").PublishAsRailwayMongoDB();

builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithReference(mysql)
    .WithReference(mongo);
```

`WithReference` writes `ConnectionStrings__{resourceName}`. For .NET projects, MySQL uses MySqlConnector keywords composed from `MYSQLHOST`, `MYSQLPORT`, `MYSQLUSER`, `MYSQLPASSWORD` and `MYSQLDATABASE`. Containers receive the private `MYSQL_URL` expression. MongoDB uses `MONGO_URL` for both. The plan stores Railway references. Railway resolves the credentials.

A child `AddDatabase` reference names the connection key and uses the server template's connection. The integration does not provision extra logical databases or change the URI database path. For MySQL, use the template database. For MongoDB, select the database in the client.

Use one server per new template per environment. Apply matches the resource name, template code or `MongoDB` case-insensitively. A single match is adopted by name, so check that an existing service is the expected database. Ambiguous matches fail. After template creation, apply reads the actual service id and name and rewrites references accordingly. Optional `Region` applies once to a new single-instance database. Existing services keep their placement. Replica scaling, compute settings and automatic backup schedules are unavailable for these two publishers.
