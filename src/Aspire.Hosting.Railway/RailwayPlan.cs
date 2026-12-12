using System.Text.Json.Serialization;

namespace Aspire.Hosting.Railway;

/// <summary>
/// Publish-time plan written to <c>railway-plan.json</c>. Contains expressions and parameter
/// names only — never token values or resolved passwords.
/// </summary>
public sealed class RailwayPlan
{
    /// <summary>
    /// Gets or sets the plan schema version.
    /// </summary>
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = "1.0";

    /// <summary>
    /// Gets or sets the Aspire compute-environment resource name.
    /// </summary>
    [JsonPropertyName("computeEnvironment")]
    public string ComputeEnvironment { get; set; } = "";

    /// <summary>
    /// Gets or sets the Railway environment name (for example <c>production</c> or <c>staging</c>).
    /// </summary>
    [JsonPropertyName("railwayEnvironmentName")]
    public string RailwayEnvironmentName { get; set; } = "";

    /// <summary>
    /// Gets or sets Aspire parameter names that deploy will read. Values are never written.
    /// </summary>
    [JsonPropertyName("parameters")]
    public List<string> Parameters { get; set; } = [];

    /// <summary>
    /// Gets or sets whether an existing Railway project should be adopted.
    /// </summary>
    [JsonPropertyName("adoptExisting")]
    public bool AdoptExisting { get; set; }

    /// <summary>
    /// Gets or sets whether staging should duplicate production when the environment is created.
    /// </summary>
    [JsonPropertyName("duplicateProductionWhenCreatingStaging")]
    public bool DuplicateProductionWhenCreatingStaging { get; set; }

    /// <summary>
    /// Gets or sets whether an empty environment create is opted into (instead of duplicating production).
    /// </summary>
    [JsonPropertyName("createEmptyEnvironment")]
    public bool CreateEmptyEnvironment { get; set; }

    /// <summary>
    /// Gets or sets the container registry endpoint expression, if one was configured.
    /// </summary>
    [JsonPropertyName("containerRegistryEndpoint")]
    public string? ContainerRegistryEndpoint { get; set; }

    /// <summary>
    /// Gets or sets image services and GitHub-backed Railway Websites.
    /// </summary>
    [JsonPropertyName("services")]
    public List<RailwayPlanService> Services { get; set; } = [];

    /// <summary>
    /// Gets or sets Railway-managed databases and buckets.
    /// </summary>
    [JsonPropertyName("managedServices")]
    public List<RailwayPlanManagedService> ManagedServices { get; set; } = [];

