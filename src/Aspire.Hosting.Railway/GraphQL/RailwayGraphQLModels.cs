using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aspire.Hosting.Railway;

/// <summary>Input for <c>projectCreate</c>.</summary>
public sealed class ProjectCreateInput
{
    /// <summary>Gets or sets the project name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Gets or sets an optional workspace id.</summary>
    [JsonPropertyName("workspaceId")]
    public string? WorkspaceId { get; set; }
}

/// <summary>Input for <c>environmentCreate</c>.</summary>
public sealed class EnvironmentCreateInput
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>Gets or sets the environment name.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; set; }

    /// <summary>Gets or sets the source environment to duplicate, when creating staging from production.</summary>
    [JsonPropertyName("sourceEnvironmentId")]
    public string? SourceEnvironmentId { get; set; }

    /// <summary>Gets or sets whether the environment is ephemeral. Public PR-env APIs are not part of this release.</summary>
    [JsonPropertyName("ephemeral")]
    public bool? Ephemeral { get; set; }
}

internal sealed class VolumeCreateInput
{
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; init; }
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; init; }
    [JsonPropertyName("serviceId")]
    public required string ServiceId { get; init; }
    [JsonPropertyName("mountPath")]
    public required string MountPath { get; init; }
    [JsonPropertyName("region")]
    public string? Region { get; init; }
}

internal sealed class DeploymentTriggerUpdateInput
{
    [JsonPropertyName("branch")]
    public string? Branch { get; init; }
    [JsonPropertyName("checkSuites")]
    public bool? CheckSuites { get; init; }
}

internal sealed class ServiceInstanceAutoDeployUpdateInput
{
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; init; }
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; init; }
    [JsonPropertyName("serviceId")]
    public required string ServiceId { get; init; }
    [JsonPropertyName("enabled")]
    public required bool Enabled { get; init; }
}

/// <summary>Input for <c>serviceCreate</c>. Always include <see cref="EnvironmentId"/>.</summary>
public sealed class ServiceCreateInput
{
    /// <summary>Git branch to deploy from the repository.</summary>
    [JsonPropertyName("branch")]
    public string? Branch { get; set; }

    /// <summary>WEBSITE for Railway Websites. Omitted for ordinary services.</summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    /// <summary>GitHub repository for a Website.</summary>
    [JsonPropertyName("source")]
    public ServiceSourceInput? Source { get; set; }

    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>Gets or sets the environment id. Required for this integration.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>Gets or sets the service name.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; set; }
}

/// <summary>Input for <c>serviceInstanceUpdate</c>.</summary>
public sealed class ServiceInstanceUpdateInput
{
    /// <summary>Repository path to the Railway configuration file.</summary>
    [JsonPropertyName("railwayConfigFile")]
    public string? RailwayConfigFile { get; set; }

    /// <summary>Repository path to the Dockerfile used for a service build.</summary>
    [JsonPropertyName("dockerfilePath")]
    public string? DockerfilePath { get; set; }

    /// <summary>Enable or disable Railway tracing for the service.</summary>
    [JsonPropertyName("tracingEnabled")]
    public bool? TracingEnabled { get; set; }

    /// <summary>Enable or disable Railway automatic instrumentation.</summary>
    [JsonPropertyName("autoInstrumentationEnabled")]
    public bool? AutoInstrumentationEnabled { get; set; }

    /// <summary>Enable or disable outbound IPv6 connections.</summary>
    [JsonPropertyName("ipv6EgressEnabled")]
    public bool? IPv6EgressEnabled { get; set; }

    /// <summary>GitHub paths that trigger builds. Leave empty to preserve Railway settings.</summary>
    [JsonPropertyName("watchPatterns")]
    public List<string>? WatchPatterns { get; set; }

    /// <summary>Optional root directory within a GitHub repository.</summary>
    [JsonPropertyName("rootDirectory")]
    public string? RootDirectory { get; set; }

    /// <summary>Optional build command override.</summary>
    [JsonPropertyName("buildCommand")]
    public string? BuildCommand { get; set; }

    /// <summary>Gets or sets the container image or GitHub source.</summary>
    [JsonPropertyName("source")]
    public ServiceSourceInput? Source { get; set; }

    /// <summary>
    /// Gets or sets per-region replica counts. GraphQL type is JSON: official deploy
    /// region id keys to <c>{ numReplicas }</c>. Sent for a region or multi-region map.
    /// Never sent together with <see cref="NumReplicas"/>.
    /// </summary>
    [JsonPropertyName("multiRegionConfig")]
    public Dictionary<string, ServiceInstanceRegionConfig>? MultiRegionConfig { get; set; }

    /// <summary>
    /// Gets or sets whether the service sleeps when idle. GraphQL field is
    /// <c>sleepApplication</c> (<c>railway.json</c> <c>deploy.sleepApplication</c>).
    /// There is no GraphQL field named <c>serverless</c>. Applies to all replicas.
    /// </summary>
    [JsonPropertyName("sleepApplication")]
    public bool? SleepApplication { get; set; }

