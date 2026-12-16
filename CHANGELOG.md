# Changelog

Versions match `Directory.Build.props`. Packages are on nuget.org (GitHub Packages is still published). This file starts at **0.1.0-preview.11**. Earlier previews are not listed here. AppHost mapping: [docs/publish-and-deploy.md](docs/publish-and-deploy.md). Confirmed GraphQL operations: [docs/graphql.md](docs/graphql.md).

## 17.1.1

- Retarget to Aspire.Hosting **17.0.2**. Pin bump from 17.1.0. NuGet IDs and the public Railway AppHost surface (`AddRailwayEnvironment`, `PublishAsRailway*`, `AddRailwayBucket`, `AddRailwayBucketClient`) are unchanged. GraphQL operations are unchanged.
- `Microsoft.Extensions.*` **11.0.0 → 11.0.1** (`net11.0`) and **10.0.15 → 10.0.16** (`net10.0`) for the 8 Dec 2026 .NET security patches ([.NET 11.0.1](https://github.com/dotnet/core/blob/main/release-notes/11.0/11.0.1/11.0.1.md), [.NET 10.0.16](https://github.com/dotnet/core/blob/main/release-notes/10.0/10.0.16/10.0.16.md), [announcements](https://github.com/dotnet/announcements)).
- SDK **11.0.101** (`global.json`, `rollForward: latestFeature`). CI still installs `10.0.x` and `11.x` via `setup-dotnet`.
- CI installs Aspire CLI 17.0.2 so the playground AppHost can restore the required CLI bundle.

## 17.1.0

Aspire AppHosts can now deploy Railway Websites, GitHub services and Bun Functions without maintaining a container registry. [Explore four working examples](https://aspire-railway.intrepid-developer.com/) and compare each AppHost with its published plan and Railway graph.

### What's new

- Publish official Aspire `AddMySql` and `AddMongoDB` resources with the new [MySql](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.MySql/17.1.0) and [MongoDB](https://www.nuget.org/packages/IntrepidDeveloper.Aspire.Hosting.Railway.MongoDB/17.1.0) packages. Use `WithReference` to supply private connection strings.
- Deploy [Railway Websites](https://github.com/intrepid-developer/aspire-hosting-railway/blob/v17.1.0/docs/websites-and-databases.md) from GitHub. Configure branches, checks, watch paths, Dockerfiles and automatic deployments for repository builds.
- Deploy [Bun Functions and persistent volumes](https://github.com/intrepid-developer/aspire-hosting-railway/blob/v17.1.0/docs/service-sources.md) with `PublishAsRailwayService` and Aspire's `WithVolume`. Configure tracing and outbound IPv6. Pin `FunctionRuntimeVersion` if Railway denies runtime discovery. Automatic instrumentation requires Railway project support.
- Track deployment outcomes, page through project resources, retry pending bucket credentials and keep sensitive API inputs out of failure messages. See the [GraphQL audit and live test results](https://github.com/intrepid-developer/aspire-hosting-railway/blob/v17.1.0/docs/railway-api-audit.md).

### Upgrading from 17.0.1

The five existing packages retain their public API signatures. Update all IntrepidDeveloper Railway packages together to **17.1.0**. Keep Aspire at **17.0.1**. Both .NET 10 and .NET 11 are supported. The storage client now depends on AWSSDK.S3 4.1.4.1. Update older direct pins.

### Breaking behavior changes

- **Deployments wait for Railway.** Allow time for builds and health checks in CI. A failed deployment, missing result, required approval or timeout fails the step. The default polling timeout is 15 minutes. Inspect Railway before retrying because an in-flight deployment can continue.
- **Resolve staged changes first.** Apply stops if the target has pending dashboard changes. Review and commit or discard them in Railway. Check the recorded environment and service identities if adoption or destroy stops. Destroy preserves manually added services.
- **Review existing mounts.** Aspire volume declarations now provision persistent storage. Use one writable volume on a single replica. Remove local-only bind mounts, read-only mounts and shared volumes from the published model.
- **Local runs skip Railway deployment parameters.** Declare your own application parameters if local code relied on the provider registering these during `aspire run`.
- **Direct GraphQL callers** should read `CustomDomainUpdateData.Succeeded` and query `customDomain` for DNS details. The retained `CustomDomainUpdate` property is no longer populated. Railway returns a Boolean for the update.

[Full comparison with 17.0.1](https://github.com/intrepid-developer/aspire-hosting-railway/compare/v17.0.1...v17.1.0)

## 17.0.1

- Retarget to Aspire.Hosting **17.0.1**. First package on the Aspire 17.0.1 line. NuGet IDs and the public Railway AppHost surface (`AddRailwayEnvironment`, `PublishAsRailway*`, `AddRailwayBucket`, `AddRailwayBucketClient`) are unchanged. GraphQL operations are unchanged.
- Shipped packages and unit tests multi-target **`net10.0;net11.0`**. SDK **11.0.100** builds both; CI also installs the .NET 10.0.x targeting pack/runtime. Playground stays `net11.0`.
- Per-TFM `Microsoft.Extensions.*`: **10.0.15** on `net10.0`, **11.0.0** on `net11.0` (`Directory.Packages.props` `MicrosoftExtensionsVersion` + `VersionOverride`). Storage-client abstractions PackageReferences are `net10.0` only (`NU1510` on `net11.0`).
- CI installs Aspire CLI 17.0.1 so the playground AppHost can restore the required CLI bundle.
- Playground API sample adds `Properties/launchSettings.json` (`http` profile) so local `aspire run` can discover an HTTP endpoint for `WithHttpHealthCheck("/health")`.

## 17.0.0

- Retarget to Aspire.Hosting **17.0.0**. First package on the Aspire 17.0.0 line. NuGet IDs and the public Railway AppHost surface (`AddRailwayEnvironment`, `PublishAsRailway*`, `AddRailwayBucket`, `AddRailwayBucketClient`) are unchanged. GraphQL operations are unchanged.
- Stay on `net10.0` and SDK **10.0.404**. Aspire.Hosting 17.0.0 ships `lib/net10.0` only; client packages also have `net11.0`. Microsoft.Extensions.* stays **10.0.15** (Aspire.Hosting 17.0.0's `net10.0` dependency group). No TFM/SDK bump is required.
- Aspire 17 C# AppHosts use `Microsoft.NET.Sdk` plus `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet`. `Aspire.AppHost.Sdk` is obsolete (`ASPIRE012`). `AddProject` is obsolete; use `AddDotnetProject` with a project path. C# AppHosts require the Aspire CLI bundle (`ASPIRE013`, not suppressible). The playground sample follows that AppHost layout.
- Keyword connection strings still apply to `AddProject` / `IProjectMetadata` and now also to `AddDotnetProject` (same `IProjectMetadata` annotation). Containers keep URI form.
- Pipeline and compute APIs used by this integration (`IComputeEnvironmentResource`, `PipelineStepAnnotation`, `WellKnownPipelineSteps`, `IDeploymentStateManager`, `IPipelineOutputService`) graduated to stable in Aspire 17 (`ASPIREPIPELINES001` / `002` / `004`, `ASPIRECOMPUTE002`). `GetHostAddressExpression` is no longer experimental. No Railway GraphQL change.
- CI installs Aspire CLI 17.0.0 so the playground AppHost can restore the required CLI bundle.

## 13.6.5

- Aspire 13.6.5 retarget; `Microsoft.Extensions.*` 10.0.12 → 10.0.15 (.NET 10 security patches); SDK 10.0.404.
- First package on the Aspire 13.6.5 line. Pin bump from stable 13.6.4. This is not a Railway API change.

## 13.6.4

- First package on the Aspire 13.6.4 line. Pin bump from stable 13.6.3.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.12.

## 13.6.3

- First package on the Aspire 13.6.3 line. Pin bump from stable 13.6.2.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.12.

## 13.6.2

- First package on the Aspire 13.6.2 line. Pin bump from stable 13.6.1.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.12.

## 13.6.1

- First package on the Aspire 13.6.1 line. Pin bump from stable 13.6.0.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.12.

## 13.6.0

- First package on the Aspire 13.6.0 line. Pin bump from stable 13.5.4.
- This is a pin bump, not a Railway API change. The public AppHost surface (`AddRailwayEnvironment`, `PublishAsRailway*`, `AddRailwayBucket`) is unchanged.
- Align `Microsoft.Extensions.*` package versions with Aspire.Hosting 13.6.0 (`10.0.12`) so restore does not downgrade.
- Aspire 13.6 compute-environment / pipeline APIs used by this integration (`IComputeEnvironmentResource`, `PipelineStepAnnotation`, `WellKnownPipelineSteps`) stay compatible. 13.6 breaking changes (MongoDB local TLS, Cosmos emulator default, Front Door origin names, terminal namespace move) do not affect Railway apply.
- Playground AppHost suppresses new `ASPIRE010` (`AspireUseCliBundle` defaults to false). The sample keeps NuGet-restored orchestration; it does not opt into the Aspire CLI bundle.

## 13.5.4

- First package on the Aspire 13.5.4 line. Pin bump from stable 13.5.3.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.11.

## 13.5.3

- First stable release on the Aspire 13.5.3 line. Same public surface as `13.5.3-preview.2`.
- Preview packages remain available on nuget.org; prefer this stable version.

## 13.5.3-preview.2

- Railway bucket S3 default endpoint is now `https://t3.storageapi.dev` ([storage buckets](https://docs.railway.com/storage-buckets), [CLI bucket](https://docs.railway.com/cli/bucket)). `storage.railway.app` remains a legacy alias and still counts as virtual-hosted.
- Apply prefers `bucketS3Credentials.endpoint` when present. Completion copy prints that host instead of always printing the package constant.
- `bucketS3Credentials` now selects `urlStyle`. `virtual` maps to `ForcePathStyle=false`; `path` maps to `true`. That mapping is preferred over hostname string checks. Unset `urlStyle` still treats `t3.storageapi.dev` and `storage.railway.app` as virtual-hosted; local emulator hosts stay path-style.
- `AddRailwayBucketClient` no longer treats every host other than `storage.railway.app` as path-style. Connection strings may include optional `UrlStyle`.
- See [storage](docs/storage.md) and [GraphQL](docs/graphql.md). Fixes [#54](https://github.com/intrepid-developer/aspire-hosting-railway/issues/54).

## 13.5.3-preview.1

- Retarget to Aspire.Hosting 13.5.3.
- Package version now tracks 13.5.3. This release is `13.5.3-preview.1`.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.11.

## 13.5.2-preview.4

- Generated `*.up.railway.app` service domains are created once. `WithExternalHttpEndpoints()` still requests a Railway-provided hostname; `aspire deploy` no longer calls `serviceDomainCreate` on every apply.
- Before `serviceDomainCreate`, apply lists confirmed `domains(environmentId, projectId, serviceId)` and adopts an existing `serviceDomains` id. Snapshot `CreatedServiceDomainIds` also skips create. First apply still creates when the list is empty. Optional `targetPort` is unchanged. Persist domain **ids** only — tokens stay out of plan and state.
- Deploy does not delete extras. Leftover generated domains from earlier previews can be removed in the Railway dashboard (Networking). `serviceDomainDelete` stays destroy-only.
- See [publish and deploy](docs/publish-and-deploy.md) and [GraphQL](docs/graphql.md).

## 13.5.2-preview.3

- `WithReference` on official Railway Postgres / Redis now follows the consumer, the same way local `AddPostgres` / `AddRedis` already do. `AddProject` / `IProjectMetadata` (.NET, Aspire.Npgsql, Aspire.StackExchange.Redis, EF `UseNpgsql`) get a keyword connection string on `ConnectionStrings__{name}`. Containers and other `DATABASE_URL` / `REDIS_URL` processes keep the Railway URI.
- Keyword form is a Railway expression composed from official template variables ([Postgres](https://docs.railway.com/databases/postgresql): `PGHOST` / `PGPORT` / `PGUSER` / `PGPASSWORD` / `PGDATABASE`; [Redis](https://docs.railway.com/databases/redis): `REDISHOST` / `REDISPORT` / `REDISPASSWORD`). The plan stores `${{postgres.PGHOST}}` (and siblings), never resolved passwords. Apply upserts those expressions; Railway interpolates them. Tokens stay out of `railway-plan.json` and deployment state.
- `ConnectionStrings__{name}` is what `WithReference` writes (Aspire convention). `DATABASE_URL` / `REDIS_URL` stay `postgresql://` / `redis://` when the AppHost also sets them (`WithEnvironment`). A .NET project can have both: keyword on `ConnectionStrings__postgres`, URI on `DATABASE_URL`.
- No new GraphQL operations. No Redis-only mutations. See [getting started](docs/getting-started.md) and [publish and deploy](docs/publish-and-deploy.md). Fixes [#48](https://github.com/intrepid-developer/aspire-hosting-railway/issues/48).

## 13.5.2-preview.2

- One Railway canvas deployment per resource per `aspire deploy` after the unavoidable first template create. Overlapping deploys on the same service clash.
- Official Postgres / Redis: `templateDeployV2` still has no region field, so first-time template create is one template deploy plus at most one `serviceInstanceUpdate` (`region` + `numReplicas` 1, never `multiRegionConfig`). Volume backup follow-up is `volumeInstanceBackupScheduleUpdate` only — apply no longer calls `ApplyManagedTemplateRegionAsync` a second time in the same `ApplyAsync`. Subsequent applies do not re-send region as its own update just to be safe. Re-include region only when already sending a `serviceInstanceUpdate` so omitting it cannot reset the template to US West.
- Compute: settings and `source.image` stay on `serviceInstanceUpdate` (Boolean; settings only). `serviceInstanceDeployV2` runs once and is the canvas deploy. Official docs and Railway staff treat Deploy as a separate trigger; updating `source.image` does not start a deployment. Do not drop `DeployV2`. Registry credentials stay an `EnvironmentConfig` patch, not a deploy.
- See [publish and deploy](docs/publish-and-deploy.md) and [GraphQL](docs/graphql.md).

## 13.5.2-preview.1

- Retarget to Aspire.Hosting 13.5.2.
- Package version now tracks 13.5.2. This release is `13.5.2-preview.1`.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.11.

## 13.5.1-preview.4

- Public AppHost region APIs for buckets and official templates. `AddRailwayBucket` can set `RailwayBucketRegion` (`configure: b => b.Region = …` or `WithRegion`). `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` can set `RailwayRegion` on their settings callbacks.
- Tigris bucket codes are `iad` / `sjc` / `ams` / `sin` ([CLI bucket](https://docs.railway.com/cli/bucket), 2026-08-23). They are not compute `RailwayRegion` ids. Unset keeps today's default `iad` so existing AppHosts do not silently move. EU AppHosts must set `ams`. Region is immutable after the instance is provisioned (drop + recreate). Adopt-by-name canvas buckets are not re-patched.
- Official Postgres / Redis still have no confirmed `templateDeployV2` region field. After the template service id exists, apply sends the already-confirmed `serviceInstanceUpdate` with the official compute key (`us-west2`, `us-east4-eqdc4a`, `europe-west4-drams3a`, `asia-southeast1-eqsg3a`) and `numReplicas` 1. Volume-backed services do not send `multiRegionConfig`. A later `serviceInstanceUpdate` that omits region can reset the service to US West — volume backup follow-up updates re-send the requested region when one is set.
- `aspire publish` writes `region` onto the managed-service plan object. Unset is omitted. Tokens stay out. Compute ids on buckets and Tigris codes on Postgres / Redis fail honestly before GraphQL.
- Apply no longer `serviceCreate`s an image-less Railway service per bucket to host `${{uploads.ENDPOINT}}` (and related) variables. That leftover Offline compute card confused people. `AddRailwayBucketClient` reads `ConnectionStrings:{name}` only; apply writes the resolved connection string onto `WithReference` compute services at deploy time. The plan keeps a `railway-bucket://{name}` placeholder — never S3 keys, never `${{bucket.ENDPOINT}}`. Existing Offline leftovers from earlier previews can be deleted in the Railway dashboard; v1 does not adopt or `serviceDelete` them (and still has no `bucketDelete`).
- See [getting started](docs/getting-started.md), [publish and deploy](docs/publish-and-deploy.md), [storage](docs/storage.md), and [GraphQL](docs/graphql.md). Fixes [#45](https://github.com/intrepid-developer/aspire-hosting-railway/issues/45).

## 13.5.1-preview.3

- `aspire deploy` applies private registry credentials so Railway can pull GHCR (and similar) images. Preview.2 only set `source.image`.
- Official Aspire `AddContainerRegistry` + `WithUsername` / `WithPassword` parameter refs. Values are resolved at deploy time only. CI can bind `GITHUB_TOKEN` to the password parameter. Username and password never land in `railway-plan.json`, deployment state, or logs.
- After the Railway service id exists, apply stages `environmentStageChanges` then commits `environmentPatchCommit` with the confirmed `EnvironmentConfig.services.{serviceId}.deploy.registryCredentials` object (`{ username, password }` only; official EnvironmentConfig schema 2026-08-23). Then the existing `serviceInstanceUpdate` `source.image` + `serviceInstanceDeployV2` path runs. Registry fields are not added onto `serviceInstanceUpdate`.
- Private registry credentials require a Railway [Pro plan](https://docs.railway.com/builds/private-registries). If the resolved image host is private (`ghcr.io` and similar) and no credentials resolve, deploy fails instead of leaving an unpullable image.
- See [getting started](docs/getting-started.md), [publish and deploy](docs/publish-and-deploy.md#image-resolution), and [GraphQL](docs/graphql.md).

## 13.5.1-preview.2

- `AddRailwayBucket` create path provisions the bucket **instance** after `bucketCreate`. Railway staff and the live schema: `bucketCreate` is the project record only. Apply stages `environmentStageChanges` then commits `environmentPatchCommit` with the confirmed `EnvironmentConfig.buckets.{id}` object (`region` + `isCreated`). Default Tigris region is `iad`. Do not send compute region ids. Then poll `bucketS3Credentials` as before. Canvas buckets still adopt by name. See [#41](https://github.com/intrepid-developer/aspire-hosting-railway/issues/41).

## 13.5.1-preview.1

- Retarget to Aspire.Hosting 13.5.1.
- Package version now tracks 13.5.1. This release is `13.5.1-preview.1`.
- This is a pin bump, not a Railway API change. `Microsoft.Extensions.*` stays on 10.0.11.

## 13.5.0-preview.12

- `aspire destroy` / `destroy-{name}` tears down Railway resources this integration created. It is a new type (`RailwayGraphQLDestroyService`), not an overload of deploy. Aspire already prompts; `--yes` / `--non-interactive --yes` skip that prompt. This is not in-deploy overlap/drain.
- Confirmed delete operations only (live schema 2026-08-20): `serviceDomainDelete`, `customDomainDelete`, `serviceDelete(environmentId, id)`, `environmentDelete`. Always pass `environmentId` on `serviceDelete` when known. Empty deployment state with no `railway-project-id` fails closed.
- Adopted resources (`AsExisting()`, `railway-project-id` / `railway-environment-id`, or a live name match on a project we did not create) are skipped with a printed reason.
- Default blast radius is the mapped Railway environment (`production` / `staging`), not the project. v1 never calls `projectDelete` even though the mutation exists.
- `serviceDelete` is skipped when another Railway environment remains. The live schema deletes a non-fork service in every non-fork environment, so staging-only destroy does not wipe production services. Staging that we created is removed with `environmentDelete`.
- Buckets are skipped. Public GraphQL has no `bucketDelete`. Destroy does not call `bucketCredentialsReset` as a fake delete and does not treat the bucket as gone.
- Volumes and backups are not deleted in this slice (`volumeDelete` / `volumeInstanceBackupDelete` are not called). Cascade from `serviceDelete` is not proven.
- Persist created-vs-adopted flags in the existing flatten-safe `IDeploymentStateManager` section. After a successful destroy, ids for that Railway environment are cleared; `ProjectId` stays so a later deploy adopts the leftover project.
- See [publish and deploy](docs/publish-and-deploy.md#destroy) and [GraphQL](docs/graphql.md).

## 13.5.0-preview.11

- `PublishAsRailwayPostgres` can request Railway volume backup schedules via a callback (`VolumeBackupDaily` / `VolumeBackupWeekly` / `VolumeBackupMonthly`). The no-arg overload is unchanged. Unset / false omits that kind. All false / no callback omits the field so deploy leaves the dashboard as-is. At least one true kind is required to send the mutation.
- Official Aspire type stays `AddPostgres` + `PublishAsRailwayPostgres`. This is not a competing `AddRailwayPostgres`. `PublishAsRailwayRedis`, buckets, and app services do not get this field.
- `aspire publish` writes `volumeBackupScheduleKinds` (`["DAILY","WEEKLY"]`) onto the managed-service plan object. Unset / empty is omitted. Empty or invalid deserialized kind strings fail honestly. Only GraphQL `VolumeInstanceBackupScheduleKind` values (`DAILY` / `WEEKLY` / `MONTHLY`). Hostnames and tokens are never involved.
- `aspire deploy`, after the official Postgres template service id exists: query confirmed `environment(id)` `volumeInstances` (Relay `edges { node { id serviceId } }`, live schema 2026-08-20), match the Postgres service id, retry like bucket credentials if the volume instance is not visible yet, then `volumeInstanceBackupScheduleList`. The confirmed `volumeInstanceBackupScheduleUpdate(kinds:, volumeInstanceId:)` mutation **replaces** the kinds set — apply unions requested kinds with already-present kinds so a dashboard schedule this plan did not mention is not removed. If requested kinds are already a subset, the mutation is skipped. Report the kinds applied. Deploy does not wait for a backup to complete.
- Persist flatten-safe volume instance and schedule **ids** only in `IDeploymentStateManager`. Backup payloads stay out of plan and state.
- These operations were confirmed on the live schema 2026-08-20. Product retention (Daily keep 6 days, Weekly keep 1 month, Monthly keep 3 months) is mapping only. See [volume backups](https://docs.railway.com/volumes/backups), [Postgres backups](https://docs.railway.com/guides/postgres-backups-restores), and [manage volumes](https://docs.railway.com/integrations/api/manage-volumes).
- PITR enable is **not** in this slice. Live-schema enable mutations are `enablePitrForHaCluster` / `disablePitrForHaCluster` only; non-HA PITR enable is not a confirmed public mutation. Do not invent `WAL_ARCHIVE_*` or `bucketCreate` of `Postgres-PITR`. On-demand `volumeInstanceBackupCreate` / restore / lock / delete, Redis volume backups, and HA are later. [#22](https://github.com/intrepid-developer/aspire-hosting-railway/issues/22) destroy must not invent backup or volume deletes. [#30](https://github.com/intrepid-developer/aspire-hosting-railway/issues/30) stays open for PITR enable.

## 13.5.0-preview.10

- `PublishAsRailwayService` can declare custom hostnames on `CustomDomains` (hostname strings). There is no Aspire-core annotation. Empty or whitespace hostnames fail honestly. Duplicates in the list fail. Hostnames are not secretly lowercased; adopt matches existing Railway domains case-insensitively.
- Requires Aspire `WithExternalHttpEndpoints()` — the same public-HTTP signal as today's Railway `*.up.railway.app` service domain. Private services get neither a service domain nor a custom hostname. Apex, subdomain, and wildcard all use the same confirmed `customDomainCreate`. This integration does not talk to the user's DNS provider and does not special-case Cloudflare.
- Optional GraphQL `targetPort` comes from the Aspire HTTP endpoint when present (same for `serviceDomainCreate`). There is no separate AppHost `TargetPort` setter. Railway plan caps are not hardcoded; GraphQL errors are surfaced.
- `aspire publish` writes `customDomains` (hostnames only) into `railway-plan.json`. Unset / empty is omitted. Verification tokens never land in the plan.
- `aspire deploy` lists existing domains with confirmed `domains(environmentId, projectId, serviceId)`, adopts a same-hostname custom domain (re-queries `customDomain` for the report, or `customDomainUpdate` only when the known target port differs), otherwise checks `customDomainAvailable` and calls `customDomainCreate`. Always pass the confirmed ids. Omit unset `targetPort`; do not send `null`.
- The deploy report prints DNS records as Railway returned them (`recordType` / `fqdn` / `requiredValue`) plus `verificationDnsHost`, `verificationToken`, `verified`, and `certificateStatus`. Missing TXT returns 404 even if the routing record resolves. Railway issues Let's Encrypt after verify. Pending DNS or certificate does not fail the deploy. `customDomainDelete` and `customDomainIssueCertificate` are not called. Destroy of domains is [#22](https://github.com/intrepid-developer/aspire-hosting-railway/issues/22).
- Persist flatten-safe custom-domain **ids** only in `IDeploymentStateManager`. Tokens stay out of plan and state.
- These operations were confirmed on the live schema 2026-08-20. See [working with domains](https://docs.railway.com/networking/domains/working-with-domains) and [manage domains](https://docs.railway.com/integrations/api/manage-domains).
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get custom domains. TCP proxies are out of scope.

## 13.5.0-preview.9

- `PublishAsRailwayService` can set `CronSchedule`. There is no Aspire-core annotation. Unset omits the field so the service stays always-on. Empty or whitespace fails honestly.
- Five-field crontab only (minute hour day month weekday), UTC. Railway's minimum frequency is every 5 minutes. `* * * * *` and minute-field `*/1` through `*/4` fail. Timezone names such as `Europe/London` are not converted to UTC.
- The service starts, runs the start command, and must exit. If it is still running at the next tick, Railway skips the new run and does not kill the previous one. Wrong fit for always-on HTTP APIs and bots. HTTP healthchecks are a poor fit but are not auto-blocked. There is no GraphQL for skip-if-still-running.
- Combining cron with replicas greater than 1 or `Serverless = true` fails honestly (must-exit job vs always-on / multi-replica).
- `aspire publish` writes `cronSchedule` into `railway-plan.json` as a string. Unset is omitted. Do not send `null`.
- `aspire deploy` applies it on the existing `serviceInstanceUpdate` call (`ServiceInstanceUpdateInput.cronSchedule` String). Always pass `environmentId`. This field was confirmed on the live schema 2026-08-20. No new mutation (`cronCreate` / `scheduleCreate` are not used). Limits stay on `serviceInstanceLimitsUpdate`.
- See [cron jobs](https://docs.railway.com/cron-jobs) and [cron workers and queues](https://docs.railway.com/guides/cron-workers-queues). Config-as-code `deploy.cronSchedule` is mapping only.
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get this field.

## 13.5.0-preview.8

- `PublishAsRailwayService` can set `OverlapSeconds` and `DrainingSeconds`. There is no Aspire-core annotation. Unset omits the fields. Either field can be set alone. Values must be greater than or equal to 0 when set (0 is no wait / immediate kill). Negative fails honestly. Railway defaults are not hardcoded.
- This is **in-deploy lifecycle** (zero-downtime cutover: overlap the new replica with the old, then SIGTERM → SIGKILL). It is not `aspire destroy` / `destroy-{name}` (project teardown is a separate stub).
- `aspire publish` writes `overlapSeconds` / `drainingSeconds` into `railway-plan.json` as ints. Unset fields are omitted. Do not send `null`.
- `aspire deploy` applies them on the existing `serviceInstanceUpdate` call (`ServiceInstanceUpdateInput.overlapSeconds` Int, `drainingSeconds` Int). Always pass `environmentId`. These fields were confirmed on the live schema 2026-08-20. No new mutation. Limits stay on `serviceInstanceLimitsUpdate`.
- After the new deploy is active, the previous replica stays up for `overlapSeconds`. Then Railway sends SIGTERM and waits `drainingSeconds` before SIGKILL. See [deployment teardown](https://docs.railway.com/guides/deployment-teardown) and [deployments teardown](https://docs.railway.com/deployments/deployment-teardown).
- Volume-backed services cannot do zero-downtime; overlap does not invent a second volume mount.
- Config-as-code `deploy.overlapSeconds` / `deploy.drainingSeconds` and the `RAILWAY_DEPLOYMENT_OVERLAP_SECONDS` / `RAILWAY_DEPLOYMENT_DRAINING_SECONDS` variables are mapping only. The apply path is `serviceInstanceUpdate` (GraphQL Int, not the string form in railway.json examples).
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get these fields.

## 13.5.0-preview.7

- `PublishAsRailwayService` can set `StartCommand` and `PreDeployCommand`. There is no Aspire-core annotation, and Aspire `WithArgs` is not mapped. Unset omits the fields so the image ENTRYPOINT/CMD applies for start. Either field can be set alone. Empty or whitespace fails honestly.
- `aspire publish` writes `startCommand` (string) and `preDeployCommand` (array of strings) into `railway-plan.json`. A single `PreDeployCommand` becomes a one-element array. Unset fields and an empty array are omitted. Do not send `null`.
- `aspire deploy` applies them on the existing `serviceInstanceUpdate` call (`ServiceInstanceUpdateInput.startCommand` String, `preDeployCommand` `[String!]`). Always pass `environmentId`. These fields were confirmed on the live schema 2026-08-20. No new mutation. Limits stay on `serviceInstanceLimitsUpdate`.
- Image/Dockerfile v1 start command overrides ENTRYPOINT in exec form. There is no shell expansion unless wrapped, for example `/bin/sh -c "exec … $PORT"`. See [start command](https://docs.railway.com/guides/start-command) and [deployments start command](https://docs.railway.com/deployments/start-command).
- Pre-deploy runs between build and deploy (migrations) on the private network with the app environment. A non-zero exit is not retried and the deploy stops. It runs in a separate container with no volume, so the filesystem does not persist. See [pre-deploy command](https://docs.railway.com/deployments/pre-deploy-command).
- Config-as-code `deploy.startCommand` / `deploy.preDeployCommand` are mapping only. The apply path is `serviceInstanceUpdate`.
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get these fields.

## 13.5.0-preview.6

- `PublishAsRailwayService` can set `RestartPolicy` (`RailwayRestartPolicy`) and `RestartPolicyMaxRetries`. There is no Aspire-core restart-policy annotation. Unset omits the fields so Railway's dashboard default (On Failure / 10 retries) applies. Either field can be set alone. Retries must be greater than 0 when set.
- AppHost enum members map to GraphQL `RestartPolicyType`: `OnFailure` → `ON_FAILURE`, `Always` → `ALWAYS`, `Never` → `NEVER`. See [restart policy](https://docs.railway.com/deployments/restart-policy).
- `aspire publish` writes `restartPolicyType` / `restartPolicyMaxRetries` into `railway-plan.json`. Unset fields are omitted. Do not send `null`.
- `aspire deploy` applies them on the existing `serviceInstanceUpdate` call (`ServiceInstanceUpdateInput.restartPolicyType` enum, `restartPolicyMaxRetries` Int). Always pass `environmentId`. These fields were confirmed on the live schema 2026-08-20. No new mutation. Limits stay on `serviceInstanceLimitsUpdate`.
- Free/trial plan caps (Always unavailable, On Failure capped at 10) are plan-specific and are not hardcoded; Railway GraphQL errors are surfaced. With multiple replicas, only the crashed replica restarts.
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get these fields.

## 13.5.0-preview.5

- Deploy healthcheck path comes from Aspire `WithHttpHealthCheck` / `HealthCheckAnnotation` (the same idea as `WithReplicas` → replica count). Implicit compute on `AddRailwayEnvironment` picks it up; `PublishAsRailwayService` is not required just to set the path.
- Railway-specific timeout is `PublishAsRailwayService` `HealthcheckTimeoutSeconds`. There is no Aspire-core timeout annotation. Unset omits the field so Railway's default (300 seconds) applies. Values must be greater than 0 when set.
- `aspire publish` writes `healthcheckPath` / `healthcheckTimeout` into `railway-plan.json`. Unset fields are omitted. Do not send `null`.
- `aspire deploy` applies them on the existing `serviceInstanceUpdate` call (`ServiceInstanceUpdateInput.healthcheckPath` String, `healthcheckTimeout` Int). Always pass `environmentId`. These fields were confirmed on the live schema 2026-08-20. No new mutation. The documented variable `RAILWAY_HEALTHCHECK_TIMEOUT_SEC` is not the apply path.
- Railway probes until HTTP 200, then flips traffic. It is not continuous monitoring. The probe uses `PORT`. Origin host is `healthcheck.railway.app`. Volume-backed services still have cutover downtime.
- A non-200 Aspire `statusCode` on `WithHttpHealthCheck` is ignored; Railway always wants 200. Custom `WithHealthCheck` keys that are not HTTP probes are not mapped.
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get these fields.

## 13.5.0-preview.4

- Breaking preview API: `PublishAsRailwayService` region is compile-time typed. `RailwayServiceResource.Region` is `RailwayRegion?` and `ReplicaRegions` is `Dictionary<RailwayRegion, int>?`. There is no string setter.
- `RailwayRegion` members are the four official Railway deploy keys (verified 2026-08-20): `UsWest2` → `us-west2`, `UsEast4` → `us-east4-eqdc4a`, `EuropeWest4` → `europe-west4-drams3a`, `AsiaSoutheast1` → `asia-southeast1-eqsg3a`.
- Airport codes (`sjc` / `iad` / `ams` / `sin`) and older ids (`us-west1`, `us-east4`, `europe-west4`) cannot be assigned on the AppHost surface. `railway-plan.json` still stores official `Region.region` strings; unknown deserialized ids fail honestly before GraphQL.
- GraphQL apply is unchanged: official region id strings only in `multiRegionConfig`. `numReplicas` remains the single-region `WithReplicas` path. Never both.

## 13.5.0-preview.3

- `PublishAsRailwayService` can set per-replica `Cpu` and `MemoryGb` on `RailwayServiceResource`. There is no Aspire-core `WithCpu` / `WithMemory` in Aspire.Hosting 13.5.0.
- `aspire publish` writes `cpu` / `memoryGb` into `railway-plan.json`. Unset fields are omitted.
- `aspire deploy` applies them with the confirmed `serviceInstanceLimitsUpdate` mutation after the service id exists (create and later updates), after today's `serviceInstanceUpdate` image/scale call. Always sends `serviceId` and `environmentId`. GraphQL fields are `vCPUs` and `memoryGB` (floats). Unset fields are omitted; an empty limits update is not sent.
- This is a different mutation from `serviceInstanceUpdate`. vCPU / memory are not added onto `ServiceInstanceUpdateInput`.
- Values must be greater than 0 when set. Dashboard plan caps (for example 24) are plan-specific and are not hardcoded; Railway GraphQL errors are surfaced.
- `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` / buckets do not get these fields and do not call `serviceInstanceLimitsUpdate`.
- Config-as-code `deploy.limitOverride.containers` (`cpu` / `memoryBytes`) is documented as a mapping only. GraphQL uses GB and vCPU floats, not bytes.

## 13.5.0-preview.2

- `aspire publish` writes replica, region, and `sleepApplication` settings into `railway-plan.json`. `aspire deploy` applies them on the existing `serviceInstanceUpdate` call together with `source.image`. `environmentId` is still sent on that mutation.
- Replica count comes from Aspire `WithReplicas` / `ReplicaAnnotation` (`GetReplicaCount`). Implicit compute on `AddRailwayEnvironment` picks this up; `PublishAsRailwayService` is not required just to set replicas.
- `WithReplicas` (no region / no map) sends `numReplicas` (documented single-region path). A region or multi-region map sends `multiRegionConfig`. Never both.
- Region and `sleepApplication` are Railway-specific and use `PublishAsRailwayService`. There is no GraphQL field named `serverless`; `sleepApplication` applies to all replicas of the service.
- Official deploy region ids only (`Region.region`): `us-west2`, `us-east4-eqdc4a`, `europe-west4-drams3a`, `asia-southeast1-eqsg3a`. Airport codes (`sjc` / `iad` / `ams` / `sin`) and older ids (`us-west1`, `us-east4`, `europe-west4`) are rejected.
- Replica counts must be at least 1 and at most 50 total (CLI / product docs), not the 200 in `railway.schema.json`.
- Replicas cannot be used with volumes. `PublishAsRailwayPostgres` / `PublishAsRailwayRedis` fail honestly if scale is requested. `ServiceInstance` has no `multiRegionConfig` read field; apply does not invent a read-back query.

## 13.5.0-preview.1

- Retarget to Aspire.Hosting 13.5.0.
- Package version now tracks Aspire (`13.5.x-preview.n`) instead of the `0.1.0-preview.n` line. This release is `13.5.0-preview.1`.
- Align `Microsoft.Extensions.*` package versions with Aspire.Hosting 13.5.0 (`10.0.11`) so restore does not downgrade.

## 0.1.0-preview.12

- Adopt existing Railway buckets by name from `project(id).buckets` on deploy so CI and new machines do not `bucketCreate` a second undeployed bucket (`BucketInstance not found`).
- After a real `bucketCreate`, retry `bucketS3Credentials` until a BucketInstance exists instead of querying immediately.
- A same-name service is never used as a `bucketId`.
- Bucket secrets stay out of plan files and deployment state; only flatten-safe bucket ids are persisted.
- Successful Pack jobs also publish a GitHub Release for the packed version.
- Pack also publishes to nuget.org via Trusted Publishing (OIDC, no stored key).
- Docs now point at nuget.org as the default restore path.

## 0.1.0-preview.11

- Previous published preview on GitHub Packages.
- Empty optional captured parameters are omitted on `aspire deploy` instead of aborting. Missing required parameters still fail.
