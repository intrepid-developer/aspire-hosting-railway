namespace Aspire.Hosting.Railway;

public sealed partial class RailwayGraphQLApplyService
{
    private async Task<string> GetFunctionImageAsync(string token, CancellationToken cancellationToken)
    {
        var data = await _client.ExecuteAsync<FunctionRuntimeData>(
            "functionRuntime", RailwayGraphQLOperations.FunctionRuntime, new { }, token, cancellationToken)
            .ConfigureAwait(false);
        var image = data.FunctionRuntime?.LatestVersion?.Image;
        if (!IsFunctionImage(image))
        {
            throw new InvalidOperationException("Railway did not return a recognized Bun Function runtime image.");
        }

        return image!;
    }

    private static bool IsFunctionImage(string? image)
    {
        const string prefix = "ghcr.io/railwayapp/function-bun:";
        return image is not null && image.StartsWith(prefix, StringComparison.Ordinal) &&
            image.Length > prefix.Length && !image.Any(char.IsWhiteSpace);
    }

    private async Task VerifySourceAsync(
        RailwayPlanService service, string serviceId, string environmentId, string token, CancellationToken cancellationToken)
    {
        var data = await _client.ExecuteAsync<ServiceInstanceData>(
            "serviceInstance", RailwayGraphQLOperations.ServiceInstance,
            new { environmentId, serviceId }, token, cancellationToken).ConfigureAwait(false);
        var source = data.ServiceInstance?.Source;
        if (service.FunctionSourcePath is not null
                ? !IsFunctionImage(source?.Image)
                : !string.Equals(source?.Repo, service.Repository, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' has a different source. Check the service name and source before adopting it.");
        }
    }

    private async Task ConfigureGitHubAsync(
        RailwayPlanService service, string serviceId, RailwayApplyResult result, string token, CancellationToken cancellationToken)
    {
        var scope = new { result.ProjectId, result.EnvironmentId, serviceId };
        // Disabling auto-deploy removes the GitHub trigger. Restore it before
        // looking up its branch or check policy on a later deployment.
        if (service.AutoDeploy is { } enabled)
        {
            await ConfigureAutoDeployAsync(service.Name, enabled, serviceId, result, token, cancellationToken)
                .ConfigureAwait(false);
        }

        if (service.Branch is not null || service.WaitForChecks.HasValue)
        {
            var data = await _client.ExecuteAsync<TriggerData>(
                "deploymentTriggers", RailwayGraphQLOperations.DeploymentTriggers, scope, token, cancellationToken)
                .ConfigureAwait(false);
            if (data.DeploymentTriggers is not { PageInfo.HasNextPage: false, Edges: [{ Node: { } trigger }] } ||
                string.IsNullOrWhiteSpace(trigger.Id) ||
                !string.Equals(trigger.Repository, service.Repository, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Expected one matching GitHub deployment trigger for '{service.Name}'. Check the connected branch in Railway.");
            }

            var input = new DeploymentTriggerUpdateInput
            {
                Branch = service.Branch == trigger.Branch ? null : service.Branch,
                CheckSuites = service.WaitForChecks == trigger.CheckSuites ? null : service.WaitForChecks
            };
            if (input.Branch is not null || input.CheckSuites.HasValue)
            {
                var change = await _client.ExecuteAsync<TriggerUpdateData>(
                    "deploymentTriggerUpdate", RailwayGraphQLOperations.DeploymentTriggerUpdate,
                    new { trigger.Id, input }, token, cancellationToken).ConfigureAwait(false);
                var updated = change.DeploymentTriggerUpdate;
                if (updated?.Id != trigger.Id ||
                    !string.Equals(updated.Repository, service.Repository, StringComparison.OrdinalIgnoreCase) ||
                    updated.Branch != (service.Branch ?? trigger.Branch) ||
                    updated.CheckSuites != (service.WaitForChecks ?? trigger.CheckSuites))
                {
                    throw new InvalidOperationException($"Railway did not confirm the trigger update for '{service.Name}'.");
                }
            }
        }
    }

    private async Task ConfigureAutoDeployAsync(
        string name, bool enabled, string serviceId, RailwayApplyResult result, string token, CancellationToken cancellationToken)
    {
        var scope = new { result.ProjectId, result.EnvironmentId, serviceId };
        var current = await _client.ExecuteAsync<AutoDeployData>(
            "serviceInstanceAutoDeployStatus", RailwayGraphQLOperations.ServiceInstanceAutoDeployStatus,
            scope, token, cancellationToken).ConfigureAwait(false);
        var status = current.ServiceInstanceAutoDeployStatus;
        if (status?.Enabled == enabled)
        {
            return;
        }

        if (status?.Enabled is null || (enabled && status.CanEnable is not true))
        {
            throw new InvalidOperationException($"Check automatic deploy availability for '{name}' in Railway.");
        }

        var autoDeploy = new ServiceInstanceAutoDeployUpdateInput
        {
            ProjectId = result.ProjectId,
            EnvironmentId = result.EnvironmentId,
            ServiceId = serviceId,
            Enabled = enabled
        };
        var response = await _client.ExecuteAsync<AutoDeployUpdateData>(
            "serviceInstanceAutoDeployUpdate", RailwayGraphQLOperations.ServiceInstanceAutoDeployUpdate,
            new { input = autoDeploy }, token, cancellationToken).ConfigureAwait(false);
        if (response.ServiceInstanceAutoDeployUpdate?.Enabled != enabled)
        {
            throw new InvalidOperationException($"Railway did not confirm automatic deploy settings for '{name}'.");
        }
    }

    private async Task<string> DescribeDeploymentFailureAsync(string id, string token, CancellationToken cancellationToken)
    {
        try
        {
            var data = await _client.ExecuteAsync<DeploymentEventsData>(
                "deploymentEvents", RailwayGraphQLOperations.DeploymentEvents, new { id }, token, cancellationToken)
                .ConfigureAwait(false);
            // Step names are schema enum values. No log lines, payloads or source code.
            var steps = data.DeploymentEvents?.Edges?
                .Where(edge => edge.Node?.CompletedAt is null)
                .Select(edge => edge.Node?.Step)
                .Where(step => !string.IsNullOrWhiteSpace(step))
                .Distinct().ToArray();
            return steps is { Length: > 0 } ? $" Unfinished steps: {string.Join(", ", steps)}." : "";
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested &&
            error is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException)
        {
            // Preserve the original failure if the token cannot read events.
            return "";
        }
    }
}