    /// <summary>
    /// Gets or sets the documented single-region replica count
    /// (<see href="https://docs.railway.com/guides/autoscale-horizontally"/>)
    /// when only <c>WithReplicas</c> is set (no region / no multi-region map).
    /// Never sent together with <see cref="MultiRegionConfig"/>.
    /// </summary>
    [JsonPropertyName("numReplicas")]
    public int? NumReplicas { get; set; }

    /// <summary>
    /// Gets or sets the single-region field. This integration prefers
    /// <see cref="MultiRegionConfig"/> when a region is set.
    /// </summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    /// <summary>
    /// Gets or sets the deploy healthcheck path. Confirmed
    /// <c>ServiceInstanceUpdateInput.healthcheckPath</c> (live schema 2026-08-20).
    /// Omitted when unset. Railway GETs this path until HTTP 200, then flips
    /// traffic. Not continuous monitoring.
    /// </summary>
    [JsonPropertyName("healthcheckPath")]
    public string? HealthcheckPath { get; set; }

    /// <summary>
    /// Gets or sets the deploy healthcheck timeout in seconds. Confirmed
    /// <c>ServiceInstanceUpdateInput.healthcheckTimeout</c> (live schema 2026-08-20).
    /// Omitted when unset (Railway default 300). Do not send <c>null</c>.
    /// </summary>
    [JsonPropertyName("healthcheckTimeout")]
    public int? HealthcheckTimeout { get; set; }

    /// <summary>
    /// Gets or sets the restart policy. Confirmed
    /// <c>ServiceInstanceUpdateInput.restartPolicyType</c>
    /// (<c>RestartPolicyType</c>: <c>ALWAYS</c> | <c>NEVER</c> |
    /// <c>ON_FAILURE</c>, live schema 2026-08-20). Omitted when unset
    /// (Railway default On Failure). Do not send <c>null</c>.
    /// </summary>
    [JsonPropertyName("restartPolicyType")]
    public string? RestartPolicyType { get; set; }

    /// <summary>
    /// Gets or sets the maximum restart retries. Confirmed
    /// <c>ServiceInstanceUpdateInput.restartPolicyMaxRetries</c> (Int, live
    /// schema 2026-08-20). Omitted when unset (Railway default 10). Do not
    /// send <c>null</c>.
    /// </summary>
    [JsonPropertyName("restartPolicyMaxRetries")]
    public int? RestartPolicyMaxRetries { get; set; }

    /// <summary>
    /// Gets or sets the start command. Confirmed
    /// <c>ServiceInstanceUpdateInput.startCommand</c> (String, live schema
    /// 2026-08-20). Omitted when unset so the image ENTRYPOINT/CMD applies.
    /// Do not send <c>null</c>.
    /// </summary>
    [JsonPropertyName("startCommand")]
    public string? StartCommand { get; set; }

    /// <summary>
    /// Gets or sets pre-deploy command steps. Confirmed
    /// <c>ServiceInstanceUpdateInput.preDeployCommand</c> (<c>[String!]</c>,
    /// live schema 2026-08-20). Omitted when unset or empty. Do not send
    /// <c>null</c>.
    /// </summary>
    [JsonPropertyName("preDeployCommand")]
    public List<string>? PreDeployCommand { get; set; }

    /// <summary>
    /// Gets or sets overlap seconds after the new deploy is active.
    /// Confirmed <c>ServiceInstanceUpdateInput.overlapSeconds</c> (Int, live
    /// schema 2026-08-20). Omitted when unset. Do not send <c>null</c>.
    /// In-deploy lifecycle, not <c>aspire destroy</c>.
    /// </summary>
    [JsonPropertyName("overlapSeconds")]
    public int? OverlapSeconds { get; set; }

    /// <summary>
    /// Gets or sets draining seconds after SIGTERM before SIGKILL.
    /// Confirmed <c>ServiceInstanceUpdateInput.drainingSeconds</c> (Int,
    /// live schema 2026-08-20). Omitted when unset. Do not send <c>null</c>.
    /// In-deploy lifecycle, not <c>aspire destroy</c>.
    /// </summary>
    [JsonPropertyName("drainingSeconds")]
    public int? DrainingSeconds { get; set; }

    /// <summary>
    /// Gets or sets the cron schedule. Confirmed
    /// <c>ServiceInstanceUpdateInput.cronSchedule</c> (String, live schema
    /// 2026-08-20). Omitted when unset so the service stays always-on. Do
    /// not send <c>null</c>. Five-field crontab, UTC.
    /// </summary>
    [JsonPropertyName("cronSchedule")]
    public string? CronSchedule { get; set; }
}

/// <summary>
/// Input for <c>serviceInstanceLimitsUpdate</c>. Always include
/// <see cref="ServiceId"/> and <see cref="EnvironmentId"/>. This is a
/// different mutation from <c>serviceInstanceUpdate</c>; do not add
/// <c>vCPUs</c> / <c>memoryGB</c> onto <see cref="ServiceInstanceUpdateInput"/>.
/// </summary>
public sealed class ServiceInstanceLimitsUpdateInput
{
    /// <summary>Gets or sets the service id. Required.</summary>
    [JsonPropertyName("serviceId")]
    public required string ServiceId { get; set; }

