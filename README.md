# Aspire Hosting for Railway

[![NuGet](https://img.shields.io/nuget/v/IntrepidDeveloper.Aspire.Hosting.Railway.svg?label=nuget)](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Aspire 17.0.1 hosting so `aspire publish`, `aspire deploy`, and `aspire destroy` can target [Railway](https://railway.com). Local `aspire run` stays the normal Aspire model and never needs a Railway token.

## Try the examples

[Get started with Aspire and Railway](https://aspire-railway.intrepid-developer.com/getting-started.html) or [browse the package reference](https://aspire-railway.intrepid-developer.com/packages.html).

[Run the four sample AppHosts](samples/README.md) or explore the [interactive Railway graph](https://aspire-railway.intrepid-developer.com/). Select a service to compare the C# declaration, the generated `railway-plan.json` and the GraphQL operation it uses. To open the explorer locally with .NET 11, Aspire CLI 17.0.1 and Python 3, run the following command and select **site** in the Aspire dashboard.

```sh
aspire run --apphost samples/Website.AppHost/Website.AppHost.csproj
```

| Sample | Resources |
| --- | --- |
| [Website](samples/Website.AppHost/AppHost.cs) | The explorer itself as a GitHub-backed Railway Website |
| [Databases](samples/Databases.AppHost/AppHost.cs) | An ASP.NET Core API with MySQL and MongoDB health checks |
| [Functions](samples/Functions.AppHost/AppHost.cs) | A Bun counter with a persistent Railway volume |
| [Playground](samples/Playground.AppHost/AppHost.cs) | A replicated API with PostgreSQL, Redis and S3-compatible storage |

[![AppHost code and the corresponding Railway graph with PostgreSQL selected](docs/example-explorer.jpg)](https://aspire-railway.intrepid-developer.com/#Playground)

## Status

Packages are on [nuget.org](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway) and [GitHub Packages](https://nuget.pkg.github.com/intrepid-developer/index.json). Pack also publishes a GitHub Release. nuget.org uses Trusted Publishing (OIDC, no stored key). Current version: **[17.1.0](https://github.com/intrepid-developer/aspire-hosting-railway/releases/tag/v17.1.0)** (from `Directory.Build.props`). MIT. Pinned to Aspire.Hosting **17.0.1** / `net10.0` and `net11.0`. See [CHANGELOG.md](CHANGELOG.md).

Before upgrading, review the [breaking behavior changes](https://github.com/intrepid-developer/aspire-hosting-railway/releases/tag/v17.1.0), especially deployment checks and persistent volumes.

## Packages

| Package | Role |
| --- | --- |
| [`IntrepidDeveloper.Aspire.Hosting.Railway`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway) | Compute environment, pipeline, GraphQL client, `PublishAsRailwayService` |
| [`IntrepidDeveloper.Aspire.Hosting.Railway.PostgreSQL`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.PostgreSQL) | `AddPostgres` locally; `PublishAsRailwayPostgres` on deploy |
| [`IntrepidDeveloper.Aspire.Hosting.Railway.Redis`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.Redis) | `AddRedis` locally; `PublishAsRailwayRedis` on deploy |
| [`IntrepidDeveloper.Aspire.Hosting.Railway.MySql`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.MySql) | `AddMySql` with `PublishAsRailwayMySql` |
| [`IntrepidDeveloper.Aspire.Hosting.Railway.MongoDB`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.MongoDB) | `AddMongoDB` with `PublishAsRailwayMongoDB` |
| [`IntrepidDeveloper.Aspire.Hosting.Railway.Storage`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.Storage) | `AddRailwayBucket`: local S3-compatible container; Railway bucket on deploy |
| [`IntrepidDeveloper.Aspire.Railway.Storage`](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Railway.Storage) | Client: `AddRailwayBucketClient` registers `IAmazonS3` |

AppHost extensions live in `Aspire.Hosting`. Service and database settings live in `Aspire.Hosting.Railway`. The bucket resource lives in `Aspire.Hosting.Railway.Storage`. Official Postgres, Redis, MySQL and MongoDB templates are volume-backed, so Railway [replicas cannot be used with them](https://docs.railway.com/volumes/reference).

## Service sources and databases

[GitHub builds, Functions and volumes](docs/service-sources.md) use the existing `PublishAsRailwayService` callback and Aspire's `WithVolume`. The GitHub and Function examples deploy without a user-managed registry.

Version 17.1.0 supports GitHub-backed [Railway Websites](docs/websites-and-databases.md#railway-websites) through the core package. Set `s.WebsiteRepository = "example/site"` in `PublishAsRailwayService` on an external HTTP resource. Railway builds the repository and detects static output. A Website needs no image registry.

The new [MySQL and MongoDB packages](docs/websites-and-databases.md#mysql-and-mongodb) use official Aspire servers locally and Railway templates during deployment. See the [API coverage audit](docs/railway-api-audit.md) for supported settings and remaining gaps.

## Quick start

```csharp
using Aspire.Hosting.Railway;

var builder = DistributedApplication.CreateBuilder(args);

var ghcrUsername = builder.AddParameter("ghcr-username");
var ghcrPassword = builder.AddParameter("ghcr-password", secret: true);
var ghcr = builder.AddContainerRegistry("ghcr", "ghcr.io", "intrepid-developer/playground")
    .WithUsername(ghcrUsername)
    .WithPassword(ghcrPassword);
var railway = builder.AddRailwayEnvironment("railway")
    .WithContainerRegistry(ghcr);

var db = builder.AddPostgres("postgres").PublishAsRailwayPostgres(s =>
{
    s.VolumeBackupDaily = true;
    s.VolumeBackupWeekly = true;
});
var cache = builder.AddRedis("redis").PublishAsRailwayRedis();
var uploads = builder.AddRailwayBucket("uploads");

builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithReplicas(2)
    .WithHttpHealthCheck("/health")
    .WithReference(db)
    .WithReference(cache)
    .WithReference(uploads)
    .WaitFor(db)
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(s =>
    {
        s.Region = RailwayRegion.UsWest2;
        s.Cpu = 1;
        s.MemoryGb = 2;
        s.HealthcheckTimeoutSeconds = 120;
        s.RestartPolicy = RailwayRestartPolicy.OnFailure;
        s.RestartPolicyMaxRetries = 10;
        s.CustomDomains.Add("api.example.com");
    });

builder.Build().Run();
```

`AddContainerRegistry` is required for image deployments (GHCR or Docker Hub; Railway has no registry). Pass owner/repo as the third argument. Aspire marks the registry APIs experimental (`ASPIRECOMPUTE003`). See [Getting started](docs/getting-started.md) for the rest.

In the API project:

```csharp
builder.AddNpgsqlDataSource("postgres");
builder.AddRedisClient("redis");
builder.AddRailwayBucketClient("uploads"); // IAmazonS3
```

Restore from [nuget.org](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway). No extra feed or PAT.

```bash
dotnet add package IntrepidDeveloper.Aspire.Hosting.Railway
dotnet add package IntrepidDeveloper.Aspire.Hosting.Railway.PostgreSQL
dotnet add package IntrepidDeveloper.Aspire.Hosting.Railway.Redis
dotnet add package IntrepidDeveloper.Aspire.Hosting.Railway.Storage
dotnet add package IntrepidDeveloper.Aspire.Railway.Storage
```

[GitHub Packages feed: see Getting started](docs/getting-started.md#restore-from-github-packages-optional). Do not commit PATs or `packageSourceCredentials`.

AppHost (`IntrepidDeveloper.Aspire.Hosting.Railway*`):

```xml
<PackageReference Include="Aspire.Hosting.AppHost" Version="17.0.1" />
<PackageReference Include="Aspire.Hosting.Dotnet" Version="17.0.1" />
<PackageReference Include="IntrepidDeveloper.Aspire.Hosting.Railway" Version="17.1.0" />
<PackageReference Include="IntrepidDeveloper.Aspire.Hosting.Railway.PostgreSQL" Version="17.1.0" />
<PackageReference Include="IntrepidDeveloper.Aspire.Hosting.Railway.Redis" Version="17.1.0" />
<PackageReference Include="IntrepidDeveloper.Aspire.Hosting.Railway.Storage" Version="17.1.0" />
```

API / consuming project (`AddRailwayBucketClient` plus the usual Aspire clients):

```xml
<PackageReference Include="IntrepidDeveloper.Aspire.Railway.Storage" Version="17.1.0" />
<PackageReference Include="Aspire.Npgsql" Version="17.0.1" />
<PackageReference Include="Aspire.StackExchange.Redis" Version="17.0.1" />
```

## Auth

Use an **account or workspace** token. Project tokens cannot call `projectCreate`.

| Where | What |
| --- | --- |
| AppHost parameter | `railway-token` (Aspire resource names cannot contain underscores) |
| Local / config | `RAILWAY_TOKEN` |
| CI | `RAILWAY_API_TOKEN` or `RAILWAY_TOKEN` |
| Adopt existing | `railway-project-id` / `railway-environment-id`, bound from `RAILWAY_PROJECT_ID` / `RAILWAY_ENVIRONMENT_ID` |

Local `aspire run` needs no token.

## Publish vs deploy

| | Publish | Deploy | Destroy |
| --- | --- | --- | --- |
| Command | `aspire publish` | `aspire deploy` | `aspire destroy` (`--yes` / `--non-interactive --yes` skip the prompt) |
| Talks to Railway? | No | Yes (GraphQL) | Yes (GraphQL) |
| Output | `railway-plan.json` plus a `.env.example` of captured parameter names | Created or adopted Railway project, environment, services, templates, buckets | Tears down resources **this integration created** in the mapped Railway environment |
| Secrets | Parameter **names** and Railway expressions when you use `AddParameter`. `WithEnvironment` string literals are written as-is | Resolves the token and parameter values in memory; never writes those to the plan or deployment state | Same token rules as deploy; never writes secrets |

`AddRailwayEnvironment` is the Railway **project** (compute environment). The Railway environment name is mapped from Aspire `--environment`: Production → `production`, Staging → `staging` (lowercase). Override with `WithRailwayEnvironmentName`.

## Limits

- Railway has **no image registry**. Push to GHCR or Docker Hub, then deploy sets `source.image`. Private GHCR pulls need `WithUsername` / `WithPassword` parameter refs (Railway **Pro plan**).
- This integration does not shell out to `railway up`. The .NET samples use a container image or a repository Dockerfile.
- `aspire destroy` tears down resources this integration created in the mapped Railway environment (`production` / `staging`). Adopted resources (`AsExisting()`, `railway-project-id` / `railway-environment-id`, or a live name match) are skipped. The Railway project is not deleted. Buckets are skipped — public GraphQL has no `bucketDelete`. This is not in-deploy overlap/drain.
- PR / ephemeral Railway environments are not in this release.
- HA conversion, PgBouncer and PITR enablement remain outside the integration.
- Railway buckets are **private**. Use S3 credentials or presigned URLs. They are not on private DNS.

| Where | Settings |
| --- | --- |
| Aspire-core | `WithVolume`, `WithReplicas`, `WithHttpHealthCheck`, `WithExternalHttpEndpoints` |
| `PublishAsRailwayService` | `Region` / `ReplicaRegions`, `Serverless`, `Cpu` / `MemoryGb`, `HealthcheckTimeoutSeconds`, `RestartPolicy`, `StartCommand` / `PreDeployCommand`, `OverlapSeconds` / `DrainingSeconds`, `CronSchedule`, `CustomDomains` |
| `PublishAsRailwayPostgres` | `VolumeBackupDaily` / `Weekly` / `Monthly` |

Full mapping and constraints (5-minute cron floor, no replicas with volumes, cron vs replicas/serverless, DNS TXT for custom domains, image start is exec form / wrap `$PORT`) live in [Publish and deploy](docs/publish-and-deploy.md).

Kitchen-sink service: region, CPU/RAM, sleep-when-idle, healthcheck timeout, restart, start / pre-deploy, overlap / drain, and a custom hostname. Image start is exec form — wrap `$PORT`.

```csharp
builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithReplicas(2)
    .WithHttpHealthCheck("/health")
    .WithComputeEnvironment(railway)
    .PublishAsRailwayService(s =>
    {
        s.Region = RailwayRegion.EuropeWest4;
        s.Cpu = 1;
        s.MemoryGb = 2;
        s.Serverless = true;
        s.HealthcheckTimeoutSeconds = 120;
        s.RestartPolicy = RailwayRestartPolicy.OnFailure;
        s.RestartPolicyMaxRetries = 10;
        s.StartCommand = "/bin/sh -c \"exec dotnet MyApp.dll --urls http://*:$PORT\"";
        s.PreDeployCommand = "dotnet MyApp.dll --migrate";
        s.OverlapSeconds = 60;
        s.DrainingSeconds = 10;
        s.CustomDomains.Add("api.example.com");
    });
```

Cron worker: five-field crontab, UTC. The service must exit. Do not combine with replicas greater than 1 or `Serverless`.

```csharp
builder.AddDotnetProject("nightly", "../Worker/Worker.csproj")
    .PublishAsRailwayService(s =>
    {
        s.CronSchedule = "0 3 * * *"; // 03:00 UTC
    });
```

Multi-region: `ReplicaRegions` wins over `WithReplicas` + `Region`.

```csharp
builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithComputeEnvironment(railway)
    .PublishAsRailwayService(s =>
    {
        s.ReplicaRegions = new()
        {
            [RailwayRegion.UsWest2] = 2,
            [RailwayRegion.EuropeWest4] = 1
        };
        s.Serverless = false;
    });
```

## Docs

- [Getting started](docs/getting-started.md) — restore, AppHost, first publish/deploy, token setup
- [Publish and deploy](docs/publish-and-deploy.md) — pipeline, plan vs apply, adopt, staging, images, settings
- [Storage](docs/storage.md) — buckets, local S3Mock, `IAmazonS3`, connection strings
- [GraphQL](docs/graphql.md) — confirmed operations only
- [CHANGELOG.md](CHANGELOG.md) — preview.11 and later
- [AGENTS.md](AGENTS.md) — contract for coding agents working this repo
- [SECURITY.md](SECURITY.md) — never commit secrets; how to report issues

## License

MIT
