#pragma warning disable ASPIREPIPELINES001
#pragma warning disable ASPIREPIPELINES002

using Aspire.Hosting.Pipelines;

namespace Aspire.Hosting.Railway;

/// <summary>
/// Applies a secret-safe <see cref="RailwayPlan"/> to Railway using confirmed GraphQL v2 operations.
/// The pipeline calls this from <c>deploy-{name}</c>; unit tests inject a fake <see cref="HttpMessageHandler"/>.
/// </summary>
public sealed partial class RailwayGraphQLApplyService
{
    private readonly RailwayGraphQLClient _client;
    private readonly RailwayApplyOptions _options;

    /// <summary>
    /// Initializes the apply service.
    /// </summary>
    /// <param name="client">Typed GraphQL client. Tests pass a client backed by a fake handler.</param>
    /// <param name="options">Optional poll timeouts. Tests should use a zero poll interval.</param>
    public RailwayGraphQLApplyService(RailwayGraphQLClient client, RailwayApplyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _options = options ?? new RailwayApplyOptions();
    }

    /// <summary>
    /// Provisions or adopts a Railway project and environment, then applies services, official
    /// templates, and buckets. Persists ids so a second deploy does not create a second project.
    /// </summary>
    /// <param name="plan">Publish-time plan (expressions and parameter names only).</param>
    /// <param name="request">Resolved token, adopt ids, and images. Never written to the plan file.</param>
    /// <param name="reportingStep">Pipeline reporter used for progress and honest failures.</param>
    /// <param name="stateManager">Optional deployment state used to adopt previous ids.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Created or adopted Railway ids. Never includes tokens or bucket secrets.</returns>
    public async Task<RailwayApplyResult> ApplyAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        IReportingStep reportingStep,
        IDeploymentStateManager? stateManager,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(reportingStep);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Token);

        RailwayServiceComputeSettings.ValidatePlanServices(plan);
        RailwayVolumeBackupSchedule.ValidatePlan(plan);
        RailwayManagedRegion.ValidatePlan(plan);

        foreach (var service in plan.Services.Where(s => s.FunctionSourcePath is not null))
        {
            if (!request.FunctionCommands.ContainsKey(service.Name))
            {
                throw new InvalidOperationException($"Deploy Function '{service.Name}' through its AppHost to resolve the local source file.");
            }
        }

        var snapshot = stateManager is not null
            ? await RailwayDeploymentStateStore.LoadAsync(
                stateManager,
                plan.ComputeEnvironment,
                plan.RailwayEnvironmentName,
                cancellationToken).ConfigureAwait(false)
            : new RailwayDeploymentSnapshot();

        var (projectId, createdProject, productionFromCreate) = await EnsureProjectAsync(
            plan,
            request,
            snapshot,
            reportingStep,
            cancellationToken).ConfigureAwait(false);

        var productionEnvironmentId = FirstNonEmpty(
            snapshot.ProductionEnvironmentId,
            productionFromCreate,
            string.Equals(plan.RailwayEnvironmentName, "production", StringComparison.OrdinalIgnoreCase)
                ? FirstNonEmpty(request.AdoptedEnvironmentId, snapshot.EnvironmentId)
                : null);

        var (environmentId, createdEnvironment, duplicatedProduction) = await EnsureEnvironmentAsync(
            plan,
            request,
            snapshot,
            projectId,
            productionEnvironmentId,
            reportingStep,
            cancellationToken).ConfigureAwait(false);

        if (string.Equals(plan.RailwayEnvironmentName, "production", StringComparison.OrdinalIgnoreCase))
        {
            productionEnvironmentId = environmentId;
        }

        var result = new RailwayApplyResult
        {
            ProjectId = projectId,
            EnvironmentId = environmentId,
            ProductionEnvironmentId = productionEnvironmentId,
            CreatedProject = createdProject,
            CreatedEnvironment = createdEnvironment
        };

        foreach (var pair in snapshot.ServiceIds)
        {
            result.ServiceIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.BucketIds)
        {
            result.BucketIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.CustomDomainIds)
        {
            result.CustomDomainIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.VolumeIds)
        {
            result.VolumeIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.VolumeInstanceIds)
        {
            result.VolumeInstanceIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.VolumeBackupScheduleIds)
        {
            result.VolumeBackupScheduleIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.CreatedServiceIds)
        {
            result.CreatedServiceIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.CreatedCustomDomainIds)
        {
            result.CreatedCustomDomainIds[pair.Key] = pair.Value;
        }

        foreach (var pair in snapshot.CreatedServiceDomainIds)
        {
            result.CreatedServiceDomainIds[pair.Key] = pair.Value;
        }

        result.AppliedTemplateCodes.AddRange(snapshot.TemplateCodes);

        if (duplicatedProduction)
        {
            SeedFromProduction(snapshot, result);
        }

        if (!createdProject)
        {
            await AdoptExistingProjectResourcesAsync(
                plan,
                request,
                result,
                reportingStep,
                cancellationToken).ConfigureAwait(false);
        }

        ForgetBucketOnlyServiceIds(plan, result);

        async Task PersistAsync()
        {
            if (stateManager is null)
            {
                return;
            }

            await RailwayDeploymentStateStore.SaveAsync(
                stateManager,
                plan.ComputeEnvironment,
                plan.RailwayEnvironmentName,
                result,
                cancellationToken).ConfigureAwait(false);
        }

        await PersistAsync().ConfigureAwait(false);

        var knownManagedServiceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var managed in plan.ManagedServices)
        {
            if (WasManagedServicePresent(snapshot, managed) || result.TemplateServiceNames.ContainsKey(managed.Name))
            {
                knownManagedServiceNames.Add(managed.Name);
            }
        }

        var regionUpdatedThisApply = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await ApplyManagedTemplatesAsync(plan, request, result, reportingStep, PersistAsync, cancellationToken)
            .ConfigureAwait(false);
        await ApplyManagedTemplateRegionsAsync(
            plan,
            request,
            result,
            reportingStep,
            persistAsync: PersistAsync,
            knownManagedServiceNames,
            regionUpdatedThisApply,
            cancellationToken)
            .ConfigureAwait(false);
        await ApplyVolumeBackupSchedulesAsync(plan, request, result, reportingStep, PersistAsync, cancellationToken)
            .ConfigureAwait(false);
        await ApplyBucketsAsync(plan, request, result, reportingStep, PersistAsync, cancellationToken)
            .ConfigureAwait(false);
        await ApplyComputeServicesAsync(plan, request, result, reportingStep, PersistAsync, cancellationToken)
            .ConfigureAwait(false);
        // Bucket and registry changes commit their own explicit patches. A
        // catch-all staged commit would also deploy unrelated dashboard edits.
        await PersistAsync().ConfigureAwait(false);

        return result;
    }

    private async Task<(string ProjectId, bool Created, string? ProductionEnvironmentId)> EnsureProjectAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayDeploymentSnapshot snapshot,
        IReportingStep reportingStep,
        CancellationToken cancellationToken)
    {
        var existing = FirstNonEmpty(request.AdoptedProjectId, snapshot.ProjectId);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            var adoptTask = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Adopt Railway project `{existing}`"),
                cancellationToken).ConfigureAwait(false);
            await using (adoptTask.ConfigureAwait(false))
            {
                await adoptTask.CompleteAsync(
                    "Using an existing Railway project id (adopt parameter or persisted deployment state).",
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }

            return (existing, false, null);
        }

        var createTask = await reportingStep.CreateTaskAsync(
            new MarkdownString($"Create Railway project **{plan.ComputeEnvironment}**"),
            cancellationToken).ConfigureAwait(false);
        await using (createTask.ConfigureAwait(false))
        {
            var response = await _client.ProjectCreateAsync(
                new ProjectCreateInput { Name = plan.ComputeEnvironment },
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(response, "projectCreate");

            var project = response.Data?.ProjectCreate;
            if (string.IsNullOrWhiteSpace(project?.Id))
            {
                throw new InvalidOperationException("projectCreate returned no project id.");
            }

            var productionId = FindEnvironmentId(project.Environments, "production");
            await createTask.CompleteAsync(
                new MarkdownString($"Created project `{project.Id}`."),
                CompletionState.Completed,
                cancellationToken).ConfigureAwait(false);
            return (project.Id, true, productionId);
        }
    }

    private async Task<(string EnvironmentId, bool Created, bool DuplicatedProduction)> EnsureEnvironmentAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayDeploymentSnapshot snapshot,
        string projectId,
        string? productionEnvironmentId,
        IReportingStep reportingStep,
        CancellationToken cancellationToken)
    {
        var existing = FirstNonEmpty(request.AdoptedEnvironmentId, snapshot.EnvironmentId);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            var adoptTask = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Adopt Railway environment `{existing}`"),
                cancellationToken).ConfigureAwait(false);
            await using (adoptTask.ConfigureAwait(false))
            {
                await adoptTask.CompleteAsync(
                    "Using an existing Railway environment id (adopt parameter or persisted deployment state).",
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }

            return (existing, false, false);
        }

        if (string.Equals(plan.RailwayEnvironmentName, "production", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(productionEnvironmentId))
        {
            var reuseTask = await reportingStep.CreateTaskAsync(
                new MarkdownString("Use production environment created with the project"),
                cancellationToken).ConfigureAwait(false);
            await using (reuseTask.ConfigureAwait(false))
            {
                await reuseTask.CompleteAsync(
                    new MarkdownString($"Using production environment `{productionEnvironmentId}`."),
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }

            return (productionEnvironmentId, false, false);
        }

        var shouldDuplicateStaging =
            string.Equals(plan.RailwayEnvironmentName, "staging", StringComparison.OrdinalIgnoreCase) &&
            plan.DuplicateProductionWhenCreatingStaging &&
            request.DuplicateProductionWhenCreatingStaging &&
            !plan.CreateEmptyEnvironment &&
            !request.CreateEmptyEnvironment;

        string? sourceEnvironmentId = null;
        if (shouldDuplicateStaging)
        {
            sourceEnvironmentId = productionEnvironmentId;
            if (string.IsNullOrWhiteSpace(sourceEnvironmentId))
            {
                throw new InvalidOperationException(
                    "Cannot create staging by duplicating production: the production environment id is unknown. " +
                    "Deploy production first, adopt with railway-environment-id, or opt into CreateEmptyEnvironment.");
            }
        }

        var createTask = await reportingStep.CreateTaskAsync(
            new MarkdownString($"Create Railway environment **{plan.RailwayEnvironmentName}**"),
            cancellationToken).ConfigureAwait(false);
        await using (createTask.ConfigureAwait(false))
        {
            var response = await _client.EnvironmentCreateAsync(
                new EnvironmentCreateInput
                {
                    ProjectId = projectId,
                    Name = plan.RailwayEnvironmentName,
                    SourceEnvironmentId = sourceEnvironmentId
                },
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(response, "environmentCreate");

            var environment = response.Data?.EnvironmentCreate;
            if (string.IsNullOrWhiteSpace(environment?.Id))
            {
                throw new InvalidOperationException("environmentCreate returned no environment id.");
            }

            var detail = sourceEnvironmentId is null
                ? "Created an empty environment."
                : $"Duplicated production `{sourceEnvironmentId}`.";
            await createTask.CompleteAsync(
                new MarkdownString($"{detail} Environment `{environment.Id}`."),
                CompletionState.Completed,
                cancellationToken).ConfigureAwait(false);
            return (environment.Id, true, sourceEnvironmentId is not null);
        }
    }

    private async Task ApplyManagedTemplatesAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        CancellationToken cancellationToken)
    {
        foreach (var managed in plan.ManagedServices)
        {
            if (string.IsNullOrWhiteSpace(managed.TemplateCode))
            {
                continue;
            }

            if (ShouldSkipTemplateDeploy(managed, result))
            {
                if (managed.RequiresTemplateNameLookup && !result.TemplateServiceNames.ContainsKey(managed.Name))
                {
                    throw new InvalidOperationException(
                        $"No matching Railway service for recorded template '{managed.TemplateCode}'. Check the service name before deploying.");
                }

                RecordAppliedTemplate(managed, result);
                var skipTask = await reportingStep.CreateTaskAsync(
                    new MarkdownString($"Template `{managed.TemplateCode}` already applied"),
                    cancellationToken).ConfigureAwait(false);
                await using (skipTask.ConfigureAwait(false))
                {
                    await skipTask.CompleteAsync(
                        "Skipping templateDeployV2 because a matching service already exists on the project or this template code is already in deployment state.",
                        CompletionState.Completed,
                        cancellationToken).ConfigureAwait(false);
                }

                continue;
            }

            var task = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Apply Railway template `{managed.TemplateCode}` for **{managed.Name}**"),
                cancellationToken).ConfigureAwait(false);
            await using (task.ConfigureAwait(false))
            {
                var deploy = await _client.ApplyTemplateAsync(
                    managed.TemplateCode,
                    result.ProjectId,
                    result.EnvironmentId,
                    request.Token,
                    cancellationToken).ConfigureAwait(false);

                var workflowId = deploy.Data?.TemplateDeployV2?.WorkflowId;
                if (string.IsNullOrWhiteSpace(workflowId))
                {
                    throw new InvalidOperationException(
                        $"templateDeployV2 for '{managed.TemplateCode}' returned no workflowId. " +
                        "The template is not recorded as applied.");
                }

                await WaitForWorkflowAsync(workflowId, request.Token, cancellationToken).ConfigureAwait(false);

                result.AppliedTemplateCodes.Add(managed.TemplateCode);
                if (managed.RequiresTemplateNameLookup)
                {
                    await EnsureManagedServiceIdAsync(plan, request, result, managed, cancellationToken)
                        .ConfigureAwait(false);
                    if (!result.TemplateServiceNames.ContainsKey(managed.Name) ||
                        !result.ServiceIds.TryGetValue(managed.Name, out var id))
                    {
                        throw new InvalidOperationException(
                            $"Railway completed template '{managed.TemplateCode}' but project did not list a matching service for '{managed.Name}'.");
                    }

                    result.CreatedServiceIds[managed.Name] = id;
                }
                else
                {
                    result.CreatedServiceIds.TryAdd(managed.Name, managed.Name);
                }

                await persistAsync().ConfigureAwait(false);
                await task.CompleteAsync(
                    new MarkdownString($"Deployed template `{managed.TemplateCode}` via templateDeployV2."),
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task WaitForWorkflowAsync(string workflowId, string token, CancellationToken cancellationToken)
    {
        var deadline = _options.TimeProvider.GetUtcNow() + _options.WorkflowTimeout;
        while (true)
        {
            var statusResponse = await _client.WorkflowStatusAsync(workflowId, token, cancellationToken)
                .ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(statusResponse, "workflowStatus");

            var status = statusResponse.Data?.WorkflowStatus?.Status;
            if (IsWorkflowSuccess(status))
            {
                return;
            }

            if (IsWorkflowFailure(status))
            {
                throw new InvalidOperationException(
                    $"templateDeployV2 template workflow failed with status '{status}'. Review workflow '{workflowId}' in Railway.");
            }

            if (_options.TimeProvider.GetUtcNow() >= deadline)
            {
                throw new TimeoutException(
                    $"Timed out waiting for templateDeployV2 workflow '{workflowId}' (last status: '{status}').");
            }

            await Task.Delay(_options.WorkflowPollInterval, _options.TimeProvider, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task ApplyManagedTemplateRegionsAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        IReadOnlySet<string> knownManagedServiceNames,
        HashSet<string> regionUpdatedThisApply,
        CancellationToken cancellationToken)
    {
        foreach (var managed in plan.ManagedServices)
        {
            await ApplyManagedTemplateRegionAsync(
                plan,
                request,
                result,
                reportingStep,
                persistAsync,
                managed,
                knownManagedServiceNames,
                regionUpdatedThisApply,
                cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ApplyManagedTemplateRegionAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        RailwayPlanManagedService managed,
        IReadOnlySet<string> knownManagedServiceNames,
        HashSet<string> regionUpdatedThisApply,
        CancellationToken cancellationToken)
    {
        var input = RailwayManagedRegion.CreateTemplateRegionUpdate(managed);
        if (input is null)
        {
            return;
        }

        // At most one standalone region serviceInstanceUpdate per managed
        // service per ApplyAsync. templateDeployV2 has no region field, so
        // first-time template create sends this once. Subsequent applies do
        // not re-send region as its own update just to be safe. Re-include
        // region only when already sending a serviceInstanceUpdate (omitting
        // it can reset the template to US West). Volume backups use
        // volumeInstanceBackupScheduleUpdate, not serviceInstanceUpdate.
        if (regionUpdatedThisApply.Contains(managed.Name) ||
            knownManagedServiceNames.Contains(managed.Name))
        {
            return;
        }

        var task = await reportingStep.CreateTaskAsync(
            new MarkdownString($"Set Railway region `{managed.Region}` for **{managed.Name}**"),
            cancellationToken).ConfigureAwait(false);
        await using (task.ConfigureAwait(false))
        {
            await EnsureManagedServiceIdAsync(plan, request, result, managed, cancellationToken)
                .ConfigureAwait(false);
            if (!TryGetManagedServiceId(result, managed, out var serviceId))
            {
                throw new InvalidOperationException(
                    $"Cannot set region '{managed.Region}' for '{managed.Name}': " +
                    "the official template service id is unknown after template deploy. " +
                    "project(id) did not list a matching service.");
            }

            var update = await _client.ServiceInstanceUpdateAsync(
                serviceId,
                result.EnvironmentId,
                input,
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(update, "serviceInstanceUpdate");
            regionUpdatedThisApply.Add(managed.Name);
            await persistAsync().ConfigureAwait(false);
            await task.CompleteAsync(
                new MarkdownString(
                    $"Applied `serviceInstanceUpdate.region` `{managed.Region}` for `{managed.Name}` " +
                    $"(numReplicas 1). Volume-backed templates do not send multiRegionConfig."),
                CompletionState.Completed,
                cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ProvisionBucketInstanceAsync(
        string bucketId,
        string bucketName,
        string? region,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        CancellationToken cancellationToken)
    {
        var patch = RailwayBucketRegionMapper.CreateInstancePatch(bucketId, region);
        var stage = await _client.EnvironmentStageChangesAsync(
            result.EnvironmentId,
            patch,
            merge: true,
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(stage, "environmentStageChanges");

        var commit = await _client.EnvironmentPatchCommitAsync(
            result.EnvironmentId,
            patch,
            commitMessage: $"Provision Railway bucket instance for {bucketName}",
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(commit, "environmentPatchCommit");
    }

    private async Task ApplyRegistryCredentialsAsync(
        string serviceId,
        string serviceName,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request.RegistryCredentials);

        var patch = RailwayImageRegistry.CreateCredentialsPatch(serviceId, request.RegistryCredentials);
        var stage = await _client.EnvironmentStageChangesAsync(
            result.EnvironmentId,
            patch,
            merge: true,
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(stage, "environmentStageChanges");

        var commit = await _client.EnvironmentPatchCommitAsync(
            result.EnvironmentId,
            patch,
            commitMessage: $"Set private registry credentials for {serviceName}",
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(commit, "environmentPatchCommit");
    }

    private async Task<BucketS3Credentials> WaitForBucketS3CredentialsAsync(
        string bucketId,
        string bucketName,
        string? region,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        bool retryWhileInstanceMissing,
        bool provisionIfInstanceMissing,
        CancellationToken cancellationToken)
    {
        var deadline = _options.TimeProvider.GetUtcNow() + _options.BucketCredentialsTimeout;
        var provisionedDuringWait = false;
        while (true)
        {
            var credentialsResponse = await _client.BucketS3CredentialsAsync(
                bucketId,
                result.EnvironmentId,
                result.ProjectId,
                request.Token,
                cancellationToken).ConfigureAwait(false);

            if (IsBucketInstanceNotFound(credentialsResponse) &&
                provisionIfInstanceMissing &&
                !provisionedDuringWait)
            {
                await ProvisionBucketInstanceAsync(
                    bucketId,
                    bucketName,
                    region,
                    request,
                    result,
                    cancellationToken).ConfigureAwait(false);
                provisionedDuringWait = true;
                retryWhileInstanceMissing = true;
                continue;
            }

            // The instance can be visible before its S3 credentials. In that
            // window even an adopted bucket needs a retry, never a new patch.
            var credentialsPending = credentialsResponse.Errors is { Count: > 0 } errors &&
                errors.All(static error => string.Equals(error.Message, "BucketInstanceCredential not found",
                    StringComparison.OrdinalIgnoreCase));
            if ((credentialsPending || (retryWhileInstanceMissing && IsBucketInstanceNotFound(credentialsResponse))) &&
                _options.TimeProvider.GetUtcNow() < deadline)
            {
                await Task.Delay(_options.BucketCredentialsPollInterval, _options.TimeProvider, cancellationToken)
                    .ConfigureAwait(false);
                continue;
            }

            RailwayGraphQLClient.ThrowIfFailed(credentialsResponse, "bucketS3Credentials");

            var credentials = credentialsResponse.Data?.BucketS3Credentials;
            if (credentials is null ||
                string.IsNullOrWhiteSpace(credentials.AccessKeyId) ||
                string.IsNullOrWhiteSpace(credentials.SecretAccessKey))
            {
                throw new InvalidOperationException(
                    $"bucketS3Credentials did not return access keys for bucket '{bucketName}'. " +
                    "Credentials are not persisted; apply cannot invent them.");
            }

            return credentials;
        }
    }

    private static bool IsBucketInstanceNotFound<T>(RailwayGraphQLResponse<T> response) =>
        response.Errors is { Count: > 0 } &&
        response.Errors.All(static error =>
            !string.IsNullOrWhiteSpace(error.Message) &&
            error.Message.Contains("BucketInstance not found", StringComparison.OrdinalIgnoreCase));

    private async Task ApplyVolumeBackupSchedulesAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        CancellationToken cancellationToken)
    {
        foreach (var managed in plan.ManagedServices)
        {
            if (managed.VolumeBackupScheduleKinds is not { Count: > 0 } requestedRaw)
            {
                continue;
            }

            var requested = RailwayVolumeBackupSchedule.Normalize(requestedRaw, managed.Name);
            var task = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Volume backup schedule for **{managed.Name}**"),
                cancellationToken).ConfigureAwait(false);
            await using (task.ConfigureAwait(false))
            {
                await EnsureManagedServiceIdAsync(plan, request, result, managed, cancellationToken)
                    .ConfigureAwait(false);
                if (!TryGetManagedServiceId(result, managed, out var serviceId))
                {
                    throw new InvalidOperationException(
                        $"Cannot apply volume backup schedules for '{managed.Name}': " +
                        "the official Postgres service id is unknown after template deploy. " +
                        "project(id) did not list a matching service.");
                }

                var volumeInstanceId = await WaitForVolumeInstanceIdAsync(
                    serviceId,
                    managed.Name,
                    request,
                    result,
                    cancellationToken).ConfigureAwait(false);
                result.VolumeInstanceIds[managed.Name] = volumeInstanceId;
                await persistAsync().ConfigureAwait(false);

                var listResponse = await _client.VolumeInstanceBackupScheduleListAsync(
                    volumeInstanceId,
                    request.Token,
                    cancellationToken).ConfigureAwait(false);
                RailwayGraphQLClient.ThrowIfFailed(listResponse, "volumeInstanceBackupScheduleList");

                var existingSchedules = listResponse.Data?.VolumeInstanceBackupScheduleList ?? [];
                var existingKinds = existingSchedules
                    .Select(static schedule => schedule.Kind)
                    .Where(static kind => !string.IsNullOrWhiteSpace(kind))
                    .Cast<string>()
                    .ToList();
                var existingOfficial = existingKinds.Count == 0
                    ? []
                    : RailwayVolumeBackupSchedule.Normalize(existingKinds, managed.Name);
                var union = RailwayVolumeBackupSchedule.Union(requested, existingOfficial, managed.Name);

                if (RailwayVolumeBackupSchedule.IsSubset(requested, existingOfficial))
                {
                    PersistScheduleIds(result, managed.Name, existingSchedules);
                    await persistAsync().ConfigureAwait(false);
                    await task.CompleteAsync(
                        new MarkdownString(
                            $"Volume backup schedule kinds already present for `{managed.Name}`: " +
                            $"`{string.Join("`, `", union)}`. Mutation skipped."),
                        CompletionState.Completed,
                        cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var update = await _client.VolumeInstanceBackupScheduleUpdateAsync(
                        union,
                        volumeInstanceId,
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(update, "volumeInstanceBackupScheduleUpdate");

                    var refreshed = await _client.VolumeInstanceBackupScheduleListAsync(
                        volumeInstanceId,
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(refreshed, "volumeInstanceBackupScheduleList");
                    PersistScheduleIds(
                        result,
                        managed.Name,
                        refreshed.Data?.VolumeInstanceBackupScheduleList ?? existingSchedules);
                    await persistAsync().ConfigureAwait(false);

                    await task.CompleteAsync(
                        new MarkdownString(
                            $"Applied volume backup schedule kinds for `{managed.Name}`: " +
                            $"`{string.Join("`, `", union)}`. Deploy does not wait for a backup to complete."),
                        CompletionState.Completed,
                        cancellationToken).ConfigureAwait(false);
                }
            }

            // Volume backups are volumeInstanceBackupScheduleUpdate only.
            // Do not call ApplyManagedTemplateRegionAsync again — that was a
            // second serviceInstanceUpdate (a second Railway deploy) in the
            // same ApplyAsync. Region was already sent once above when this
            // apply created the template. Subsequent applies do not re-send
            // a standalone region update just to be safe.
        }
    }

    private async Task EnsureManagedServiceIdAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        RailwayPlanManagedService managed,
        CancellationToken cancellationToken)
    {
        if (TryGetManagedServiceId(result, managed, out _))
        {
            return;
        }

        var response = await _client.ProjectAsync(result.ProjectId, request.Token, cancellationToken)
            .ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(response, "project");
        AdoptServicesFromProject(plan, result, response.Data?.Project);
    }

    private static bool TryGetManagedServiceId(
        RailwayApplyResult result,
        RailwayPlanManagedService managed,
        out string serviceId)
    {
        if (HasServiceId(result, managed.Name))
        {
            serviceId = result.ServiceIds[managed.Name];
            if (result.CreatedServiceIds.ContainsKey(managed.Name))
            {
                result.CreatedServiceIds[managed.Name] = serviceId;
            }

            return true;
        }

        if (HasServiceId(result, managed.TemplateCode))
        {
            serviceId = result.ServiceIds[managed.TemplateCode!];
            result.ServiceIds[managed.Name] = serviceId;
            if (result.CreatedServiceIds.ContainsKey(managed.Name))
            {
                result.CreatedServiceIds[managed.Name] = serviceId;
            }

            return true;
        }

        serviceId = "";
        return false;
    }

    private async Task<string> WaitForVolumeInstanceIdAsync(
        string serviceId,
        string serviceName,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        CancellationToken cancellationToken)
    {
        var deadline = _options.TimeProvider.GetUtcNow() + _options.VolumeInstanceTimeout;
        while (true)
        {
            var volumeInstanceId = await TryFindVolumeInstanceIdAsync(
                serviceId,
                request,
                result,
                cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(volumeInstanceId))
            {
                return volumeInstanceId;
            }

            if (_options.TimeProvider.GetUtcNow() >= deadline)
            {
                throw new InvalidOperationException(
                    $"No Railway volume instance matched Postgres service '{serviceName}' (`{serviceId}`) " +
                    "in environment.volumeInstances. The official template may still be provisioning, " +
                    "or the service has no volume. This integration does not invent a volume id.");
            }

            await Task.Delay(_options.VolumeInstancePollInterval, _options.TimeProvider, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<string?> TryFindVolumeInstanceIdAsync(
        string serviceId,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        CancellationToken cancellationToken)
    {
        string? after = null;
        while (true)
        {
            var response = await _client.EnvironmentAsync(
                result.EnvironmentId,
                result.ProjectId,
                request.Token,
                after,
                first: 50,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(response, "environment");

            var connection = response.Data?.Environment?.VolumeInstances;
            if (connection?.Edges is { } edges)
            {
                foreach (var edge in edges)
                {
                    if (edge.Node is { } node &&
                        !string.IsNullOrWhiteSpace(node.Id) &&
                        string.Equals(node.ServiceId, serviceId, StringComparison.Ordinal))
                    {
                        return node.Id;
                    }
                }
            }

            if (connection?.PageInfo is not { HasNextPage: true } pageInfo ||
                string.IsNullOrWhiteSpace(pageInfo.EndCursor))
            {
                return null;
            }

            after = pageInfo.EndCursor;
        }
    }

    private static void PersistScheduleIds(
        RailwayApplyResult result,
        string serviceName,
        IEnumerable<RailwayVolumeInstanceBackupSchedule> schedules)
    {
        foreach (var schedule in schedules)
        {
            if (string.IsNullOrWhiteSpace(schedule.Id) || string.IsNullOrWhiteSpace(schedule.Kind))
            {
                continue;
            }

            result.VolumeBackupScheduleIds[$"{serviceName}-{schedule.Kind}"] = schedule.Id;
        }
    }

    private async Task ApplyBucketsAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        CancellationToken cancellationToken)
    {
        foreach (var managed in plan.ManagedServices)
        {
            if (!string.Equals(managed.Kind, "bucket", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var task = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Apply Railway bucket **{managed.Name}**"),
                cancellationToken).ConfigureAwait(false);
            await using (task.ConfigureAwait(false))
            {
                var createdThisApply = false;
                if (!result.BucketIds.TryGetValue(managed.Name, out var bucketId) ||
                    string.IsNullOrWhiteSpace(bucketId))
                {
                    var created = await _client.BucketCreateAsync(
                        new BucketCreateInput
                        {
                            ProjectId = result.ProjectId,
                            EnvironmentId = result.EnvironmentId,
                            Name = managed.Name
                        },
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(created, "bucketCreate");
                    bucketId = created.Data?.BucketCreate?.Id;
                    if (string.IsNullOrWhiteSpace(bucketId))
                    {
                        throw new InvalidOperationException($"bucketCreate returned no id for '{managed.Name}'.");
                    }

                    result.BucketIds[managed.Name] = bucketId;
                    createdThisApply = true;
                    await persistAsync().ConfigureAwait(false);
                }

                // bucketCreate is the project record only. The instance (and
                // S3 credentials) come from EnvironmentConfig.buckets via
                // environmentStageChanges + environmentPatchCommit.
                // Adopted canvas buckets already have an instance.
                if (createdThisApply)
                {
                    await ProvisionBucketInstanceAsync(
                        bucketId,
                        managed.Name,
                        managed.Region,
                        request,
                        result,
                        cancellationToken).ConfigureAwait(false);
                }

                // After a real provision, Railway may not have credentials yet.
                // Retry with backoff instead of querying immediately.
                // Canvas-adopted ids already have an instance. A leftover
                // API-only record (bucketCreate without a patch) still needs
                // the same stage + commit, then the same retry.
                var credentials = await WaitForBucketS3CredentialsAsync(
                    bucketId,
                    managed.Name,
                    managed.Region,
                    request,
                    result,
                    retryWhileInstanceMissing: createdThisApply,
                    provisionIfInstanceMissing: !createdThisApply,
                    cancellationToken).ConfigureAwait(false);

                // Credentials stay in memory. Compute services that
                // WithReference the bucket already have ConnectionStrings__{name}
                // in the plan (a non-secret placeholder). ResolveServiceEnvironment
                // replaces that key at upsert time. Do not serviceCreate an
                // image-less holder service and do not put the bucket name
                // into ServiceIds just to host variables.
                var endpoint = string.IsNullOrWhiteSpace(credentials.Endpoint)
                    ? RailwayConstants.BucketS3Endpoint
                    : credentials.Endpoint;
                var bucketName = string.IsNullOrWhiteSpace(credentials.BucketName)
                    ? managed.Name
                    : credentials.BucketName;
                var region = string.IsNullOrWhiteSpace(credentials.Region) ? "auto" : credentials.Region;
                var forcePathStyle = RailwayBucketS3Addressing.ResolveForcePathStyle(
                    endpoint,
                    urlStyle: credentials.UrlStyle);
                result.BucketConnectionStrings[managed.Name] =
                    RailwayBucketS3Addressing.FormatConnectionString(
                        endpoint,
                        credentials.AccessKeyId!,
                        credentials.SecretAccessKey!,
                        bucketName,
                        region,
                        forcePathStyle,
                        credentials.UrlStyle);

                await persistAsync().ConfigureAwait(false);

                await task.CompleteAsync(
                    new MarkdownString($"Bucket `{managed.Name}` is available at `{endpoint}`."),
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task ApplyComputeServicesAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        CancellationToken cancellationToken)
    {
        string? functionImage = null;
        var pending = new List<(string Name, string Id)>();
        foreach (var service in plan.Services)
        {
            var task = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Apply Railway service **{service.Name}**"),
                cancellationToken).ConfigureAwait(false);
            await using (task.ConfigureAwait(false))
            {
                var website = service.WebsiteRepository is not null;
                string? image = null;
                if (service.FunctionSourcePath is not null)
                {
                    image = service.FunctionRuntimeVersion is { } version
                        ? $"ghcr.io/railwayapp/function-bun:{version}"
                        : functionImage ??= await GetFunctionImageAsync(request.Token, cancellationToken).ConfigureAwait(false);
                }
                else if (service.RequiresImage)
                {
                    if (!request.ServiceImages.TryGetValue(service.Name, out image) ||
                        string.IsNullOrWhiteSpace(image) || image.StartsWith('{'))
                    {
                        throw new InvalidOperationException(
                            $"Cannot deploy image-based service '{service.Name}' because no container image was resolved. " +
                            "Railway has no image registry. Push to GHCR or Docker Hub (IContainerRegistry) first. " +
                            "Do not use `railway up`.");
                    }

                    RailwayImageRegistry.EnsureCanPull(service.Name, image, request.RegistryCredentials);
                }

                var settings = RailwayServiceComputeSettings.CreateUpdateInput(service, image);

                if (!result.ServiceIds.TryGetValue(service.Name, out var serviceId) ||
                    string.IsNullOrWhiteSpace(serviceId))
                {
                    var created = await _client.ServiceCreateAsync(
                        new ServiceCreateInput
                        {
                            ProjectId = result.ProjectId,
                            EnvironmentId = result.EnvironmentId,
                            Name = service.Name,
                            Kind = website ? "WEBSITE" : null,
                            Source = service.RequiresImage ? null : settings.Source,
                            Branch = service.Branch
                        },
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(created, "serviceCreate");
                    serviceId = created.Data?.ServiceCreate?.Id;
                    if (string.IsNullOrWhiteSpace(serviceId))
                    {
                        throw new InvalidOperationException($"serviceCreate returned no id for '{service.Name}'.");
                    }

                    result.ServiceIds[service.Name] = serviceId;
                    result.CreatedServiceIds[service.Name] = serviceId;
                    result.AdoptedRailwayServiceNames.Add(service.Name);
                    await persistAsync().ConfigureAwait(false);
                }
                else if (!service.RequiresImage)
                {
                    await VerifySourceAsync(service, serviceId, result.EnvironmentId, request.Token, cancellationToken)
                        .ConfigureAwait(false);
                }

                if (service.VolumeMountPath is not null)
                {
                    await EnsureVolumeAsync(service, serviceId, request.Token, result, persistAsync, cancellationToken)
                        .ConfigureAwait(false);
                }

                if (service.Repository is not null)
                {
                    await ConfigureGitHubAsync(service, serviceId, result, request.Token, cancellationToken).ConfigureAwait(false);
                }

                if (service.RequiresImage && request.RegistryCredentials is not null)
                {
                    await ApplyRegistryCredentialsAsync(
                        serviceId,
                        service.Name,
                        request,
                        result,
                        cancellationToken).ConfigureAwait(false);
                }

                if (service.FunctionSourcePath is not null)
                {
                    settings.StartCommand = request.FunctionCommands[service.Name];
                }

                try
                {
                    var update = await _client.ServiceInstanceUpdateAsync(
                        serviceId,
                        result.EnvironmentId,
                        settings,
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(update, "serviceInstanceUpdate");
                }
                catch (Exception error) when (service.FunctionSourcePath is not null &&
                    error is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException)
                {
                    // Railway can echo GraphQL input in errors. Do not expose encoded source.
                    throw new InvalidOperationException($"Railway could not update Function '{service.Name}'. Check its runtime and service settings.");
                }

                var limitsInput = RailwayServiceComputeSettings.CreateLimitsUpdateInput(
                    service,
                    serviceId,
                    result.EnvironmentId);
                if (limitsInput is not null)
                {
                    var limits = await _client.ServiceInstanceLimitsUpdateAsync(
                        limitsInput,
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(limits, "serviceInstanceLimitsUpdate");
                }

                var variables = ResolveServiceEnvironment(service, request, result);
                if (variables.Count > 0)
                {
                    var upsert = await _client.VariableCollectionUpsertAsync(
                        new VariableCollectionUpsertInput
                        {
                            ProjectId = result.ProjectId,
                            EnvironmentId = result.EnvironmentId,
                            ServiceId = serviceId,
                            Variables = variables
                        },
                        request.Token,
                        cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(upsert, "variableCollectionUpsert");
                }

                if (request.ExternalHttpServices.Contains(service.Name))
                {
                    await EnsureGeneratedServiceDomainAsync(
                        service,
                        request,
                        result,
                        serviceId,
                        reportingStep,
                        cancellationToken).ConfigureAwait(false);

                    await ApplyCustomDomainsAsync(
                        service,
                        request,
                        result,
                        serviceId,
                        reportingStep,
                        persistAsync,
                        cancellationToken).ConfigureAwait(false);
                }

                // Updating the source and settings is separate from requesting a deployment.
                var deploy = await _client.ServiceInstanceDeployV2Async(
                    serviceId,
                    result.EnvironmentId,
                    request.Token,
                    cancellationToken).ConfigureAwait(false);
                RailwayGraphQLClient.ThrowIfFailed(deploy, "serviceInstanceDeployV2");
                pending.Add((service.Name, deploy.Data.GetProperty("serviceInstanceDeployV2").GetString()!));
                await persistAsync().ConfigureAwait(false);

                await task.CompleteAsync(
                    new MarkdownString(service.Repository is { } repository
                        ? $"Requested deployment for `{service.Name}` from `{repository}`."
                        : $"Service `{service.Name}` source.image is `{image}`."),
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }
        }

        // Submit the whole graph before waiting. One service may depend on
        // another service that appears later in the model.
        if (pending.Count > 0)
        {
            await WaitForDeploymentsAsync(pending, request.Token, reportingStep, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ensures one Railway-generated <c>*.up.railway.app</c> domain.
    /// Lists confirmed <c>domains</c> first. Skips
    /// <c>serviceDomainCreate</c> when <c>serviceDomains</c> already has
    /// an id, or when state already has
    /// <see cref="RailwayApplyResult.CreatedServiceDomainIds"/> for the
    /// service. Deploy does not delete extras.
    /// </summary>
    private async Task EnsureGeneratedServiceDomainAsync(
        RailwayPlanService service,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        string serviceId,
        IReportingStep reportingStep,
        CancellationToken cancellationToken)
    {
        try
        {
            var listResponse = await _client.DomainsAsync(
                result.EnvironmentId,
                result.ProjectId,
                serviceId,
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(listResponse, "domains");

            var existing = (listResponse.Data?.Domains?.ServiceDomains ?? [])
                .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate.Id));
            if (existing is not null)
            {
                result.CreatedServiceDomainIds[service.Name] = existing.Id!;
                return;
            }

            if (result.CreatedServiceDomainIds.TryGetValue(service.Name, out var persistedId) &&
                !string.IsNullOrWhiteSpace(persistedId))
            {
                return;
            }

            var domain = await _client.ServiceDomainCreateAsync(
                new ServiceDomainCreateInput
                {
                    ServiceId = serviceId,
                    EnvironmentId = result.EnvironmentId,
                    TargetPort = service.TargetPort
                },
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(domain, "serviceDomainCreate");
            var createdDomainId = domain.Data?.ServiceDomainCreate?.Id;
            if (!string.IsNullOrWhiteSpace(createdDomainId))
            {
                result.CreatedServiceDomainIds[service.Name] = createdDomainId;
            }
        }
        catch (InvalidOperationException exception)
        {
            result.Warnings.Add(exception.Message);
            reportingStep.Log(Microsoft.Extensions.Logging.LogLevel.Warning, exception.Message);
        }
    }

    private async Task ApplyCustomDomainsAsync(
        RailwayPlanService service,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        string serviceId,
        IReportingStep reportingStep,
        Func<Task> persistAsync,
        CancellationToken cancellationToken)
    {
        if (service.CustomDomains is not { Count: > 0 } hostnames)
        {
            return;
        }

        var listResponse = await _client.DomainsAsync(
            result.EnvironmentId,
            result.ProjectId,
            serviceId,
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(listResponse, "domains");

        var existing = listResponse.Data?.Domains?.CustomDomains ?? [];

        foreach (var hostname in hostnames)
        {
            var task = await reportingStep.CreateTaskAsync(
                new MarkdownString($"Custom domain `{hostname}` for **{service.Name}**"),
                cancellationToken).ConfigureAwait(false);
            await using (task.ConfigureAwait(false))
            {
                var (domain, created) = await EnsureCustomDomainAsync(
                    hostname,
                    service.TargetPort,
                    existing,
                    request,
                    result,
                    serviceId,
                    cancellationToken).ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(domain.Id))
                {
                    throw new InvalidOperationException(
                        $"Railway did not return a custom domain id for '{hostname}'.");
                }

                result.CustomDomainIds[hostname] = domain.Id;
                if (created)
                {
                    result.CreatedCustomDomainIds[hostname] = domain.Id;
                }

                await persistAsync().ConfigureAwait(false);
                await task.CompleteAsync(
                    new MarkdownString(FormatCustomDomainReport(hostname, domain)),
                    CompletionState.Completed,
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<(RailwayCustomDomain Domain, bool Created)> EnsureCustomDomainAsync(
        string hostname,
        int? targetPort,
        IReadOnlyList<RailwayCustomDomain> existing,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        string serviceId,
        CancellationToken cancellationToken)
    {
        var match = existing.FirstOrDefault(candidate =>
            string.Equals(candidate.Domain, hostname, StringComparison.OrdinalIgnoreCase));
        if (match is not null && !string.IsNullOrWhiteSpace(match.Id))
        {
            if (targetPort is { } port && match.TargetPort != port)
            {
                var updated = await _client.CustomDomainUpdateAsync(
                    result.EnvironmentId,
                    match.Id,
                    port,
                    request.Token,
                    cancellationToken).ConfigureAwait(false);
                RailwayGraphQLClient.ThrowIfFailed(updated, "customDomainUpdate");
                if (updated.Data?.Succeeded != true)
                {
                    throw new InvalidOperationException($"customDomainUpdate failed for '{hostname}'.");
                }
            }

            var queried = await _client.CustomDomainAsync(
                match.Id,
                result.ProjectId,
                request.Token,
                cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(queried, "customDomain");
            return (queried.Data?.CustomDomain
                ?? throw new InvalidOperationException(
                    $"customDomain returned no custom domain for '{hostname}'."), false);
        }

        var available = await _client.CustomDomainAvailableAsync(
            hostname,
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(available, "customDomainAvailable");

        if (available.Data?.CustomDomainAvailable is { Available: false } unavailable)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(unavailable.Message)
                    ? $"Custom domain '{hostname}' is not available."
                    : $"Custom domain '{hostname}' is not available: {unavailable.Message}");
        }

        var created = await _client.CustomDomainCreateAsync(
            new CustomDomainCreateInput
            {
                Domain = hostname,
                EnvironmentId = result.EnvironmentId,
                ProjectId = result.ProjectId,
                ServiceId = serviceId,
                TargetPort = targetPort
            },
            request.Token,
            cancellationToken).ConfigureAwait(false);
        RailwayGraphQLClient.ThrowIfFailed(created, "customDomainCreate");
        return (created.Data?.CustomDomainCreate
            ?? throw new InvalidOperationException(
                $"customDomainCreate returned no custom domain for '{hostname}'."), true);
    }

    private static string FormatCustomDomainReport(string hostname, RailwayCustomDomain domain)
    {
        var lines = new List<string>
        {
            $"Custom domain `{hostname}`."
        };

        if (domain.Status?.DnsRecords is { Count: > 0 } records)
        {
            lines.Add("DNS records (as Railway returned them; this integration does not rewrite record types):");
            foreach (var record in records)
            {
                lines.Add(
                    $"- `{record.RecordType}` `{record.Fqdn}` → `{record.RequiredValue}`");
            }
        }

        if (domain.Status is { } status)
        {
            if (!string.IsNullOrWhiteSpace(status.VerificationDnsHost) ||
                !string.IsNullOrWhiteSpace(status.VerificationToken))
            {
                lines.Add($"Verification TXT host: `{status.VerificationDnsHost}`");
                lines.Add($"Verification token: `{status.VerificationToken}`");
            }

            lines.Add($"Verified: {status.Verified.ToString().ToLowerInvariant()}");
            if (!string.IsNullOrWhiteSpace(status.CertificateStatus))
            {
                lines.Add($"Certificate: `{status.CertificateStatus}`");
            }
        }

        lines.Add(
            "Add both the routing record and the verification TXT. Missing TXT returns 404 even if the routing record resolves. " +
            "Railway issues Let's Encrypt after verify. This integration does not talk to your DNS provider. " +
            "Pending DNS or certificate does not fail the deploy.");
        return string.Join("\n", lines);
    }

    private async Task WaitForDeploymentsAsync(
        List<(string Name, string Id)> pending,
        string token,
        IReportingStep reportingStep,
        CancellationToken cancellationToken)
    {
        var deadline = _options.TimeProvider.GetUtcNow() + _options.DeploymentTimeout;
        var task = await reportingStep.CreateTaskAsync("Check Railway deployments", cancellationToken).ConfigureAwait(false);
        await using (task.ConfigureAwait(false))
        {
            while (pending.Count > 0)
            {
                foreach (var deployment in pending.ToArray())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var response = await _client.DeploymentAsync(deployment.Id, token, cancellationToken).ConfigureAwait(false);
                    RailwayGraphQLClient.ThrowIfFailed(response, "deployment");
                    var status = response.Data?.Deployment?.Status;
                    var label = $"Railway service '{deployment.Name}' deployment '{deployment.Id}'";
                    switch (status)
                    {
                        case "SUCCESS" or "SLEEPING":
                            pending.Remove(deployment);
                            break;
                        case "QUEUED" or "INITIALIZING" or "BUILDING" or "DEPLOYING" or "WAITING":
                            await task.UpdateAsync($"{label} is {status}.", cancellationToken).ConfigureAwait(false);
                            break;
                        case "NEEDS_APPROVAL":
                            throw new InvalidOperationException($"{label} requires approval in Railway ({status}).");
                        default:
                            var detail = status is "FAILED" or "CRASHED"
                                ? await DescribeDeploymentFailureAsync(deployment.Id, token, cancellationToken).ConfigureAwait(false)
                                : "";
                            throw new InvalidOperationException(
                                $"{label} did not succeed ({status ?? "missing status"}).{detail} Check the Railway build and deployment logs.");
                    }
                }

                if (pending.Count == 0)
                {
                    break;
                }

                var remaining = deadline - _options.TimeProvider.GetUtcNow();
                if (remaining <= TimeSpan.Zero)
                {
                    throw new TimeoutException("Timed out waiting for Railway deployments: " +
                        string.Join(", ", pending.Select(item => $"{item.Name} ({item.Id})")));
                }

                var delay = _options.DeploymentPollInterval;
                await Task.Delay(delay < remaining ? delay : remaining, _options.TimeProvider, cancellationToken)
                    .ConfigureAwait(false);
            }

            await task.CompleteAsync("Railway deployments confirmed.", CompletionState.Completed, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static Dictionary<string, string> ResolveServiceEnvironment(
        RailwayPlanService service,
        RailwayApplyRequest request,
        RailwayApplyResult result)
    {
        var variables = new Dictionary<string, string>(service.Environment, StringComparer.Ordinal);
        if (request.ResolvedServiceEnvironment.TryGetValue(service.Name, out var resolved) &&
            resolved is not null)
        {
            foreach (var pair in resolved)
            {
                if (!string.IsNullOrWhiteSpace(pair.Value))
                {
                    variables[pair.Key] = pair.Value;
                }
            }
        }

        foreach (var pair in result.BucketConnectionStrings)
        {
            var key = $"ConnectionStrings__{pair.Key}";
            if (variables.ContainsKey(key))
            {
                variables[key] = pair.Value;
            }
        }

        foreach (var pair in variables.ToArray())
        {
            variables[pair.Key] = RailwayReferenceExpressions.RewriteServiceName(
                pair.Value,
                result.AdoptedRailwayServiceNames, result.TemplateServiceNames);
        }

        foreach (var pair in variables.ToArray())
        {
            if (string.IsNullOrWhiteSpace(pair.Value))
            {
                variables.Remove(pair.Key);
            }
        }

        return variables;
    }

    private async Task AdoptExistingProjectResourcesAsync(
        RailwayPlan plan,
        RailwayApplyRequest request,
        RailwayApplyResult result,
        IReportingStep reportingStep,
        CancellationToken cancellationToken)
    {
        var task = await reportingStep.CreateTaskAsync(
            new MarkdownString($"List existing Railway project `{result.ProjectId}` services and buckets"),
            cancellationToken).ConfigureAwait(false);
        await using (task.ConfigureAwait(false))
        {
            var response = await _client.ProjectAsync(result.ProjectId, request.Token, cancellationToken)
                .ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(response, "project");

            var adoptedServices = AdoptServicesFromProject(plan, result, response.Data?.Project);
            foreach (var service in plan.Services)
            {
                if (result.ServiceIds.ContainsKey(service.Name) &&
                    !result.AdoptedRailwayServiceNames.Contains(service.Name, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Unable to verify the kind of recorded service '{service.Name}' in the current project.");
                }
            }

            var target = response.Data?.Project?.Environments?.Edges?
                .FirstOrDefault(edge => edge.Node?.Id == result.EnvironmentId)?.Node;
            if (target is null && !result.CreatedEnvironment)
            {
                throw new InvalidOperationException(
                    $"Railway did not return the target environment '{plan.RailwayEnvironmentName}' in this project.");
            }

            if (target?.UnmergedChangesCount is > 0)
            {
                throw new InvalidOperationException(
                    $"Railway environment '{plan.RailwayEnvironmentName}' has staged changes. " +
                    "Review and deploy or discard them in Railway before running aspire deploy.");
            }

            var adoptedBuckets = AdoptBucketsFromProject(plan, result, response.Data?.Project);

            await task.CompleteAsync(
                FormatAdoptCompletion(adoptedServices, adoptedBuckets),
                CompletionState.Completed,
                cancellationToken).ConfigureAwait(false);
        }
    }

    private static int AdoptServicesFromProject(
        RailwayPlan plan,
        RailwayApplyResult result,
        RailwayProject? project)
    {
        var adopted = 0;
        if (project?.Services?.Edges is not { } edges)
        {
            return adopted;
        }

        foreach (var edge in edges)
        {
            if (edge.Node is not { } node ||
                string.IsNullOrWhiteSpace(node.Id) ||
                string.IsNullOrWhiteSpace(node.Name))
            {
                continue;
            }

            // Leftover image-less services from earlier previews share the
            // bucket Aspire name. They are not compute and not a bucket id.
            if (plan.IsBucketOnlyName(node.Name))
            {
                continue;
            }

            var planned = plan.Services.Find(service =>
                string.Equals(service.Name, node.Name, StringComparison.OrdinalIgnoreCase));
            if (planned is not null && node.Kind != (planned.WebsiteRepository is null ? null : "WEBSITE"))
            {
                throw new InvalidOperationException(
                    $"Railway service '{node.Name}' has a different service kind. Choose a different name or convert it in Railway first.");
            }

            if (planned is not null && result.ServiceIds.TryGetValue(node.Name, out var recordedId) && recordedId != node.Id)
            {
                throw new InvalidOperationException($"Railway service '{node.Name}' no longer matches its recorded id.");
            }

            result.AdoptedRailwayServiceNames.Add(node.Name);
            adopted++;

            var database = plan.ManagedServices.Find(managed =>
                managed.RequiresTemplateNameLookup && managed.MatchesServiceName(node.Name));
            if (database is not null)
            {
                if (node.Kind is not null ||
                    (result.TemplateServiceNames.TryGetValue(database.Name, out var previous) && previous != node.Name) ||
                    (result.ServiceIds.TryGetValue(database.Name, out var knownId) && knownId != node.Id))
                {
                    throw new InvalidOperationException(
                        $"Railway database '{database.Name}' has conflicting service matches. Check the project and deployment state.");
                }

                result.TemplateServiceNames[database.Name] = node.Name;
                result.ServiceIds[database.Name] = node.Id;
                RecordAppliedTemplate(database, result);
                continue;
            }

            result.ServiceIds[node.Name] = node.Id;
            foreach (var managed in plan.ManagedServices)
            {
                if (!managed.MatchesServiceName(node.Name))
                {
                    continue;
                }

                result.ServiceIds[managed.Name] = node.Id;
                if (!string.IsNullOrWhiteSpace(managed.TemplateCode))
                {
                    RecordAppliedTemplate(managed, result);
                }
            }
        }

        return adopted;
    }

    private static int AdoptBucketsFromProject(
        RailwayPlan plan,
        RailwayApplyResult result,
        RailwayProject? project)
    {
        var adopted = 0;
        if (project?.Buckets?.Edges is not { } edges)
        {
            return adopted;
        }

        foreach (var edge in edges)
        {
            if (edge.Node is not { } node ||
                string.IsNullOrWhiteSpace(node.Id) ||
                string.IsNullOrWhiteSpace(node.Name))
            {
                continue;
            }

            foreach (var managed in plan.ManagedServices)
            {
                if (!string.Equals(managed.Kind, "bucket", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(managed.Name, node.Name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // A same-name service is unrelated. Never copy ServiceIds into BucketIds.
                result.BucketIds[managed.Name] = node.Id;
                adopted++;
            }
        }

        return adopted;
    }

    private static string FormatAdoptCompletion(int adoptedServices, int adoptedBuckets)
    {
        if (adoptedServices == 0 && adoptedBuckets == 0)
        {
            return "No existing Railway services or buckets matched plan names.";
        }

        return $"Adopted {adoptedServices} existing Railway service id(s) and {adoptedBuckets} bucket id(s) by name.";
    }

    private static bool ShouldSkipTemplateDeploy(RailwayPlanManagedService managed, RailwayApplyResult result)
    {
        if (result.AppliedTemplateCodes.Contains(managed.TemplateCode, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        return HasServiceId(result, managed.Name) ||
               HasServiceId(result, managed.TemplateCode);
    }

    private static void RecordAppliedTemplate(RailwayPlanManagedService managed, RailwayApplyResult result)
    {
        if (!string.IsNullOrWhiteSpace(managed.TemplateCode) &&
            !result.AppliedTemplateCodes.Contains(managed.TemplateCode, StringComparer.OrdinalIgnoreCase))
        {
            result.AppliedTemplateCodes.Add(managed.TemplateCode);
        }
    }

    /// <summary>
    /// Drops leftover image-less bucket holder services from
    /// <see cref="RailwayApplyResult.ServiceIds"/> so they are not
    /// persisted as compute and are not used as variable hosts.
    /// </summary>
    private static void ForgetBucketOnlyServiceIds(RailwayPlan plan, RailwayApplyResult result)
    {
        foreach (var managed in plan.ManagedServices)
        {
            if (!plan.IsBucketOnlyName(managed.Name))
            {
                continue;
            }

            result.ServiceIds.Remove(managed.Name);
            result.CreatedServiceIds.Remove(managed.Name);
            result.AdoptedRailwayServiceNames.RemoveWhere(name =>
                string.Equals(name, managed.Name, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static bool HasServiceId(RailwayApplyResult result, string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        result.ServiceIds.TryGetValue(name, out var serviceId) &&
        !string.IsNullOrWhiteSpace(serviceId);

    private static bool WasManagedServicePresent(
        RailwayDeploymentSnapshot snapshot,
        RailwayPlanManagedService managed)
    {
        if (!string.IsNullOrWhiteSpace(managed.TemplateCode) &&
            snapshot.TemplateCodes.Contains(managed.TemplateCode))
        {
            return true;
        }

        return SnapshotHasServiceId(snapshot, managed.Name) ||
               SnapshotHasServiceId(snapshot, managed.TemplateCode);
    }

    private static bool SnapshotHasServiceId(RailwayDeploymentSnapshot snapshot, string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        snapshot.ServiceIds.TryGetValue(name, out var serviceId) &&
        !string.IsNullOrWhiteSpace(serviceId);

    private static void SeedFromProduction(RailwayDeploymentSnapshot snapshot, RailwayApplyResult result)
    {
        foreach (var pair in snapshot.ProductionServiceIds)
        {
            result.ServiceIds.TryAdd(pair.Key, pair.Value);
        }

        foreach (var pair in snapshot.ProductionBucketIds)
        {
            result.BucketIds.TryAdd(pair.Key, pair.Value);
        }

        foreach (var code in snapshot.ProductionTemplateCodes)
        {
            if (!result.AppliedTemplateCodes.Contains(code, StringComparer.OrdinalIgnoreCase))
            {
                result.AppliedTemplateCodes.Add(code);
            }
        }
    }

    private static string? FindEnvironmentId(RailwayNamedResourceConnection? connection, string name)
    {
        if (connection?.Edges is null)
        {
            return null;
        }

        foreach (var edge in connection.Edges)
        {
            if (edge.Node is { } node &&
                string.Equals(node.Name, name, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(node.Id))
            {
                return node.Id;
            }
        }

        return null;
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static bool IsWorkflowSuccess(string? status) =>
        status is not null &&
        (status.Equals("Complete", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Success", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Succeeded", StringComparison.OrdinalIgnoreCase));

    private static bool IsWorkflowFailure(string? status) =>
        status is not null &&
        (status.Equals("Error", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Failed", StringComparison.OrdinalIgnoreCase) ||
         status.Equals("Failure", StringComparison.OrdinalIgnoreCase));
}