    /// <summary>Gets or sets the environment id. Required.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>
    /// Gets or sets per-replica vCPU. GraphQL field is <c>vCPUs</c>.
    /// Omitted when unset.
    /// </summary>
    [JsonPropertyName("vCPUs")]
    public double? VCpus { get; set; }

    /// <summary>
    /// Gets or sets per-replica memory in GB. GraphQL field is <c>memoryGB</c>.
    /// Omitted when unset.
    /// </summary>
    [JsonPropertyName("memoryGB")]
    public double? MemoryGb { get; set; }
}

/// <summary>Per-region replica count inside <c>multiRegionConfig</c>.</summary>
public sealed class ServiceInstanceRegionConfig
{
    /// <summary>Gets or sets the replica count for one official Railway region.</summary>
    [JsonPropertyName("numReplicas")]
    public int NumReplicas { get; set; }
}

/// <summary>Image or repo source for a service instance.</summary>
public sealed class ServiceSourceInput
{
    /// <summary>GitHub repository in owner/repo form.</summary>
    [JsonPropertyName("repo")]
    public string? Repo { get; set; }

    /// <summary>Gets or sets the container image reference.</summary>
    [JsonPropertyName("image")]
    public string? Image { get; set; }
}

/// <summary>Input for <c>variableCollectionUpsert</c>.</summary>
public sealed class VariableCollectionUpsertInput
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>Gets or sets the environment id.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>Gets or sets the optional service id. Omit for shared variables.</summary>
    [JsonPropertyName("serviceId")]
    public string? ServiceId { get; set; }

    /// <summary>Gets or sets the variables to upsert. Callers must not log this object when it contains secrets.</summary>
    [JsonPropertyName("variables")]
    public Dictionary<string, string> Variables { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>Input for <c>serviceDomainCreate</c>.</summary>
public sealed class ServiceDomainCreateInput
{
    /// <summary>Gets or sets the service id.</summary>
    [JsonPropertyName("serviceId")]
    public required string ServiceId { get; set; }

    /// <summary>Gets or sets the environment id.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>
    /// Gets or sets the optional target port. Confirmed
    /// <c>ServiceDomainCreateInput.targetPort</c> (Int, live schema
    /// 2026-08-20). Omitted when unset. Do not send <c>null</c>.
    /// </summary>
    [JsonPropertyName("targetPort")]
    public int? TargetPort { get; set; }
}

/// <summary>
/// Input for <c>customDomainCreate</c>. Always include
/// <see cref="Domain"/>, <see cref="EnvironmentId"/>,
/// <see cref="ProjectId"/>, and <see cref="ServiceId"/>.
/// </summary>
public sealed class CustomDomainCreateInput
{
    /// <summary>Gets or sets the hostname to bind.</summary>
    [JsonPropertyName("domain")]
    public required string Domain { get; set; }

    /// <summary>Gets or sets the environment id. Required.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>Gets or sets the project id. Required.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>Gets or sets the service id. Required.</summary>
    [JsonPropertyName("serviceId")]
    public required string ServiceId { get; set; }

    /// <summary>
    /// Gets or sets the optional target port. Confirmed
    /// <c>CustomDomainCreateInput.targetPort</c> (Int, live schema
    /// 2026-08-20). Omitted when unset. Do not send <c>null</c>.
    /// </summary>
    [JsonPropertyName("targetPort")]
    public int? TargetPort { get; set; }
}

/// <summary>Input for <c>templateDeployV2</c>.</summary>
public sealed class TemplateDeployV2Input
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>Gets or sets the environment id.</summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>
    /// Gets or sets the template id returned by <c>template(code:)</c>. Required by Railway.
    /// Never invent or hardcode this value.
    /// </summary>
    [JsonPropertyName("templateId")]
    public required string TemplateId { get; set; }

    /// <summary>Gets or sets serialized config fetched from <c>template(code:)</c>. Never empty and never invented.</summary>
    [JsonPropertyName("serializedConfig")]
    public JsonElement SerializedConfig { get; set; }
}

/// <summary>
/// Input for <c>bucketCreate</c>. Confirmed <c>BucketCreateInput</c>
/// (live schema 2026-08-23): <see cref="ProjectId"/> required;
/// <see cref="EnvironmentId"/> and <see cref="Name"/> optional. There is
/// no <c>region</c> field — Tigris region travels on the
/// <c>EnvironmentConfig.buckets</c> patch.
/// </summary>
public sealed class BucketCreateInput
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public required string ProjectId { get; set; }

    /// <summary>
    /// Gets or sets the environment id. Optional. Live schema marks
    /// deploying instances from this field as unimplemented.
    /// </summary>
    [JsonPropertyName("environmentId")]
    public required string EnvironmentId { get; set; }

    /// <summary>Gets or sets the bucket display name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

