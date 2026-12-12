using System.Text.Json.Nodes;

using Aspire.Hosting.Pipelines;

namespace Aspire.Hosting.Railway;

/// <summary>
/// Inputs for <see cref="RailwayGraphQLApplyService"/> that are resolved by the pipeline
/// (token, adopt IDs, images) and are never written to <c>railway-plan.json</c>.
/// </summary>
public sealed class RailwayApplyRequest
{
    /// <summary>Gets or sets the account or workspace token. Never logged or written to plan files.</summary>
    public required string Token { get; init; }

    /// <summary>Gets or sets an adopted Railway project id, when <c>AsExisting</c> or state already has one.</summary>
    public string? AdoptedProjectId { get; init; }

    /// <summary>Gets or sets an adopted Railway environment id.</summary>
    public string? AdoptedEnvironmentId { get; init; }

    /// <summary>Gets or sets whether staging should duplicate production when the environment is created.</summary>
    public bool DuplicateProductionWhenCreatingStaging { get; init; } = true;

    /// <summary>Gets or sets whether a missing environment should be created empty.</summary>
    public bool CreateEmptyEnvironment { get; init; }

    // Populated only by the AppHost. A plan supplied to ApplyAsync cannot read local files.
    internal Dictionary<string, string> FunctionCommands { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets resolved container image references keyed by Railway service name.</summary>
    public Dictionary<string, string> ServiceImages { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets resolved registry username and password. Deploy-time
    /// only — never written to plan files or deployment state.
    /// </summary>
    public RailwayRegistryCredentials? RegistryCredentials { get; init; }

    /// <summary>Gets or sets Railway service names that should receive a public HTTP domain.</summary>
    public HashSet<string> ExternalHttpServices { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets resolved environment values keyed by Railway service name, then variable name.
    /// Deploy fills this with connection-string / parameter values; the plan itself stays
    /// secret-safe (parameter names and Railway expressions only).
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> ResolvedServiceEnvironment { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Result of a GraphQL apply. Contains Railway ids only — never tokens or bucket secrets.
/// </summary>
public sealed class RailwayApplyResult
{
    internal Dictionary<string, string> VolumeIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the Railway project id that was created or adopted.</summary>
    public required string ProjectId { get; init; }

    /// <summary>Gets the Railway environment id that was created or adopted.</summary>
    public required string EnvironmentId { get; init; }

    /// <summary>Gets the production environment id when it is known (used to duplicate staging).</summary>
    public string? ProductionEnvironmentId { get; init; }

    /// <summary>Gets whether the project was created during this apply.</summary>
    public bool CreatedProject { get; init; }

    /// <summary>Gets whether the environment was created during this apply.</summary>
    public bool CreatedEnvironment { get; init; }

    /// <summary>Gets service ids keyed by Railway service name.</summary>
    public Dictionary<string, string> ServiceIds { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets service names as Railway returned them from <c>project(id)</c> (original casing).
    /// Used to rewrite <c>${{postgres.DATABASE_URL}}</c> to the live service name.
    /// </summary>
    public HashSet<string> AdoptedRailwayServiceNames { get; init; } = new(StringComparer.Ordinal);

    // Resolve template aliases at deploy time only. State stores ids.
    internal Dictionary<string, string> TemplateServiceNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets bucket ids keyed by Aspire resource name.</summary>
    public Dictionary<string, string> BucketIds { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets created or adopted custom-domain ids keyed by hostname. Flatten-safe
    /// objects only — never verification tokens or DNS secrets.
    /// </summary>
    public Dictionary<string, string> CustomDomainIds { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets Railway-provided <c>*.up.railway.app</c> domain ids keyed by
    /// service name. Includes ids this apply created and ids adopted from
    /// <c>domains.serviceDomains</c>. Flatten-safe objects only — never tokens.
    /// </summary>
    public Dictionary<string, string> CreatedServiceDomainIds { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets custom-domain ids this apply (or a previous apply) created, keyed by hostname.
    /// Adopted hostnames stay out of this map so destroy can skip them.
    /// </summary>
    public Dictionary<string, string> CreatedCustomDomainIds { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets service ids this integration created (not name-adopted), keyed by
    /// Railway service name. Used by destroy; not a second ledger.
    /// </summary>
    public Dictionary<string, string> CreatedServiceIds { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets volume instance ids keyed by managed service name.
    /// Flatten-safe objects only — never backup payloads.
    /// </summary>
    public Dictionary<string, string> VolumeInstanceIds { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets volume backup schedule ids keyed by
    /// <c>{serviceName}-{kind}</c> (for example <c>postgres-DAILY</c>).
    /// Flatten-safe objects only — never backup payloads. Keys must not
    /// contain colons (Aspire's file state manager flattens on <c>:</c>).
    /// </summary>
    public Dictionary<string, string> VolumeBackupScheduleIds { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets template codes that were applied (or already present) in this environment.</summary>
    public List<string> AppliedTemplateCodes { get; init; } = [];

    /// <summary>Gets warning messages that were reported without failing the apply.</summary>
    public List<string> Warnings { get; init; } = [];

    /// <summary>
    /// Gets resolved S3 connection strings keyed by bucket resource name.
    /// In-memory only — never written to plan files or deployment state.
    /// </summary>
    public Dictionary<string, string> BucketConnectionStrings { get; init; } =
        new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Tunables for GraphQL apply. Tests set poll intervals to zero so they stay offline and fast.
/// </summary>
public sealed class RailwayApplyOptions
{
    /// <summary>Delay between checks for submitted service deployments.</summary>
    public TimeSpan DeploymentPollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Maximum wait for the group of submitted service deployments.</summary>
    public TimeSpan DeploymentTimeout { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Gets or sets how long to wait between <c>workflowStatus</c> polls.</summary>
    public TimeSpan WorkflowPollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets or sets the maximum time to wait for a template workflow.</summary>
    public TimeSpan WorkflowTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets or sets how long to wait between <c>bucketS3Credentials</c> retries after
    /// <c>bucketCreate</c> while Railway provisions a <c>BucketInstance</c>.
    /// </summary>
    public TimeSpan BucketCredentialsPollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets or sets the maximum time to wait for <c>bucketS3Credentials</c> after a
    /// real <c>bucketCreate</c>.
    /// </summary>
    public TimeSpan BucketCredentialsTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Gets or sets how long to wait between <c>environment.volumeInstances</c>
    /// retries after official Postgres template deploy while Railway
    /// provisions a <c>VolumeInstance</c>.
    /// </summary>
    public TimeSpan VolumeInstancePollInterval { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets or sets the maximum time to wait for a matching
    /// <c>VolumeInstance</c> after template deploy.
    /// </summary>
    public TimeSpan VolumeInstanceTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets or sets the time provider used for workflow, bucket-credential, and volume-instance deadlines. Tests may substitute a fake.</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;
}

/// <summary>
/// Inputs for <see cref="RailwayGraphQLDestroyService"/>. Token and adopt
/// ids are resolved by the pipeline and never written to plan files.
/// </summary>
public sealed class RailwayDestroyRequest
{
    /// <summary>Gets or sets the account or workspace token. Never logged or written to plan files.</summary>
    public required string Token { get; init; }

    /// <summary>Gets or sets an adopted Railway project id, when <c>AsExisting</c>.</summary>
    public string? AdoptedProjectId { get; init; }

    /// <summary>Gets or sets an adopted Railway environment id, when <c>AsExisting</c>.</summary>
    public string? AdoptedEnvironmentId { get; init; }
}

/// <summary>
/// Result of a GraphQL destroy. Contains names and skip reasons only — never tokens.
/// </summary>
public sealed class RailwayDestroyResult
{
    /// <summary>Gets resources that were deleted with a confirmed mutation.</summary>
    public List<string> Deleted { get; } = [];

    /// <summary>Gets resources that were skipped, with a reason.</summary>
    public List<string> Skipped { get; } = [];

    /// <summary>Gets warning messages that were reported without failing destroy.</summary>
    public List<string> Warnings { get; } = [];
}

/// <summary>
/// Snapshot of Railway ids stored in <see cref="IDeploymentStateManager"/>.
/// </summary>
internal sealed class RailwayDeploymentSnapshot
{
    public Dictionary<string, string> VolumeIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? ProjectId { get; set; }
    public string? EnvironmentId { get; set; }
    public string? ProductionEnvironmentId { get; set; }
    public bool? CreatedProject { get; set; }
    public bool? CreatedEnvironment { get; set; }
    public Dictionary<string, string> EnvironmentIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ServiceIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> CreatedServiceIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> BucketIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> CustomDomainIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> CreatedCustomDomainIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> CreatedServiceDomainIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> VolumeInstanceIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> VolumeBackupScheduleIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> TemplateCodes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ProductionServiceIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ProductionBucketIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ProductionTemplateCodes { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Reads and writes Railway deployment ids. Never stores tokens or bucket secrets.
/// </summary>
internal static class RailwayDeploymentStateStore
{
    internal const string ProjectIdKey = "ProjectId";
    internal const string EnvironmentIdKey = "EnvironmentId";
    internal const string ProductionEnvironmentIdKey = "ProductionEnvironmentId";
    internal const string EnvironmentIdsKey = "EnvironmentIds";
    internal const string ServicesKey = "Services";
    internal const string BucketsKey = "Buckets";
    internal const string CustomDomainsKey = "CustomDomains";
    internal const string VolumesKey = "Volumes";
    internal const string VolumeInstancesKey = "VolumeInstances";
    internal const string VolumeBackupSchedulesKey = "VolumeBackupSchedules";
    internal const string TemplatesKey = "Templates";
    internal const string CreatedProjectKey = "CreatedProject";
    internal const string CreatedEnvironmentsKey = "CreatedEnvironments";
    internal const string CreatedServicesKey = "CreatedServices";
    internal const string CreatedCustomDomainsKey = "CreatedCustomDomains";
    internal const string CreatedServiceDomainsKey = "CreatedServiceDomains";

    /// <summary>
    /// Legacy key that stored a JSON array string such as
    /// <c>["postgres"]</c>. Preview.4 never read this; load migrates it.
    /// </summary>
    internal const string AppliedTemplateCodesKey = "AppliedTemplateCodes";

    public static async Task<RailwayDeploymentSnapshot> LoadAsync(
        IDeploymentStateManager stateManager,
        string computeEnvironmentName,
        string railwayEnvironmentName,
        CancellationToken cancellationToken)
    {
        var section = await stateManager.AcquireSectionAsync($"Railway:{computeEnvironmentName}", cancellationToken)
            .ConfigureAwait(false);

        var snapshot = new RailwayDeploymentSnapshot
        {
            ProjectId = ReadString(section.Data, ProjectIdKey),
            ProductionEnvironmentId = ReadString(section.Data, ProductionEnvironmentIdKey),
            CreatedProject = ReadBool(section.Data, CreatedProjectKey)
        };

        CopyStringMap(section.Data[EnvironmentIdsKey] as JsonObject, snapshot.EnvironmentIds);
        if (snapshot.EnvironmentIds.TryGetValue(railwayEnvironmentName, out var scopedEnvironmentId) &&
            !string.IsNullOrWhiteSpace(scopedEnvironmentId))
        {
            snapshot.EnvironmentId = scopedEnvironmentId;
        }
        else if (string.Equals(railwayEnvironmentName, "production", StringComparison.OrdinalIgnoreCase) &&
                 !string.IsNullOrWhiteSpace(snapshot.ProductionEnvironmentId))
        {
            snapshot.EnvironmentId = snapshot.ProductionEnvironmentId;
        }

        var servicesRoot = section.Data[ServicesKey] as JsonObject;
        CopyStringMap(servicesRoot?[railwayEnvironmentName] as JsonObject, snapshot.ServiceIds);
        CopyStringMap(servicesRoot?["production"] as JsonObject, snapshot.ProductionServiceIds);

        var bucketsRoot = section.Data[BucketsKey] as JsonObject;
        CopyStringMap(bucketsRoot?[railwayEnvironmentName] as JsonObject, snapshot.BucketIds);
        CopyStringMap(bucketsRoot?["production"] as JsonObject, snapshot.ProductionBucketIds);

        var customDomainsRoot = section.Data[CustomDomainsKey] as JsonObject;
        CopyStringMap(customDomainsRoot?[railwayEnvironmentName] as JsonObject, snapshot.CustomDomainIds);

        CopyStringMap(section.Data[VolumesKey]?[railwayEnvironmentName] as JsonObject, snapshot.VolumeIds);
        var volumeInstancesRoot = section.Data[VolumeInstancesKey] as JsonObject;
        CopyStringMap(volumeInstancesRoot?[railwayEnvironmentName] as JsonObject, snapshot.VolumeInstanceIds);

        var volumeBackupSchedulesRoot = section.Data[VolumeBackupSchedulesKey] as JsonObject;
        CopyStringMap(volumeBackupSchedulesRoot?[railwayEnvironmentName] as JsonObject, snapshot.VolumeBackupScheduleIds);

        var templatesRoot = section.Data[TemplatesKey] as JsonObject;
        CopyTemplateCodes(templatesRoot?[railwayEnvironmentName], snapshot.TemplateCodes);
        CopyTemplateCodes(templatesRoot?["production"], snapshot.ProductionTemplateCodes);
        CopyTemplateCodes(section.Data[AppliedTemplateCodesKey], snapshot.TemplateCodes);

        var createdEnvironments = section.Data[CreatedEnvironmentsKey] as JsonObject;
        snapshot.CreatedEnvironment = ReadScopedBool(createdEnvironments, railwayEnvironmentName);

        CopyStringMap(section.Data[CreatedServicesKey] as JsonObject, railwayEnvironmentName, snapshot.CreatedServiceIds);
        CopyStringMap(section.Data[CreatedCustomDomainsKey] as JsonObject, railwayEnvironmentName, snapshot.CreatedCustomDomainIds);
        CopyStringMap(section.Data[CreatedServiceDomainsKey] as JsonObject, railwayEnvironmentName, snapshot.CreatedServiceDomainIds);

        return snapshot;
    }

    public static async Task SaveAsync(
        IDeploymentStateManager stateManager,
        string computeEnvironmentName,
        string railwayEnvironmentName,
        RailwayApplyResult result,
        CancellationToken cancellationToken)
    {
        var section = await stateManager.AcquireSectionAsync($"Railway:{computeEnvironmentName}", cancellationToken)
            .ConfigureAwait(false);

        section.Data[ProjectIdKey] = JsonValue.Create(result.ProjectId);
        section.Data[EnvironmentIdKey] = JsonValue.Create(result.EnvironmentId);
        if (!string.IsNullOrWhiteSpace(result.ProductionEnvironmentId))
        {
            section.Data[ProductionEnvironmentIdKey] = JsonValue.Create(result.ProductionEnvironmentId);
        }

        var environmentIds = section.Data[EnvironmentIdsKey] as JsonObject ?? [];
        environmentIds[railwayEnvironmentName] = result.EnvironmentId;
        section.Data[EnvironmentIdsKey] = environmentIds;

        WriteScopedMap(section.Data, ServicesKey, railwayEnvironmentName, result.ServiceIds);
        WriteScopedMap(section.Data, BucketsKey, railwayEnvironmentName, result.BucketIds);
        WriteScopedMap(section.Data, CustomDomainsKey, railwayEnvironmentName, result.CustomDomainIds);
        WriteScopedMap(section.Data, VolumesKey, railwayEnvironmentName, result.VolumeIds);
        WriteScopedMap(section.Data, VolumeInstancesKey, railwayEnvironmentName, result.VolumeInstanceIds);
        WriteScopedMap(section.Data, VolumeBackupSchedulesKey, railwayEnvironmentName, result.VolumeBackupScheduleIds);
        WriteScopedMap(section.Data, CreatedServicesKey, railwayEnvironmentName, result.CreatedServiceIds);
        WriteScopedMap(section.Data, CreatedCustomDomainsKey, railwayEnvironmentName, result.CreatedCustomDomainIds);
        WriteScopedMap(section.Data, CreatedServiceDomainsKey, railwayEnvironmentName, result.CreatedServiceDomainIds);

        var existingCreatedProject = ReadBool(section.Data, CreatedProjectKey);
        section.Data[CreatedProjectKey] = JsonValue.Create(result.CreatedProject || existingCreatedProject == true);

        var createdEnvironments = section.Data[CreatedEnvironmentsKey] as JsonObject ?? [];
        var existingCreatedEnvironment = ReadScopedBool(createdEnvironments, railwayEnvironmentName);
        createdEnvironments[railwayEnvironmentName] =
            JsonValue.Create(result.CreatedEnvironment || existingCreatedEnvironment == true);
        section.Data[CreatedEnvironmentsKey] = createdEnvironments;

        var templatesRoot = section.Data[TemplatesKey] as JsonObject ?? [];
        // Persist as an object (not a JSON array). Aspire FileDeploymentStateManager
        // flattens with colon keys and unflatten does not rebuild arrays — indexed
        // keys become objects with "0", so a JsonArray cast would lose the codes.
        var templates = new JsonObject();
        foreach (var code in result.AppliedTemplateCodes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            templates[code] = code;
        }

        templatesRoot[railwayEnvironmentName] = templates;
        section.Data[TemplatesKey] = templatesRoot;

        await stateManager.SaveSectionAsync(section, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes flatten-safe ids for one Railway environment after a successful
    /// destroy. Keeps <c>ProjectId</c> so a later deploy adopts the leftover
    /// project instead of calling <c>projectCreate</c> again. v1 never calls
    /// <c>projectDelete</c>.
    /// </summary>
    public static async Task ClearDestroyedEnvironmentAsync(
        IDeploymentStateManager stateManager,
        string computeEnvironmentName,
        string railwayEnvironmentName,
        CancellationToken cancellationToken)
    {
        var section = await stateManager.AcquireSectionAsync($"Railway:{computeEnvironmentName}", cancellationToken)
            .ConfigureAwait(false);

        RemoveScoped(section.Data, ServicesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, BucketsKey, railwayEnvironmentName);
        RemoveScoped(section.Data, CustomDomainsKey, railwayEnvironmentName);
        RemoveScoped(section.Data, VolumesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, VolumeInstancesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, VolumeBackupSchedulesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, TemplatesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, CreatedServicesKey, railwayEnvironmentName);
        RemoveScoped(section.Data, CreatedCustomDomainsKey, railwayEnvironmentName);
        RemoveScoped(section.Data, CreatedServiceDomainsKey, railwayEnvironmentName);

        var destroyedEnvironmentId = ReadString(
            section.Data[EnvironmentIdsKey] as JsonObject ?? [],
            railwayEnvironmentName);

        if (section.Data[EnvironmentIdsKey] is JsonObject environmentIds)
        {
            environmentIds.Remove(railwayEnvironmentName);
            section.Data[EnvironmentIdsKey] = environmentIds;
        }

        if (section.Data[CreatedEnvironmentsKey] is JsonObject createdEnvironments)
        {
            createdEnvironments.Remove(railwayEnvironmentName);
            section.Data[CreatedEnvironmentsKey] = createdEnvironments;
        }

        var currentEnvironmentId = ReadString(section.Data, EnvironmentIdKey);
        if (!string.IsNullOrWhiteSpace(destroyedEnvironmentId) &&
            string.Equals(currentEnvironmentId, destroyedEnvironmentId, StringComparison.Ordinal))
        {
            section.Data.Remove(EnvironmentIdKey);
        }

        await stateManager.SaveSectionAsync(section, cancellationToken).ConfigureAwait(false);
    }

    private static string? ReadString(JsonObject data, string key) =>
        data[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool? ReadBool(JsonObject data, string key)
    {
        if (data[key] is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue<bool>(out var flag))
        {
            return flag;
        }

        if (value.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static bool? ReadScopedBool(JsonObject? source, string railwayEnvironmentName)
    {
        if (source is null)
        {
            return null;
        }

        return ReadBool(source, railwayEnvironmentName);
    }

    private static void CopyTemplateCodes(JsonNode? source, HashSet<string> destination)
    {
        if (source is null)
        {
            return;
        }

        switch (source)
        {
            case JsonArray array:
                foreach (var item in array)
                {
                    AddTemplateCode(item?.GetValue<string>(), destination);
                }

                return;
            case JsonObject obj:
                foreach (var pair in obj)
                {
                    var fromValue = TryGetString(pair.Value);
                    if (!string.IsNullOrWhiteSpace(fromValue) && !IsFlattenedArrayIndex(fromValue))
                    {
                        destination.Add(fromValue);
                    }
                    else if (!IsFlattenedArrayIndex(pair.Key))
                    {
                        AddTemplateCode(pair.Key, destination);
                    }
                }

                return;
            default:
                CopyTemplateCodesFromString(TryGetString(source), destination);
                return;
        }
    }

    private static void CopyTemplateCodesFromString(string? raw, HashSet<string> destination)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
        {
            try
            {
                CopyTemplateCodes(JsonNode.Parse(trimmed), destination);
                return;
            }
            catch (System.Text.Json.JsonException)
            {
                // Fall through and treat the value as a comma-separated list.
            }
        }

        foreach (var part in trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            AddTemplateCode(part.Trim('"'), destination);
        }
    }

    private static void AddTemplateCode(string? code, HashSet<string> destination)
    {
        if (!string.IsNullOrWhiteSpace(code) && !IsFlattenedArrayIndex(code))
        {
            destination.Add(code);
        }
    }

    private static bool IsFlattenedArrayIndex(string? value) =>
        !string.IsNullOrWhiteSpace(value) && int.TryParse(value, out _);

    private static string? TryGetString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static void CopyStringMap(
        JsonObject? root,
        string railwayEnvironmentName,
        Dictionary<string, string> destination) =>
        CopyStringMap(root?[railwayEnvironmentName] as JsonObject, destination);

    private static void CopyStringMap(JsonObject? source, Dictionary<string, string> destination)
    {
        if (source is null)
        {
            return;
        }

        foreach (var pair in source)
        {
            var value = pair.Value?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(value))
            {
                destination[pair.Key] = value;
            }
        }
    }

    private static void RemoveScoped(JsonObject data, string rootKey, string railwayEnvironmentName)
    {
        if (data[rootKey] is not JsonObject root)
        {
            return;
        }

        root.Remove(railwayEnvironmentName);
        data[rootKey] = root;
    }

    private static void WriteScopedMap(
        JsonObject data,
        string rootKey,
        string railwayEnvironmentName,
        IReadOnlyDictionary<string, string> values)
    {
        var root = data[rootKey] as JsonObject ?? [];
        var scoped = root[railwayEnvironmentName] as JsonObject ?? [];
        foreach (var pair in values)
        {
            scoped[pair.Key] = pair.Value;
        }

        root[railwayEnvironmentName] = scoped;
        data[rootKey] = root;
    }
}
