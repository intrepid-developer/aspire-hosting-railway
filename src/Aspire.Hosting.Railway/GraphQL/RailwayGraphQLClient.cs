using System.Net.Http.Headers;
#if NET10_0
using System.Net.Http.Json;
#endif
using System.Text.Json;

namespace Aspire.Hosting.Railway;

/// <summary>
/// Typed Railway GraphQL v2 client. Unit tests should inject a fake <see cref="HttpMessageHandler"/>.
/// </summary>
public sealed class RailwayGraphQLClient
{
    /// <summary>
    /// Named <see cref="HttpClient"/> registered by <c>AddRailwayInfrastructureCore</c>.
    /// </summary>
    public const string HttpClientName = "Railway.GraphQL";

    /// <summary>
    /// Railway GraphQL v2 endpoint.
    /// </summary>
    public const string DefaultEndpoint = RailwayConstants.GraphQLEndpoint;

    private static readonly JsonSerializerOptions s_json = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a client that posts to <see cref="DefaultEndpoint"/>.
    /// </summary>
    /// <param name="httpClient">HTTP client, typically configured with a fake handler in tests.</param>
    public RailwayGraphQLClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _httpClient.BaseAddress ??= new Uri(DefaultEndpoint);
    }

    /// <summary>
    /// Posts a GraphQL operation. The token is sent only as an Authorization header.
    /// </summary>
    /// <typeparam name="T">Response data type.</typeparam>
    /// <param name="request">The GraphQL request.</param>
    /// <param name="token">Account or workspace token. Never written to plan files.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The deserialized GraphQL response.</returns>
    public async Task<RailwayGraphQLResponse<T>> SendAsync<T>(
        RailwayGraphQLRequest request,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(DefaultEndpoint));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        message.Content = JsonContent.Create(request, options: s_json);

        using var response = await _httpClient.SendAsync(message, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = CanEchoSensitiveInput(request.OperationName) || response.Content is null
                ? null
                : await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException(
                FormatHttpFailure(response.StatusCode, errorBody),
                inner: null,
                statusCode: response.StatusCode);
        }

        var payload = await response.Content
            .ReadFromJsonAsync<RailwayGraphQLResponse<T>>(s_json, cancellationToken)
            .ConfigureAwait(false);

        return payload ?? new RailwayGraphQLResponse<T>();
    }

    /// <summary>
    /// Throws when the GraphQL envelope contains errors or has no data. Does not invent a success.
    /// </summary>
    /// <typeparam name="T">Response data type.</typeparam>
    /// <param name="response">The GraphQL response.</param>
    /// <param name="operationName">Operation name used in the exception message.</param>
    public static void ThrowIfFailed<T>(RailwayGraphQLResponse<T> response, string operationName)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);

        if (response.Errors is { Count: > 0 })
        {
            if (operationName == "serviceInstanceUpdate" && response.Errors is
                [{ Message: "Auto-instrumentation is not available in this project." }])
            {
                throw new InvalidOperationException(
                    "Railway auto-instrumentation is unavailable in this project. Omit AutoInstrumentationEnabled or enable the feature in Railway.");
            }

            if (operationName == "functionRuntime" && response.Errors is [{ Message: "Not Authorized" }])
            {
                throw new InvalidOperationException(
                    "Railway denied Function runtime discovery. Set FunctionRuntimeVersion to a published Bun version.");
            }

            if (CanEchoSensitiveInput(operationName))
            {
                throw new InvalidOperationException($"Railway GraphQL {operationName} failed. Details omitted to protect deployment data.");
            }

            var messages = string.Join("; ", response.Errors.Select(error => error.Message).Where(static message => !string.IsNullOrWhiteSpace(message)));
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(messages)
                    ? $"Railway GraphQL {operationName} failed."
                    : $"Railway GraphQL {operationName} failed: {messages}");
        }

        if (response.Data is JsonElement data)
        {
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(operationName, out var value))
            {
                throw new InvalidOperationException($"Railway GraphQL {operationName} returned no result.");
            }

            var success = operationName switch
            {
                "serviceInstanceDeployV2" or "environmentPatchCommit" or "environmentPatchCommitStaged" =>
                    value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()),
                "serviceInstanceUpdate" or "serviceInstanceLimitsUpdate" or "variableCollectionUpsert" or
                "volumeInstanceBackupScheduleUpdate" or "serviceDelete" or "environmentDelete" or
                "serviceDomainDelete" or "customDomainDelete" => value.ValueKind == JsonValueKind.True,
                _ => value.ValueKind != JsonValueKind.Null
            };
            if (!success)
            {
                throw new InvalidOperationException($"Railway GraphQL {operationName} returned no successful result.");
            }
        }

        if (response.Data is null)
        {
            throw new InvalidOperationException($"Railway GraphQL {operationName} returned no data.");
        }
    }

    // Validation failures can include the entire input, including Function
    // source, registry credentials, template parameters and variable values.
    private static bool CanEchoSensitiveInput(string? operationName) => operationName is
        null or "variableCollectionUpsert" or "environmentStageChanges" or "environmentPatchCommit" or
        "templateDeployV2" or "workflowStatus" or "bucketS3Credentials" or "serviceInstanceUpdate";

    /// <summary>
    /// Builds an HTTP failure message that includes Railway's GraphQL error text when present.
    /// </summary>
    internal static string FormatHttpFailure(System.Net.HttpStatusCode statusCode, string? body)
    {
        var railwayError = TryReadGraphQLErrorText(body);
        return string.IsNullOrWhiteSpace(railwayError)
            ? $"Railway GraphQL returned HTTP {(int)statusCode} ({statusCode})."
            : $"Railway GraphQL returned HTTP {(int)statusCode}: {railwayError}";
    }

    private static string? TryReadGraphQLErrorText(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array)
            {
                var messages = errors.EnumerateArray()
                    .Select(error => error.TryGetProperty("message", out var message) ? message.GetString() : null)
                    .Where(static message => !string.IsNullOrWhiteSpace(message))
                    .ToArray();
                if (messages.Length > 0)
                {
                    return string.Join("; ", messages);
                }
            }
        }
        catch (JsonException)
        {
            // Never forward a raw proxy or server response to deployment logs.
        }

        return null;
    }

    /// <summary>Returns whether <paramref name="serializedConfig"/> is a fetched, non-empty template document.</summary>
    public static bool HasSerializedConfig(JsonElement serializedConfig) =>
        serializedConfig.ValueKind switch
        {
            JsonValueKind.Object => serializedConfig.EnumerateObject().Any(),
            JsonValueKind.Array => serializedConfig.GetArrayLength() > 0,
            JsonValueKind.String => !string.IsNullOrWhiteSpace(serializedConfig.GetString()),
            _ => false
        };

    /// <summary>Sends the documented <c>project(id)</c> query (services, environments, and buckets).</summary>
    public async Task<RailwayGraphQLResponse<ProjectData>> ProjectAsync(
        string id,
        string token,
        CancellationToken cancellationToken = default)
    {
        // Each connection advances independently. Do not re-fetch completed
        // connections or let a partial inventory drive adoption or destroy.
        var services = new InventoryPages();
        var environments = new InventoryPages();
        var buckets = new InventoryPages();
        RailwayGraphQLResponse<ProjectData>? first = null;
        do
        {
            var page = await SendAsync<ProjectData>(
                new RailwayGraphQLRequest
                {
                    Query = RailwayGraphQLOperations.Project,
                    OperationName = "project",
                    Variables = new
                    {
                        id,
                        services = services.Pending,
                        environments = environments.Pending,
                        buckets = buckets.Pending,
                        servicesAfter = services.Cursor,
                        environmentsAfter = environments.Cursor,
                        bucketsAfter = buckets.Cursor
                    }
                }, token, cancellationToken).ConfigureAwait(false);
            if (page.Errors is { Count: > 0 })
            {
                return page;
            }

            var project = page.Data?.Project ?? throw new InvalidOperationException("project(id) returned no project.");
            first ??= page;
            services.Append(project.Services);
            environments.Append(project.Environments);
            buckets.Append(project.Buckets);
        }
        while (services.Pending || environments.Pending || buckets.Pending);

        return first;
    }

    private sealed class InventoryPages
    {
        private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        private RailwayNamedResourceConnection? _all;
        public bool Pending { get; private set; } = true;
        public string? Cursor { get; private set; }

        public void Append(RailwayNamedResourceConnection? page)
        {
            if (!Pending)
            {
                return;
            }

            if (page?.Edges is null || page.PageInfo is null ||
                page.Edges.Any(edge => string.IsNullOrWhiteSpace(edge?.Node?.Id) || string.IsNullOrWhiteSpace(edge.Node.Name)))
            {
                throw new InvalidOperationException("Railway returned an incomplete project inventory.");
            }

            if (_all is null)
            {
                _all = page;
            }
            else
            {
                _all.Edges!.AddRange(page.Edges);
                _all.PageInfo = page.PageInfo;
            }

            Pending = page.PageInfo.HasNextPage;
            Cursor = Pending ? page.PageInfo.EndCursor : null;
            if (Pending && (string.IsNullOrWhiteSpace(Cursor) || !_seen.Add(Cursor)))
            {
                throw new InvalidOperationException("Railway returned a missing or repeated project cursor.");
            }
        }
    }

    internal async Task<T> ExecuteAsync<T>(
        string operation, string document, object variables, string token, CancellationToken cancellationToken)
        where T : class
    {
        var response = await SendAsync<T>(new RailwayGraphQLRequest
        {
            Query = document,
            OperationName = operation,
            Variables = variables
        }, token, cancellationToken).ConfigureAwait(false);
        ThrowIfFailed(response, operation);
        return response.Data!;
    }

    internal Task<RailwayGraphQLResponse<DeploymentData>> DeploymentAsync(
        string id, string token, CancellationToken cancellationToken) =>
        SendAsync<DeploymentData>(new RailwayGraphQLRequest
        {
            Query = RailwayGraphQLOperations.Deployment,
            OperationName = "deployment",
            Variables = new { id }
        }, token, cancellationToken);

    /// <summary>Sends <c>projectCreate</c>.</summary>
    public Task<RailwayGraphQLResponse<ProjectCreateData>> ProjectCreateAsync(
        ProjectCreateInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<ProjectCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ProjectCreate,
                OperationName = "projectCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>environmentCreate</c>.</summary>
    public Task<RailwayGraphQLResponse<EnvironmentCreateData>> EnvironmentCreateAsync(
        EnvironmentCreateInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<EnvironmentCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.EnvironmentCreate,
                OperationName = "environmentCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>serviceCreate</c>. <see cref="ServiceCreateInput.EnvironmentId"/> is required.</summary>
    public Task<RailwayGraphQLResponse<ServiceCreateData>> ServiceCreateAsync(
        ServiceCreateInput input,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input.EnvironmentId);
        return SendAsync<ServiceCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceCreate,
                OperationName = "serviceCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>serviceInstanceUpdate</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> ServiceInstanceUpdateAsync(
        string serviceId,
        string environmentId,
        ServiceInstanceUpdateInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceInstanceUpdate,
                OperationName = "serviceInstanceUpdate",
                Variables = new { serviceId, environmentId, input }
            },
            token,
            cancellationToken);

    /// <summary>
    /// Sends <c>serviceInstanceLimitsUpdate</c>.
    /// <see cref="ServiceInstanceLimitsUpdateInput.ServiceId"/> and
    /// <see cref="ServiceInstanceLimitsUpdateInput.EnvironmentId"/> are required.
    /// </summary>
    public Task<RailwayGraphQLResponse<JsonElement>> ServiceInstanceLimitsUpdateAsync(
        ServiceInstanceLimitsUpdateInput input,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ServiceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.EnvironmentId);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceInstanceLimitsUpdate,
                OperationName = "serviceInstanceLimitsUpdate",
                Variables = new { input }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>serviceInstanceDeployV2</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> ServiceInstanceDeployV2Async(
        string serviceId,
        string environmentId,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceInstanceDeployV2,
                OperationName = "serviceInstanceDeployV2",
                Variables = new { serviceId, environmentId }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>variableCollectionUpsert</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> VariableCollectionUpsertAsync(
        VariableCollectionUpsertInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.VariableCollectionUpsert,
                OperationName = "variableCollectionUpsert",
                Variables = new { input }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>serviceDomainCreate</c>.</summary>
    public Task<RailwayGraphQLResponse<ServiceDomainCreateData>> ServiceDomainCreateAsync(
        ServiceDomainCreateInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<ServiceDomainCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceDomainCreate,
                OperationName = "serviceDomainCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);

    /// <summary>
    /// Sends <c>domains</c>. <paramref name="environmentId"/>,
    /// <paramref name="projectId"/>, and <paramref name="serviceId"/> are
    /// required.
    /// </summary>
    public Task<RailwayGraphQLResponse<DomainsData>> DomainsAsync(
        string environmentId,
        string projectId,
        string serviceId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceId);
        return SendAsync<DomainsData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.Domains,
                OperationName = "domains",
                Variables = new { environmentId, projectId, serviceId }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>customDomain</c>.</summary>
    public Task<RailwayGraphQLResponse<CustomDomainData>> CustomDomainAsync(
        string id,
        string projectId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        return SendAsync<CustomDomainData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.CustomDomain,
                OperationName = "customDomain",
                Variables = new { id, projectId }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>customDomainAvailable</c>.</summary>
    public Task<RailwayGraphQLResponse<CustomDomainAvailableData>> CustomDomainAvailableAsync(
        string domain,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        return SendAsync<CustomDomainAvailableData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.CustomDomainAvailable,
                OperationName = "customDomainAvailable",
                Variables = new { domain }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Sends <c>customDomainCreate</c>.
    /// <see cref="CustomDomainCreateInput.EnvironmentId"/>,
    /// <see cref="CustomDomainCreateInput.ProjectId"/>, and
    /// <see cref="CustomDomainCreateInput.ServiceId"/> are required.
    /// </summary>
    public Task<RailwayGraphQLResponse<CustomDomainCreateData>> CustomDomainCreateAsync(
        CustomDomainCreateInput input,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.EnvironmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ProjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ServiceId);
        return SendAsync<CustomDomainCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.CustomDomainCreate,
                OperationName = "customDomainCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Sends <c>customDomainUpdate</c>. Always pass
    /// <paramref name="environmentId"/>. Call only when an adopted domain's
    /// target port must change.
    /// </summary>
    public Task<RailwayGraphQLResponse<CustomDomainUpdateData>> CustomDomainUpdateAsync(
        string environmentId,
        string id,
        int targetPort,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<CustomDomainUpdateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.CustomDomainUpdate,
                OperationName = "customDomainUpdate",
                Variables = new { environmentId, id, targetPort }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends the <c>template</c> query.</summary>
    public Task<RailwayGraphQLResponse<TemplateData>> TemplateAsync(
        string code,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<TemplateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.Template,
                OperationName = "template",
                Variables = new { code }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>templateDeployV2</c>.</summary>
    public Task<RailwayGraphQLResponse<TemplateDeployV2Data>> TemplateDeployV2Async(
        TemplateDeployV2Input input,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.TemplateId))
        {
            throw new ArgumentException(
                "templateId must be the id returned by template(code). Never invent template UUIDs.",
                nameof(input));
        }

        if (!HasSerializedConfig(input.SerializedConfig))
        {
            throw new ArgumentException(
                "serializedConfig must be the document returned by template(code). Never invent template UUIDs or send an empty config.",
                nameof(input));
        }

        return SendAsync<TemplateDeployV2Data>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.TemplateDeployV2,
                OperationName = "templateDeployV2",
                Variables = new { input }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>workflowStatus</c>.</summary>
    public Task<RailwayGraphQLResponse<WorkflowStatusData>> WorkflowStatusAsync(
        string workflowId,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<WorkflowStatusData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.WorkflowStatus,
                OperationName = "workflowStatus",
                Variables = new { workflowId }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>bucketCreate</c>.</summary>
    public Task<RailwayGraphQLResponse<BucketCreateData>> BucketCreateAsync(
        BucketCreateInput input,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<BucketCreateData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.BucketCreate,
                OperationName = "bucketCreate",
                Variables = new { input }
            },
            token,
            cancellationToken);

    /// <summary>Sends <c>bucketS3Credentials</c>. The secret is in the response; callers must not persist it to plan files.</summary>
    public Task<RailwayGraphQLResponse<BucketS3CredentialsData>> BucketS3CredentialsAsync(
        string bucketId,
        string environmentId,
        string projectId,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<BucketS3CredentialsData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.BucketS3Credentials,
                OperationName = "bucketS3Credentials",
                Variables = new { bucketId, environmentId, projectId }
            },
            token,
            cancellationToken);

    /// <summary>
    /// Sends <c>environmentStageChanges</c>. <paramref name="environmentId"/>
    /// and <paramref name="input"/> are required. <paramref name="merge"/>
    /// is optional on the live schema; this integration always passes it.
    /// </summary>
    public Task<RailwayGraphQLResponse<EnvironmentStageChangesData>> EnvironmentStageChangesAsync(
        string environmentId,
        EnvironmentConfigInput input,
        bool merge,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        ArgumentNullException.ThrowIfNull(input);
        return SendAsync<EnvironmentStageChangesData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.EnvironmentStageChanges,
                OperationName = "environmentStageChanges",
                Variables = new { environmentId, input, merge }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Sends <c>environmentPatchCommit</c>. Always pass
    /// <paramref name="environmentId"/> and <paramref name="patch"/>.
    /// <paramref name="commitMessage"/> is optional.
    /// </summary>
    public Task<RailwayGraphQLResponse<JsonElement>> EnvironmentPatchCommitAsync(
        string environmentId,
        EnvironmentConfigInput patch,
        string? commitMessage,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        ArgumentNullException.ThrowIfNull(patch);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.EnvironmentPatchCommit,
                OperationName = "environmentPatchCommit",
                Variables = string.IsNullOrWhiteSpace(commitMessage)
                    ? new { environmentId, patch }
                    : new { environmentId, patch, commitMessage }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>environmentPatchCommitStaged</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> EnvironmentPatchCommitStagedAsync(
        string environmentId,
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.EnvironmentPatchCommitStaged,
                OperationName = "environmentPatchCommitStaged",
                Variables = new { environmentId }
            },
            token,
            cancellationToken);

    /// <summary>
    /// Sends <c>environment</c> and selects <c>volumeInstances</c>.
    /// <paramref name="id"/> is required. <paramref name="projectId"/>,
    /// <paramref name="after"/>, and <paramref name="first"/> are
    /// omitted when unset.
    /// </summary>
    public Task<RailwayGraphQLResponse<EnvironmentData>> EnvironmentAsync(
        string id,
        string? projectId,
        string token,
        string? after = null,
        int? first = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<EnvironmentData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.Environment,
                OperationName = "environment",
                Variables = new { id, projectId, after, first }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>volumeInstanceBackupScheduleList</c>.</summary>
    public Task<RailwayGraphQLResponse<VolumeInstanceBackupScheduleListData>> VolumeInstanceBackupScheduleListAsync(
        string volumeInstanceId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(volumeInstanceId);
        return SendAsync<VolumeInstanceBackupScheduleListData>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.VolumeInstanceBackupScheduleList,
                OperationName = "volumeInstanceBackupScheduleList",
                Variables = new { volumeInstanceId }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Sends <c>volumeInstanceBackupScheduleUpdate</c>.
    /// <paramref name="kinds"/> is <c>[VolumeInstanceBackupScheduleKind!]!</c>
    /// (<c>DAILY</c> / <c>WEEKLY</c> / <c>MONTHLY</c>). Return is
    /// <c>Boolean!</c>. Do not send <c>null</c>.
    /// </summary>
    public Task<RailwayGraphQLResponse<JsonElement>> VolumeInstanceBackupScheduleUpdateAsync(
        IReadOnlyList<string> kinds,
        string volumeInstanceId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentException.ThrowIfNullOrWhiteSpace(volumeInstanceId);
        if (kinds.Count == 0)
        {
            throw new ArgumentException(
                "volumeInstanceBackupScheduleUpdate requires at least one VolumeInstanceBackupScheduleKind.",
                nameof(kinds));
        }

        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.VolumeInstanceBackupScheduleUpdate,
                OperationName = "volumeInstanceBackupScheduleUpdate",
                Variables = new { kinds, volumeInstanceId }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>regions</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> RegionsAsync(
        string token,
        CancellationToken cancellationToken = default) =>
        SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.Regions,
                OperationName = "regions"
            },
            token,
            cancellationToken);

    /// <summary>
    /// Sends <c>serviceDelete</c>. <paramref name="id"/> is required.
    /// Always pass <paramref name="environmentId"/> when known (same habit
    /// as <c>serviceInstanceUpdate</c>). The live schema marks it optional;
    /// for non-fork environments Railway deletes the service in every
    /// non-fork environment.
    /// </summary>
    public Task<RailwayGraphQLResponse<JsonElement>> ServiceDeleteAsync(
        string id,
        string? environmentId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceDelete,
                OperationName = "serviceDelete",
                Variables = string.IsNullOrWhiteSpace(environmentId)
                    ? new { id }
                    : new { id, environmentId }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>serviceDomainDelete</c>.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> ServiceDomainDeleteAsync(
        string id,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.ServiceDomainDelete,
                OperationName = "serviceDomainDelete",
                Variables = new { id }
            },
            token,
            cancellationToken);
    }

    /// <summary>Sends <c>customDomainDelete</c>. Destroy only.</summary>
    public Task<RailwayGraphQLResponse<JsonElement>> CustomDomainDeleteAsync(
        string id,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.CustomDomainDelete,
                OperationName = "customDomainDelete",
                Variables = new { id }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Sends <c>environmentDelete</c>. Destroy only, and only when this
    /// integration created the environment.
    /// </summary>
    public Task<RailwayGraphQLResponse<JsonElement>> EnvironmentDeleteAsync(
        string id,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SendAsync<JsonElement>(
            new RailwayGraphQLRequest
            {
                Query = RailwayGraphQLOperations.EnvironmentDelete,
                OperationName = "environmentDelete",
                Variables = new { id }
            },
            token,
            cancellationToken);
    }

    /// <summary>
    /// Fetches <c>template(code)</c> and deploys it with <c>templateDeployV2</c> using the returned
    /// <c>id</c> (as <c>templateId</c>) and <c>serializedConfig</c>. Does not invent template UUIDs
    /// or send an empty config.
    /// </summary>
    /// <param name="templateCode">Railway template code such as <c>postgres</c> or <c>redis</c>.</param>
    /// <param name="projectId">Railway project id.</param>
    /// <param name="environmentId">Railway environment id.</param>
    /// <param name="token">Account or workspace token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The <c>templateDeployV2</c> response.</returns>
    public async Task<RailwayGraphQLResponse<TemplateDeployV2Data>> ApplyTemplateAsync(
        string templateCode,
        string projectId,
        string environmentId,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var templateResponse = await TemplateAsync(templateCode, token, cancellationToken).ConfigureAwait(false);
        ThrowIfFailed(templateResponse, "template");

        var template = templateResponse.Data?.Template;
        if (template is null || !HasSerializedConfig(template.SerializedConfig))
        {
            throw new InvalidOperationException(
                $"template(code: \"{templateCode}\") did not return serializedConfig. Cannot call templateDeployV2 with an empty or invented config.");
        }

        if (string.IsNullOrWhiteSpace(template.Id))
        {
            throw new InvalidOperationException(
                $"template(code: \"{templateCode}\") did not return id. Cannot call templateDeployV2 without templateId.");
        }

        var deployResponse = await TemplateDeployV2Async(
            new TemplateDeployV2Input
            {
                ProjectId = projectId,
                EnvironmentId = environmentId,
                TemplateId = template.Id,
                SerializedConfig = template.SerializedConfig
            },
            token,
            cancellationToken).ConfigureAwait(false);

        ThrowIfFailed(deployResponse, "templateDeployV2");
        return deployResponse;
    }
}