/// <summary>
/// Confirmed <c>EnvironmentConfig</c> patch (JSON Schema
/// <c>https://backboard.railway.com/schema/environment.schema.json</c>,
/// live 2026-08-23). Apply sends only the slice in use: <c>buckets</c>
/// after <c>bucketCreate</c>, or <c>services</c> for private-registry
/// credentials. Omit unset; do not send <c>null</c>.
/// </summary>
public sealed class EnvironmentConfigInput
{
    /// <summary>
    /// Gets or sets bucket-instance entries keyed by the project bucket id
    /// returned from <c>bucketCreate</c>.
    /// </summary>
    [JsonPropertyName("buckets")]
    public Dictionary<string, EnvironmentConfigBucket>? Buckets { get; set; }

    /// <summary>
    /// Gets or sets service entries keyed by the Railway service id.
    /// Used to set <c>deploy.registryCredentials</c>.
    /// </summary>
    [JsonPropertyName("services")]
    public Dictionary<string, EnvironmentConfigService>? Services { get; set; }
}

/// <summary>
/// Confirmed <c>EnvironmentConfig.services</c> additionalProperties object.
/// Only <c>deploy</c> is sent on the registry-credentials path.
/// </summary>
public sealed class EnvironmentConfigService
{
    /// <summary>Gets or sets the deploy slice for this service.</summary>
    [JsonPropertyName("deploy")]
    public EnvironmentConfigDeploy? Deploy { get; set; }
}

/// <summary>
/// Confirmed <c>EnvironmentConfig.services.{id}.deploy</c> object.
/// Only <c>registryCredentials</c> is sent on this path.
/// </summary>
public sealed class EnvironmentConfigDeploy
{
    /// <summary>
    /// Gets or sets private registry credentials.
    /// Schema: <c>{ username, password }</c> or null. No extra fields.
    /// Railway Pro encrypts them at rest. Never persist them.
    /// </summary>
    [JsonPropertyName("registryCredentials")]
    public EnvironmentConfigRegistryCredentials? RegistryCredentials { get; set; }
}

/// <summary>
/// Confirmed <c>deploy.registryCredentials</c>: username and password
/// only. GHCR's dashboard is token-only; the schema still wants both.
/// </summary>
public sealed class EnvironmentConfigRegistryCredentials
{
    /// <summary>Gets or sets the registry username.</summary>
    [JsonPropertyName("username")]
    public required string Username { get; set; }

    /// <summary>Gets or sets the registry password or token.</summary>
    [JsonPropertyName("password")]
    public required string Password { get; set; }
}

/// <summary>
/// Confirmed <c>EnvironmentConfig.buckets</c> additionalProperties object:
/// <c>region</c>, <c>isCreated</c>, <c>isDeleted</c>. No other fields.
/// </summary>
public sealed class EnvironmentConfigBucket
{
    /// <summary>
    /// Gets or sets the Tigris airport code (<c>iad</c>, <c>sjc</c>,
    /// <c>ams</c>, <c>sin</c>). Not a compute <c>Region.region</c> id.
    /// </summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    /// <summary>Gets or sets whether this patch creates the instance.</summary>
    [JsonPropertyName("isCreated")]
    public bool? IsCreated { get; set; }

    /// <summary>Gets or sets whether this patch deletes the instance. Unused on create.</summary>
    [JsonPropertyName("isDeleted")]
    public bool? IsDeleted { get; set; }
}

/// <summary>Data wrapper for <c>environmentStageChanges</c>.</summary>
public sealed class EnvironmentStageChangesData
{
    /// <summary>Gets or sets the staged patch.</summary>
    [JsonPropertyName("environmentStageChanges")]
    public RailwayEnvironmentPatch? EnvironmentStageChanges { get; set; }
}

/// <summary>Confirmed <c>EnvironmentPatch</c> fields selected after stage.</summary>
public sealed class RailwayEnvironmentPatch
{
    /// <summary>Gets or sets the patch id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the patch status.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

/// <summary>Payload for id/name resources.</summary>
public sealed class RailwayNamedResource
{
    /// <summary>Number of staged changes on an environment, when reported.</summary>
    [JsonPropertyName("unmergedChangesCount")]
    public int? UnmergedChangesCount { get; set; }

    /// <summary>Service kind returned by project.services. Null for ordinary services.</summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    /// <summary>Gets or sets the id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

/// <summary>Relay edge wrapping a named Railway resource.</summary>
public sealed class RailwayNamedResourceEdge
{
    /// <summary>Gets or sets the node.</summary>
    [JsonPropertyName("node")]
    public RailwayNamedResource? Node { get; set; }
}

/// <summary>Relay connection of named Railway resources.</summary>
public sealed class RailwayNamedResourceConnection
{
    /// <summary>Cursor information for project inventory queries.</summary>
    [JsonPropertyName("pageInfo")]
    public RailwayPageInfo? PageInfo { get; set; }

