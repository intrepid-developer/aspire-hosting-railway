# GraphQL

The integration talks only to Railway GraphQL v2:

```
https://backboard.railway.com/graphql/v2
```

The typed client lives in `src/Aspire.Hosting.Railway/GraphQL/`. Deploy calls `RailwayGraphQLApplyService`. Destroy calls `RailwayGraphQLDestroyService` (a separate type). Do not change the public AppHost surface when extending apply or destroy.

See the [GraphQL coverage audit and field inventory](railway-api-audit.md) for the schema revision, validation steps and remaining gaps.

## Do not invent operations

Use confirmed operations only. Never invent mutation or query names. Never call `pluginCreate`. Deprecated and unused: `pluginCreate`, `templateDeploy` v1.

Unit tests stay offline. They inject a fake `HttpMessageHandler`. Do not fake GraphQL success in a way that hides a missing confirmed operation.

## Confirmed operations

| Operation | Role |
| --- | --- |
| `project` | Documented `project(id)` query. Pages independently through `services` (including `kind`), `environments` (including `unmergedChangesCount`) and `buckets` using `first`, `after` and `pageInfo`. Missing or repeated continuation cursors stop discovery. |
| `projectCreate` | Creates a Railway project. Requires an account or workspace token. |
| `environmentCreate` | Creates an environment. Pass `sourceEnvironmentId` to duplicate production. `ephemeral` is reserved for later. |
| `functionRuntime` | Read the latest Bun image unless `FunctionRuntimeVersion` is pinned. See the [CLI Function implementation](https://github.com/railwayapp/cli/tree/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/commands/functions). |
| `serviceInstance` | Check the repository or Function image in the target environment before adoption. |
| `deploymentTriggers`, `deploymentTriggerUpdate` | Require a single matching trigger for a managed GitHub branch or check policy. Send only changed fields. |
| `serviceInstanceAutoDeployStatus`, `serviceInstanceAutoDeployUpdate` | Read availability before changing automatic deployment. Scope by project, environment and service. |
| `volumeCreate` | Create one writable volume using the project, environment, service, mount path and optional compute region. Persist the volume id before waiting for attachment. |
| `deploymentEvents` | After a failed or crashed deployment, look for unfinished steps among the latest ten events. |
| `serviceCreate` | Creates a service. GitHub builds use `source.repo` and optional `branch`. Functions use the Bun image. Always pass `environmentId`. For a GitHub-backed Website also send `kind: WEBSITE` and `source.repo`. |
| `serviceInstanceUpdate` | Always pass `environmentId`. GitHub builds send `source.repo` and optional build settings. Functions send a runtime image and encoded start command. Compute services can configure tracing, automatic instrumentation and IPv6 egress. Image service fields include `source.image`, `multiRegionConfig`, `sleepApplication`, `numReplicas` (only when `WithReplicas` is set alone — never with `multiRegionConfig`), `healthcheckPath`, `healthcheckTimeout`, `restartPolicyType`, `restartPolicyMaxRetries`, `startCommand`, `preDeployCommand`, `overlapSeconds`, `drainingSeconds`, `cronSchedule`. Database templates send `region` plus `numReplicas` 1 when a compute region is set; they do not send `multiRegionConfig`. Returns Boolean — settings only, not a canvas deploy. A later update that omits `region` can reset the template to US West — re-include region only when already sending this mutation. Do not send a second standalone region update in the same apply (volume backups use `volumeInstanceBackupScheduleUpdate`). Subsequent applies do not re-send region as its own update. Omit unset fields; do not send `null`. Do not add `vCPUs` / `memoryGB` or `registryCredentials` here. No GraphQL field named `serverless`. `ServiceInstance` has no `multiRegionConfig` read field. |
| `serviceInstanceLimitsUpdate` | Per-replica CPU/RAM after the service id exists. Always `serviceId` + `environmentId`. Optional floats: `vCPUs`, `memoryGB`. Different mutation from `serviceInstanceUpdate`. Not sent for managed databases or buckets. |
| [`deployment`](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/queries/strings/DeploymentStatus.graphql) | `deployment(id: $id) { status }` polls the id returned by `serviceInstanceDeployV2`. See [deployment outcomes](publish-and-deploy.md#deployment-outcomes). |
| `serviceInstanceDeployV2` | The compute canvas deploy. Requests a deployment from the current image or GitHub source and returns the deployment id. Apply calls this once after `serviceInstanceUpdate`. Do not drop it — Update does not start a deployment. |
| `variableCollectionUpsert` | Upserts service or shared variables. |
| `serviceDomainCreate` | Railway-provided HTTP domain. Optional `targetPort` Int when the Aspire HTTP endpoint has one. Omit unset. Call only when `domains.serviceDomains` is empty and state has no `CreatedServiceDomainIds` for the service. |
| `domains` | `domains(environmentId, projectId, serviceId)` → `AllDomains` (`customDomains`, `serviceDomains`). Always pass all three ids. |
| `customDomain` | `customDomain(id, projectId)`. Re-query status after adopt. `verificationToken` lives on `CustomDomainStatus`, not `DNSRecords`. |
| `customDomainAvailable` | `customDomainAvailable(domain)` → `DomainAvailable { available, message }`. |
| `customDomainCreate` | `CustomDomainCreateInput`: `domain`, `environmentId`, `projectId`, `serviceId` required; optional `targetPort`. Omit unset; do not send `null`. Do not call `customDomainDelete` or `customDomainIssueCertificate` on the **deploy** path. |
| `customDomainUpdate` | `customDomainUpdate(environmentId, id, targetPort)`. Only when an adopted domain's known target port differs. Require a true result, then query `customDomain` for current DNS status. |
| `template` | Fetches a template by code (`postgres`, `redis`, `mysql`, `mongo`). Use returned `id` as `templateId` and returned `serializedConfig`. Never invent template UUIDs. |
| `templateDeployV2` | Deploys that fetched template. Confirmed input is `projectId`, `environmentId`, `templateId`, `serializedConfig`. There is no confirmed region field — do not invent one. |
| `workflowStatus` | Polls a workflow started by template deploy. Apply fails if `workflowId` is missing. |
| `bucketCreate` | Creates the project-level bucket **record**. Confirmed `BucketCreateInput` (live schema 2026-08-23): `projectId` required, optional `environmentId` and `name`. **No `region` field.** `environmentId` is unimplemented for deploying instances. |
| `environmentStageChanges` | Stages an `EnvironmentConfig` patch. Confirmed `environmentStageChanges(environmentId: String!, input: EnvironmentConfig!, merge: Boolean) → EnvironmentPatch!` (live schema 2026-08-23). Send `input` as a JSON object, not a string. Used for bucket instances and `services.{serviceId}.deploy.registryCredentials`. |
| `environmentPatchCommit` | Commits the provided `EnvironmentConfig` patch. Confirmed `environmentPatchCommit(commitMessage: String, environmentId: String!, patch: EnvironmentConfig) → String!` (live schema 2026-08-23). Official CLI apply-now path after `bucketCreate` and for private-registry credentials. |
| `bucketS3Credentials` | Reads S3 credentials after the instance exists. Retry `BucketInstanceCredential not found` without staging another patch. `projectId` required. Select `bucketName` (not `bucket`) and `urlStyle` (`virtual` / `path`). Prefer returned `endpoint` (documented host is `https://t3.storageapi.dev`; `storage.railway.app` is a legacy alias). Never pass a service id. Do not persist the secret. |
| `environmentPatchCommitStaged` | Available in the client. Apply skips this operation because it can include unrelated dashboard edits. |
| `regions` | Lists Railway regions. |
| `environment` | `environment(id: String!, projectId: String)`. For compute volumes, page through attachments and verify the path, region, deletion status and ids. Selects `volumeInstances` (`edges { node { id serviceId } }`). Match `node.serviceId` to the official Postgres template service id. Retry if not visible yet. Do not use `adminVolumeInstancesForVolume` or `volumeInstance(id)` unless the id is already known. Service has no `volumes` field. |
| `volumeInstanceBackupScheduleList` | `volumeInstanceBackupScheduleList(volumeInstanceId)` → list of `VolumeInstanceBackupSchedule` (not a connection). |
| `volumeInstanceBackupScheduleUpdate` | `volumeInstanceBackupScheduleUpdate(kinds: [VolumeInstanceBackupScheduleKind!]!, volumeInstanceId)` → `Boolean!`. Enum: `DAILY` / `WEEKLY` / `MONTHLY`. Replaces the kinds set — apply unions requested with already-present. |
| `serviceDelete` | Destroy. `serviceDelete(environmentId: String, id: String!)` → `Boolean!`. Always pass `environmentId` when known. For non-fork environments the live schema deletes the service in every non-fork environment — skip when another environment remains. |
| `serviceDomainDelete` | Destroy. `serviceDomainDelete(id: String!)` → `Boolean!`. Only domains this integration created. |
| `customDomainDelete` | Destroy. `customDomainDelete(id: String!)` → `Boolean!`. Only hostnames this integration created. Deploy does not call this. |
| `environmentDelete` | Destroy. `environmentDelete(id: String!)` → `Boolean!`. Only when this integration created the environment. |

Documents are in `RailwayGraphQLOperations`. Apply maps `RailwayRegion` to official `Region.region` strings (`us-west2`, `us-east4-eqdc4a`, `europe-west4-drams3a`, `asia-southeast1-eqsg3a`). Cap total replicas at 50. Config-as-code `deploy.*` names are mapping only.

Generated `*.up.railway.app` domains: list `domains` first. If `serviceDomains` already has an id, adopt it (persist the id). Also skip create when `CreatedServiceDomainIds` already has the service. Create only when the list is empty. Deploy does not call `serviceDomainDelete` and does not remove leftover extras from earlier previews — delete those in the Railway dashboard (Networking).

Custom hostnames: after the generated service domain is ensured, list `domains`, adopt case-insensitively or `customDomainAvailable` + `customDomainCreate`. Report DNS records as Railway returned them. See [working with domains](https://docs.railway.com/networking/domains/working-with-domains).

## Not in v1

- No `projectDelete` (the mutation exists; v1 does not call it). No public `bucketDelete`.
- Never `pluginCreate`. Never invent `cronCreate` / `scheduleCreate` / `WAL_ARCHIVE_*` / `bucketCreate` of `Postgres-PITR`.
- Do not call `customDomainDelete` or `customDomainIssueCertificate` on the **deploy** path. Destroy may call `customDomainDelete` for hostnames we created.
- Do not call `volumeDelete`, `volumeInstanceBackupCreate` / `Delete` / `Lock` / `Restore`, `volumeInstancePITRRestore`, `enablePitrForHaCluster` / `disablePitrForHaCluster`.
- PITR enable is HA-only. Non-HA PITR enable is not a confirmed public mutation.
- Do not send scale / limits / healthcheck / restart / start / pre-deploy / teardown / cron / custom domains for managed databases or buckets. The template-region exception is `serviceInstanceUpdate.region` plus `numReplicas` 1 (not `multiRegionConfig`).
- Do not use `environmentPatchCommit` / staged patches for those compute settings.
- Bucket **instance** provision is the exception: after `bucketCreate`, apply stages then commits the confirmed `EnvironmentConfig.buckets` object (`buckets.{bucketId}.region` + `isCreated`). Region is a Tigris airport code (`iad` / `sjc` / `ams` / `sin`); AppHost `RailwayBucketRegion` maps those codes; unset defaults to `iad`. Do not send compute `Region.region` strings. Do not put region on `bucketCreate`. Canvas-created buckets already have an instance — adopt by name from `project.buckets` and skip the patch (region is immutable).
- Private registry credentials are the other exception: after the Railway service id exists, apply stages then commits `EnvironmentConfig.services.{serviceId}.deploy.registryCredentials` (`{ username, password }` only; official schema 2026-08-23). Do not add those fields onto `serviceInstanceUpdate`. Railway Pro encrypts them at rest. Username and password stay out of plan and state.
- `bucketInstanceDetails` is not used. Adopt buckets from `project.buckets`.
- Do not `serviceCreate` an image-less holder service per bucket. Credentials reach compute via `ConnectionStrings__{name}` at apply time. Leftover Offline services from earlier previews are not adopted or destroyed in v1.
- Persist flatten-safe **ids** only. Tokens, bucket secrets, custom-domain verification tokens, and backup payloads stay out of plan and state.