    /// <summary>
    /// Returns whether <paramref name="name"/> is a planned bucket that is
    /// not also a compute service. Leftover image-less Railway services
    /// from earlier previews share this name and must not be adopted or
    /// destroyed as compute.
    /// </summary>
    internal bool IsBucketOnlyName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var isBucket = ManagedServices.Exists(managed =>
            string.Equals(managed.Kind, "bucket", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(managed.Name, name, StringComparison.OrdinalIgnoreCase));
        if (!isBucket)
        {
            return false;
        }

        return !Services.Exists(service =>
            string.Equals(service.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// A compute service entry in <see cref="RailwayPlan"/>.
/// </summary>
public sealed class RailwayPlanService
{
    /// <summary>
    /// Gets or sets the Aspire / Railway service name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>
    /// Gets or sets the image source expression (parameter or resource name), never a resolved digest secret.
    /// </summary>
    [JsonPropertyName("image")]
    public string? Image { get; set; }

    /// <summary>GitHub owner/repo for a Railway Website. Mutually exclusive with image.</summary>
    [JsonPropertyName("websiteRepository")]
    public string? WebsiteRepository { get; set; }

    /// <summary>GitHub owner/repo for an ordinary Railway service built from source.</summary>
    [JsonPropertyName("gitHubRepository")]
    public string? GitHubRepository { get; set; }

    /// <summary>Single Railway Function TypeScript file relative to the AppHost directory.</summary>
    [JsonPropertyName("functionSourcePath")]
    public string? FunctionSourcePath { get; set; }

    /// <summary>Optional numeric Bun runtime version. Omit to query Railway for the latest image.</summary>
    [JsonPropertyName("functionRuntimeVersion")]
    public string? FunctionRuntimeVersion { get; set; }


    /// <summary>Git branch to deploy from the repository.</summary>
    [JsonPropertyName("branch")]
    public string? Branch { get; set; }

    /// <summary>Wait for GitHub checks on the matching deployment trigger.</summary>
    [JsonPropertyName("waitForChecks")]
    public bool? WaitForChecks { get; set; }

    /// <summary>Enable or disable automatic GitHub deployments.</summary>
    [JsonPropertyName("autoDeploy")]
    public bool? AutoDeploy { get; set; }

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

    /// <summary>Service volume target from Aspire WithVolume.</summary>
    [JsonPropertyName("volumeMountPath")]
    public string? VolumeMountPath { get; set; }

    internal bool RequiresImage => WebsiteRepository is null && GitHubRepository is null && FunctionSourcePath is null;
    internal string? Repository => WebsiteRepository ?? GitHubRepository;

    /// <summary>Optional repository root for a Website build.</summary>
    [JsonPropertyName("rootDirectory")]
    public string? RootDirectory { get; set; }

    /// <summary>Optional repository build command. Stored verbatim, never include secrets.</summary>
    [JsonPropertyName("buildCommand")]
    public string? BuildCommand { get; set; }

    /// <summary>
    /// Gets or sets environment entries as Railway reference expressions, parameter names, or literals.
    /// </summary>
    [JsonPropertyName("environment")]
    public Dictionary<string, string> Environment { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the official Railway <c>Region.region</c> id when a single
    /// region was requested. Plan JSON stores the GraphQL string
    /// (<c>us-west2</c>, <c>us-east4-eqdc4a</c>, <c>europe-west4-drams3a</c>,
    /// <c>asia-southeast1-eqsg3a</c>). AppHosts set <see cref="RailwayRegion"/>
    /// on <see cref="RailwayServiceResource"/>; unknown strings fail at apply.
    /// </summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }

    /// <summary>
    /// Gets or sets the replica count from Aspire <c>WithReplicas</c> /
    /// <c>ReplicaAnnotation</c>. Omitted when the annotation is absent.
    /// </summary>
    [JsonPropertyName("replicas")]
    public int? Replicas { get; set; }

    /// <summary>
    /// Gets or sets whether <c>sleepApplication</c> was requested. Plan JSON uses
    /// <c>serverless</c>; GraphQL writes <c>sleepApplication</c>.
    /// </summary>
    [JsonPropertyName("serverless")]
    public bool? Serverless { get; set; }

    /// <summary>
    /// Gets or sets per-replica vCPU from <c>PublishAsRailwayService</c>.
    /// Omitted when unset. GraphQL writes <c>vCPUs</c>.
    /// </summary>
    [JsonPropertyName("cpu")]
    public double? Cpu { get; set; }

    /// <summary>
    /// Gets or sets per-replica memory in GB from <c>PublishAsRailwayService</c>.
    /// Omitted when unset. GraphQL writes <c>memoryGB</c>.
    /// </summary>
    [JsonPropertyName("memoryGb")]
    public double? MemoryGb { get; set; }

    /// <summary>
    /// Gets or sets official <c>Region.region</c> id to replica count when
    /// multi-region scale was requested. Keys are GraphQL strings; AppHosts
    /// set <see cref="RailwayRegion"/> on <see cref="RailwayServiceResource"/>.
    /// </summary>
    [JsonPropertyName("replicaRegions")]
    public Dictionary<string, int>? ReplicaRegions { get; set; }

    /// <summary>
    /// Gets or sets the Railway deploy healthcheck path copied from Aspire
    /// <c>WithHttpHealthCheck</c> / <c>HealthCheckAnnotation</c>. Omitted when
    /// no HTTP health check is present. GraphQL writes <c>healthcheckPath</c>.
    /// Railway probes until HTTP 200; a non-200 Aspire statusCode is ignored.
    /// </summary>
    [JsonPropertyName("healthcheckPath")]
    public string? HealthcheckPath { get; set; }

    /// <summary>
    /// Gets or sets the Railway deploy healthcheck timeout in seconds from
    /// <c>PublishAsRailwayService</c>. Omitted when unset (Railway default 300).
    /// GraphQL writes <c>healthcheckTimeout</c>.
    /// </summary>
    [JsonPropertyName("healthcheckTimeout")]
    public int? HealthcheckTimeout { get; set; }

    /// <summary>
    /// Gets or sets the GraphQL <c>RestartPolicyType</c> string when a restart
    /// policy was requested. Plan JSON stores <c>ON_FAILURE</c>,
    /// <c>ALWAYS</c>, or <c>NEVER</c>. AppHosts set
    /// <see cref="RailwayRestartPolicy"/> on <see cref="RailwayServiceResource"/>;
    /// unknown strings fail at apply. Omitted when unset (Railway default On
    /// Failure). GraphQL writes <c>restartPolicyType</c>.
    /// </summary>
    [JsonPropertyName("restartPolicyType")]
    public string? RestartPolicyType { get; set; }

    /// <summary>
    /// Gets or sets the maximum restart retries from
    /// <c>PublishAsRailwayService</c>. Omitted when unset (Railway default 10).
    /// GraphQL writes <c>restartPolicyMaxRetries</c>.
    /// </summary>
    [JsonPropertyName("restartPolicyMaxRetries")]
    public int? RestartPolicyMaxRetries { get; set; }

    /// <summary>
    /// Gets or sets the Railway start command from
    /// <c>PublishAsRailwayService</c>. Omitted when unset so the image
    /// ENTRYPOINT/CMD applies. GraphQL writes <c>startCommand</c>.
    /// </summary>
    [JsonPropertyName("startCommand")]
    public string? StartCommand { get; set; }

    /// <summary>
    /// Gets or sets the Railway pre-deploy command steps from
    /// <c>PublishAsRailwayService</c> <c>PreDeployCommand</c> (one-element
    /// array). Omitted when unset or empty. GraphQL writes
    /// <c>preDeployCommand</c> (<c>[String!]</c>).
    /// </summary>
    [JsonPropertyName("preDeployCommand")]
    public List<string>? PreDeployCommand { get; set; }

    /// <summary>
    /// Gets or sets overlap seconds from
    /// <c>PublishAsRailwayService</c> <c>OverlapSeconds</c>. Omitted when
    /// unset. GraphQL writes <c>overlapSeconds</c> (Int). In-deploy
    /// lifecycle, not <c>aspire destroy</c>.
    /// </summary>
    [JsonPropertyName("overlapSeconds")]
    public int? OverlapSeconds { get; set; }

    /// <summary>
    /// Gets or sets draining seconds from
    /// <c>PublishAsRailwayService</c> <c>DrainingSeconds</c>. Omitted when
    /// unset. GraphQL writes <c>drainingSeconds</c> (Int). In-deploy
    /// lifecycle, not <c>aspire destroy</c>.
    /// </summary>
    [JsonPropertyName("drainingSeconds")]
    public int? DrainingSeconds { get; set; }

    /// <summary>
    /// Gets or sets the Railway cron schedule from
    /// <c>PublishAsRailwayService</c> <c>CronSchedule</c>. Omitted when
    /// unset (always-on). GraphQL writes <c>cronSchedule</c> (String).
    /// Five-field crontab, UTC, minimum every 5 minutes.
    /// </summary>
    [JsonPropertyName("cronSchedule")]
    public string? CronSchedule { get; set; }

    /// <summary>
    /// Gets or sets custom hostnames from
    /// <c>PublishAsRailwayService</c> <c>CustomDomains</c>. Omitted when
    /// empty. Hostnames only — never verification tokens. Deploy creates or
    /// adopts via confirmed <c>customDomainCreate</c> / <c>domains</c>.
    /// </summary>
    [JsonPropertyName("customDomains")]
    public List<string>? CustomDomains { get; set; }

    /// <summary>
    /// Gets or sets the Aspire HTTP endpoint target port when present.
    /// Omitted when unset. Sent as optional GraphQL <c>targetPort</c> on
    /// <c>serviceDomainCreate</c> and <c>customDomainCreate</c>.
    /// </summary>
    [JsonPropertyName("targetPort")]
    public int? TargetPort { get; set; }
}

/// <summary>
/// A managed database or bucket entry in <see cref="RailwayPlan"/>.
/// </summary>
public sealed class RailwayPlanManagedService
{
    // The template code is not necessarily the service name (mongo vs MongoDB).
    internal bool RequiresTemplateNameLookup => TemplateCode is "mysql" or "mongo";

    internal bool MatchesServiceName(string name) =>
        string.Equals(Name, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(TemplateCode, name, StringComparison.OrdinalIgnoreCase) ||
        (TemplateCode == "mongo" && string.Equals(name, "MongoDB", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Gets or sets the Aspire resource name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>
    /// Gets or sets the kind (<c>postgres</c>, <c>redis</c>, <c>mysql</c>, <c>mongo</c>, <c>bucket</c>).
    /// </summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    /// <summary>
    /// Gets or sets the Railway template code when this entry is a template service.
    /// </summary>
    [JsonPropertyName("templateCode")]
    public string? TemplateCode { get; set; }

    /// <summary>
    /// Gets or sets the private Railway reference variable name, if any.
    /// </summary>
    [JsonPropertyName("privateReferenceVariable")]
    public string? PrivateReferenceVariable { get; set; }

    /// <summary>
    /// Gets or sets requested volume backup schedule kinds
    /// (<c>DAILY</c>, <c>WEEKLY</c>, <c>MONTHLY</c>) for official
    /// Postgres. Omitted when empty. GraphQL writes
    /// <c>volumeInstanceBackupScheduleUpdate(kinds:)</c>. Unset leaves
    /// the dashboard as-is. Hostnames and tokens are never involved.
    /// </summary>
    [JsonPropertyName("volumeBackupScheduleKinds")]
    public List<string>? VolumeBackupScheduleKinds { get; set; }

    /// <summary>
    /// Gets or sets the managed-service region. Buckets store Tigris
    /// airport codes (<c>iad</c> / <c>sjc</c> / <c>ams</c> / <c>sin</c>).
    /// Database templates store compute <c>Region.region</c> ids.
    /// Omitted when unset. Tokens are never involved.
    /// </summary>
    [JsonPropertyName("region")]
    public string? Region { get; set; }
}