    /// <summary>Gets or sets the edges.</summary>
    [JsonPropertyName("edges")]
    public List<RailwayNamedResourceEdge>? Edges { get; set; }
}

/// <summary>Project payload returned by <c>projectCreate</c>.</summary>
public sealed class RailwayProject
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the project name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Gets or sets environments created with the project (typically <c>production</c>).</summary>
    [JsonPropertyName("environments")]
    public RailwayNamedResourceConnection? Environments { get; set; }

    /// <summary>Gets or sets services already on the project (used to adopt existing resources).</summary>
    [JsonPropertyName("services")]
    public RailwayNamedResourceConnection? Services { get; set; }

    /// <summary>
    /// Gets or sets buckets already on the project (used to adopt existing
    /// <c>Kind = bucket</c> resources by name). Never treat a service id as a bucket id.
    /// </summary>
    [JsonPropertyName("buckets")]
    public RailwayNamedResourceConnection? Buckets { get; set; }
}

internal sealed record FunctionRuntimeData(FunctionRuntimeInfo? FunctionRuntime);
internal sealed record FunctionRuntimeInfo(FunctionVersion? LatestVersion);
internal sealed record FunctionVersion(string? Image);
internal sealed record ServiceInstanceData(InstanceSource? ServiceInstance);
internal sealed record InstanceSource(ServiceSourceInput? Source);
internal sealed record TriggerData(TriggerConnection? DeploymentTriggers);
internal sealed record TriggerConnection(List<TriggerEdge>? Edges, RailwayPageInfo? PageInfo);
internal sealed record TriggerEdge(Trigger? Node);
internal sealed record Trigger(string? Id, string? Repository, string? Branch, bool? CheckSuites);
internal sealed record TriggerUpdateData(Trigger? DeploymentTriggerUpdate);
internal sealed record AutoDeployData(AutoDeployStatus? ServiceInstanceAutoDeployStatus);
internal sealed record AutoDeployStatus(bool? Enabled, bool? CanEnable);
internal sealed record AutoDeployUpdateData(AutoDeployResult? ServiceInstanceAutoDeployUpdate);
internal sealed record AutoDeployResult(bool? Enabled);
internal sealed record VolumeCreateData(RailwayNamedResource? VolumeCreate);
internal sealed record DeploymentEventsData(EventConnection? DeploymentEvents);
internal sealed record EventConnection(List<EventEdge>? Edges);
internal sealed record EventEdge(DeploymentPhase? Node);
internal sealed record DeploymentPhase(string? Step, string? CompletedAt);

internal sealed record DeploymentData(DeploymentStatus? Deployment);
internal sealed record DeploymentStatus(string? Status);

/// <summary>Data wrapper for the documented <c>project(id)</c> query.</summary>
public sealed class ProjectData
{
    /// <summary>Gets or sets the project.</summary>
    [JsonPropertyName("project")]
    public RailwayProject? Project { get; set; }
}

/// <summary>Data wrapper for <c>projectCreate</c>.</summary>
public sealed class ProjectCreateData
{
    /// <summary>Gets or sets the created project.</summary>
    [JsonPropertyName("projectCreate")]
    public RailwayProject? ProjectCreate { get; set; }
}

/// <summary>Data wrapper for <c>environmentCreate</c>.</summary>
public sealed class EnvironmentCreateData
{
    /// <summary>Gets or sets the created environment.</summary>
    [JsonPropertyName("environmentCreate")]
    public RailwayNamedResource? EnvironmentCreate { get; set; }
}

/// <summary>Data wrapper for <c>serviceCreate</c>.</summary>
public sealed class ServiceCreateData
{
    /// <summary>Gets or sets the created service.</summary>
    [JsonPropertyName("serviceCreate")]
    public RailwayNamedResource? ServiceCreate { get; set; }
}

/// <summary>Template document returned by <c>template(code:)</c>.</summary>
public sealed class RailwayTemplate
{
    /// <summary>Gets or sets the template id returned by Railway. Do not invent this value.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the template code (<c>postgres</c> or <c>redis</c>).</summary>
    [JsonPropertyName("code")]
    public string? Code { get; set; }

    /// <summary>Gets or sets the serialized config that must be passed to <c>templateDeployV2</c>.</summary>
    [JsonPropertyName("serializedConfig")]
    public JsonElement SerializedConfig { get; set; }
}

/// <summary>Data wrapper for <c>templateDeployV2</c>.</summary>
public sealed class TemplateDeployV2Data
{
    /// <summary>Gets or sets the deploy result.</summary>
    [JsonPropertyName("templateDeployV2")]
    public TemplateDeployV2Result? TemplateDeployV2 { get; set; }
}

/// <summary>Result of <c>templateDeployV2</c>.</summary>
public sealed class TemplateDeployV2Result
{
    /// <summary>Gets or sets the project id.</summary>
    [JsonPropertyName("projectId")]
    public string? ProjectId { get; set; }

    /// <summary>Gets or sets the workflow id used with <c>workflowStatus</c>.</summary>
    [JsonPropertyName("workflowId")]
    public string? WorkflowId { get; set; }
}

/// <summary>Data wrapper for <c>workflowStatus</c>.</summary>
public sealed class WorkflowStatusData
{
    /// <summary>Gets or sets the workflow status payload.</summary>
    [JsonPropertyName("workflowStatus")]
    public WorkflowStatusResult? WorkflowStatus { get; set; }
}

/// <summary>Status payload for a Railway workflow.</summary>
public sealed class WorkflowStatusResult
{
    /// <summary>Gets or sets the status string (for example <c>Complete</c> or <c>Error</c>).</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    /// <summary>Gets or sets an error message when the workflow failed.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

/// <summary>Data wrapper for <c>bucketCreate</c>.</summary>
public sealed class BucketCreateData
{
    /// <summary>Gets or sets the created bucket.</summary>
    [JsonPropertyName("bucketCreate")]
    public RailwayNamedResource? BucketCreate { get; set; }
}

/// <summary>Data wrapper for <c>bucketS3Credentials</c>.</summary>
public sealed class BucketS3CredentialsData
{
    /// <summary>
    /// Gets or sets the credentials. Railway currently returns an array; a single object
    /// is still accepted. Callers must not persist the secret to plan files or deployment state.
    /// </summary>
    [JsonPropertyName("bucketS3Credentials")]
    [JsonConverter(typeof(BucketS3CredentialsJsonConverter))]
    public BucketS3Credentials? BucketS3Credentials { get; set; }
}

/// <summary>S3-compatible credentials for a Railway bucket.</summary>
public sealed class BucketS3Credentials
{
    /// <summary>Gets or sets the access key id.</summary>
    [JsonPropertyName("accessKeyId")]
    public string? AccessKeyId { get; set; }

    /// <summary>Gets or sets the secret access key. Never write this to plan files.</summary>
    [JsonPropertyName("secretAccessKey")]
    public string? SecretAccessKey { get; set; }

    /// <summary>Gets or sets the S3 endpoint.</summary>
    [JsonPropertyName("endpoint")]
    public string? Endpoint { get; set; }

    /// <summary>Gets or sets the region.</summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    /// <summary>Gets or sets the S3 bucket name returned as <c>bucketName</c>.</summary>
    [JsonPropertyName("bucketName")]
    public string? BucketName { get; set; }

    /// <summary>
    /// Gets or sets Railway's addressing style (<c>virtual</c> or
    /// <c>path</c>). Confirmed on live <c>BucketS3CompatibleCredentials</c>.
    /// Maps to <c>ForcePathStyle</c> (<c>virtual</c> → false,
    /// <c>path</c> → true). Prefer this over hostname string checks.
    /// </summary>
    [JsonPropertyName("urlStyle")]
    public string? UrlStyle { get; set; }
}

/// <summary>Data wrapper for <c>serviceDomainCreate</c>.</summary>
public sealed class ServiceDomainCreateData
{
    /// <summary>Gets or sets the created domain.</summary>
    [JsonPropertyName("serviceDomainCreate")]
    public RailwayServiceDomain? ServiceDomainCreate { get; set; }
}

/// <summary>Railway-provided HTTP domain.</summary>
public sealed class RailwayServiceDomain
{
    /// <summary>Gets or sets the domain id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the hostname.</summary>
    [JsonPropertyName("domain")]
    public string? Domain { get; set; }
}

/// <summary>Data wrapper for the <c>domains</c> query.</summary>
public sealed class DomainsData
{
    /// <summary>Gets or sets Railway-provided and custom domains.</summary>
    [JsonPropertyName("domains")]
    public RailwayAllDomains? Domains { get; set; }
}

/// <summary>Confirmed <c>AllDomains</c> payload.</summary>
public sealed class RailwayAllDomains
{
    /// <summary>Gets or sets custom hostnames on the service.</summary>
    [JsonPropertyName("customDomains")]
    public List<RailwayCustomDomain>? CustomDomains { get; set; }

    /// <summary>Gets or sets Railway-provided <c>*.up.railway.app</c> domains.</summary>
    [JsonPropertyName("serviceDomains")]
    public List<RailwayServiceDomain>? ServiceDomains { get; set; }
}

/// <summary>Data wrapper for <c>customDomain</c>.</summary>
public sealed class CustomDomainData
{
    /// <summary>Gets or sets the custom domain.</summary>
    [JsonPropertyName("customDomain")]
    public RailwayCustomDomain? CustomDomain { get; set; }
}

/// <summary>Data wrapper for <c>customDomainCreate</c>.</summary>
public sealed class CustomDomainCreateData
{
    /// <summary>Gets or sets the created custom domain.</summary>
    [JsonPropertyName("customDomainCreate")]
    public RailwayCustomDomain? CustomDomainCreate { get; set; }
}

/// <summary>Data wrapper for <c>customDomainUpdate</c>.</summary>
public sealed class CustomDomainUpdateData
{
    /// <summary>Gets or sets whether Railway accepted the port change.</summary>
    [JsonPropertyName("customDomainUpdate")]
    public bool Succeeded { get; set; }

    /// <summary>Retained for compatibility. Read DNS details with the customDomain query.</summary>
    [JsonIgnore]
    public RailwayCustomDomain? CustomDomainUpdate { get; set; }
}

/// <summary>Data wrapper for <c>customDomainAvailable</c>.</summary>
public sealed class CustomDomainAvailableData
{
    /// <summary>Gets or sets availability.</summary>
    [JsonPropertyName("customDomainAvailable")]
    public RailwayDomainAvailable? CustomDomainAvailable { get; set; }
}

/// <summary>Confirmed <c>DomainAvailable</c> payload.</summary>
public sealed class RailwayDomainAvailable
{
    /// <summary>Gets or sets whether the hostname can be added.</summary>
    [JsonPropertyName("available")]
    public bool Available { get; set; }

    /// <summary>Gets or sets Railway's availability message.</summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// Confirmed <c>CustomDomain</c> fields used by apply (live schema
/// 2026-08-20). <c>verificationToken</c> lives on
/// <see cref="Status"/>, not on a DNS record.
/// </summary>
public sealed class RailwayCustomDomain
{
    /// <summary>Gets or sets the custom domain id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the hostname.</summary>
    [JsonPropertyName("domain")]
    public string? Domain { get; set; }

    /// <summary>Gets or sets the optional target port.</summary>
    [JsonPropertyName("targetPort")]
    public int? TargetPort { get; set; }

    /// <summary>Gets or sets DNS and certificate status.</summary>
    [JsonPropertyName("status")]
    public RailwayCustomDomainStatus? Status { get; set; }
}

/// <summary>Confirmed <c>CustomDomainStatus</c> fields used by apply.</summary>
public sealed class RailwayCustomDomainStatus
{
    /// <summary>Gets or sets routing and challenge DNS records as Railway returned them.</summary>
    [JsonPropertyName("dnsRecords")]
    public List<RailwayDnsRecord>? DnsRecords { get; set; }

    /// <summary>
    /// Gets or sets the verification TXT token. Lives on this status object,
    /// not on <see cref="RailwayDnsRecord"/>. Never written to the plan or
    /// deployment state.
    /// </summary>
    [JsonPropertyName("verificationToken")]
    public string? VerificationToken { get; set; }

    /// <summary>Gets or sets the verification TXT host.</summary>
    [JsonPropertyName("verificationDnsHost")]
    public string? VerificationDnsHost { get; set; }

    /// <summary>Gets or sets whether Railway has verified the hostname.</summary>
    [JsonPropertyName("verified")]
    public bool Verified { get; set; }

    /// <summary>
    /// Gets or sets certificate status (live enum
    /// <c>CertificateStatus</c>, for example
    /// <c>CERTIFICATE_STATUS_TYPE_VALID</c>).
    /// </summary>
    [JsonPropertyName("certificateStatus")]
    public string? CertificateStatus { get; set; }
}

/// <summary>
/// Confirmed <c>DNSRecords</c> fields used by the deploy report. Record
/// types are reported as Railway returned them; this integration does not
/// rewrite them to A records.
/// </summary>
public sealed class RailwayDnsRecord
{
    /// <summary>Gets or sets the fully-qualified name.</summary>
    [JsonPropertyName("fqdn")]
    public string? Fqdn { get; set; }

    /// <summary>Gets or sets the record type (for example <c>DNS_RECORD_TYPE_CNAME</c>).</summary>
    [JsonPropertyName("recordType")]
    public string? RecordType { get; set; }

    /// <summary>Gets or sets the value Railway wants configured.</summary>
    [JsonPropertyName("requiredValue")]
    public string? RequiredValue { get; set; }

    /// <summary>Gets or sets the record purpose (for example <c>DNS_RECORD_PURPOSE_TRAFFIC_ROUTE</c>).</summary>
    [JsonPropertyName("purpose")]
    public string? Purpose { get; set; }

    /// <summary>Gets or sets propagation status (for example <c>DNS_RECORD_STATUS_REQUIRES_UPDATE</c>).</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

/// <summary>Data wrapper for the <c>template</c> query.</summary>
public sealed class TemplateData
{
    /// <summary>Gets or sets the template.</summary>
    [JsonPropertyName("template")]
    public RailwayTemplate? Template { get; set; }
}

/// <summary>
/// Railway's live <c>bucketS3Credentials</c> field returns an array of credential objects.
/// Older snapshots returned a single object. Accept both without failing deserialize.
/// </summary>
internal sealed class BucketS3CredentialsJsonConverter : JsonConverter<BucketS3Credentials>
{
    private static readonly JsonSerializerOptions InnerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public override BucketS3Credentials? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.StartObject:
                return JsonSerializer.Deserialize<BucketS3Credentials>(ref reader, InnerOptions);
            case JsonTokenType.StartArray:
                var list = JsonSerializer.Deserialize<List<BucketS3Credentials>>(ref reader, InnerOptions);
                return list is { Count: > 0 } ? list[0] : null;
            default:
                throw new JsonException($"Unexpected token {reader.TokenType} for bucketS3Credentials.");
        }
    }

    public override void Write(Utf8JsonWriter writer, BucketS3Credentials value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, InnerOptions);
}

/// <summary>Data wrapper for the confirmed <c>environment</c> query.</summary>
public sealed class EnvironmentData
{
    /// <summary>Gets or sets the environment, including volume instances.</summary>
    [JsonPropertyName("environment")]
    public RailwayEnvironmentPayload? Environment { get; set; }
}

/// <summary>
/// Confirmed <c>Environment</c> fields used to resolve a
/// <c>VolumeInstance</c> after official Postgres template deploy (live
/// schema 2026-08-20).
/// </summary>
public sealed class RailwayEnvironmentPayload
{
    /// <summary>
    /// Gets or sets volume instances. Relay connection
    /// <c>EnvironmentVolumeInstancesConnection</c>.
    /// </summary>
    [JsonPropertyName("volumeInstances")]
    public RailwayVolumeInstanceConnection? VolumeInstances { get; set; }
}

/// <summary>Confirmed <c>EnvironmentVolumeInstancesConnection</c>.</summary>
public sealed class RailwayVolumeInstanceConnection
{
    /// <summary>
    /// Gets or sets edges. Edge type is
    /// <c>EnvironmentVolumeInstancesConnectionEdge</c>.
    /// </summary>
    [JsonPropertyName("edges")]
    public List<RailwayVolumeInstanceEdge>? Edges { get; set; }

    /// <summary>Gets or sets pagination info.</summary>
    [JsonPropertyName("pageInfo")]
    public RailwayPageInfo? PageInfo { get; set; }
}

/// <summary>
/// Confirmed <c>EnvironmentVolumeInstancesConnectionEdge</c>
/// (<c>cursor</c>, <c>node</c>).
/// </summary>
public sealed class RailwayVolumeInstanceEdge
{
    /// <summary>Gets or sets the pagination cursor.</summary>
    [JsonPropertyName("cursor")]
    public string? Cursor { get; set; }

    /// <summary>Gets or sets the volume instance.</summary>
    [JsonPropertyName("node")]
    public RailwayVolumeInstance? Node { get; set; }
}

/// <summary>Confirmed <c>PageInfo</c> fields used for project and volume-instance paging.</summary>
public sealed class RailwayPageInfo
{
    /// <summary>Gets or sets whether another page exists.</summary>
    [JsonRequired, JsonPropertyName("hasNextPage")]
    public bool HasNextPage { get; set; }

    /// <summary>Gets or sets the cursor to pass as <c>after</c>.</summary>
    [JsonPropertyName("endCursor")]
    public string? EndCursor { get; set; }
}

/// <summary>
/// Confirmed <c>VolumeInstance</c> fields used by apply (live schema
/// 2026-08-20). Match <see cref="ServiceId"/> to the official Postgres
/// template service id.
/// </summary>
public sealed class RailwayVolumeInstance
{
    /// <summary>Compute region of the attached volume.</summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    /// <summary>Whether the attached volume is scheduled for deletion.</summary>
    [JsonPropertyName("isPendingDeletion")]
    public bool? IsPendingDeletion { get; set; }

    /// <summary>Gets or sets the volume instance id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>Gets or sets the owning service id.</summary>
    [JsonPropertyName("serviceId")]
    public string? ServiceId { get; set; }

    /// <summary>Gets or sets the project-level volume id.</summary>
    [JsonPropertyName("volumeId")]
    public string? VolumeId { get; set; }

    /// <summary>Gets or sets the environment id.</summary>
    [JsonPropertyName("environmentId")]
    public string? EnvironmentId { get; set; }

    /// <summary>Gets or sets the mount path.</summary>
    [JsonPropertyName("mountPath")]
    public string? MountPath { get; set; }
}

/// <summary>Data wrapper for <c>volumeInstanceBackupScheduleList</c>.</summary>
public sealed class VolumeInstanceBackupScheduleListData
{
    /// <summary>
    /// Gets or sets existing schedules. Confirmed return is a list of
    /// <c>VolumeInstanceBackupSchedule</c>, not a connection.
    /// </summary>
    [JsonPropertyName("volumeInstanceBackupScheduleList")]
    public List<RailwayVolumeInstanceBackupSchedule>? VolumeInstanceBackupScheduleList { get; set; }
}

/// <summary>
/// Confirmed <c>VolumeInstanceBackupSchedule</c> fields (live schema
/// 2026-08-20). Persist flatten-safe <see cref="Id"/> only — not backup
/// payloads.
/// </summary>
public sealed class RailwayVolumeInstanceBackupSchedule
{
    /// <summary>Gets or sets the schedule id.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// Gets or sets the kind (<c>DAILY</c>, <c>WEEKLY</c>,
    /// <c>MONTHLY</c>).
    /// </summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    /// <summary>Gets or sets the schedule name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Gets or sets the cron expression Railway assigned.</summary>
    [JsonPropertyName("cron")]
    public string? Cron { get; set; }

    /// <summary>Gets or sets when the schedule was created.</summary>
    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    /// <summary>Gets or sets retention in seconds. Product mapping only.</summary>
    [JsonPropertyName("retentionSeconds")]
    public int? RetentionSeconds { get; set; }
}
