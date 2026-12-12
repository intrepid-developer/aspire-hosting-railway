namespace Aspire.Hosting.Railway;

public sealed partial class RailwayGraphQLApplyService
{
    private async Task EnsureVolumeAsync(
        RailwayPlanService service, string serviceId, string token, RailwayApplyResult result,
        Func<Task> persistAsync, CancellationToken cancellationToken)
    {
        var mount = service.VolumeMountPath!;
        result.VolumeIds.TryGetValue(service.Name, out var volumeId);
        result.VolumeInstanceIds.TryGetValue(service.Name, out var instanceId);
        var attached = await FindVolumeAsync(serviceId, result, token, cancellationToken).ConfigureAwait(false);

        if (attached is null && volumeId is null && instanceId is null)
        {
            var input = new VolumeCreateInput
            {
                EnvironmentId = result.EnvironmentId,
                ProjectId = result.ProjectId,
                ServiceId = serviceId,
                MountPath = mount,
                Region = service.Region
            };
            var data = await _client.ExecuteAsync<VolumeCreateData>(
                "volumeCreate", RailwayGraphQLOperations.VolumeCreate, new { input }, token, cancellationToken)
                .ConfigureAwait(false);
            volumeId = data.VolumeCreate?.Id;
            if (string.IsNullOrWhiteSpace(volumeId))
            {
                throw new InvalidOperationException($"volumeCreate returned no id for '{service.Name}'.");
            }

            // Persist before polling. A retry must not create a second volume
            // when the first one is still provisioning.
            result.VolumeIds[service.Name] = volumeId;
            await persistAsync().ConfigureAwait(false);
        }

        var deadline = _options.TimeProvider.GetUtcNow() + _options.VolumeInstanceTimeout;
        while (attached is null)
        {
            attached = await FindVolumeAsync(serviceId, result, token, cancellationToken).ConfigureAwait(false);
            if (attached is not null)
            {
                break;
            }

            if (_options.TimeProvider.GetUtcNow() >= deadline)
            {
                throw new InvalidOperationException(
                    $"Railway has not confirmed the recorded volume for '{service.Name}'. Check its attachment before retrying.");
            }

            await Task.Delay(_options.VolumeInstancePollInterval, _options.TimeProvider, cancellationToken).ConfigureAwait(false);
        }

        if (attached.MountPath != mount || attached.EnvironmentId != result.EnvironmentId ||
            string.IsNullOrWhiteSpace(attached.VolumeId) || string.IsNullOrWhiteSpace(attached.Id) ||
            attached.IsPendingDeletion is not false ||
            (volumeId is not null && volumeId != attached.VolumeId) ||
            (instanceId is not null && instanceId != attached.Id) ||
            (service.Region is not null && service.Region != attached.Region))
        {
            throw new InvalidOperationException(
                $"Railway volume for '{service.Name}' does not match the requested mount, region or recorded ids. Review the existing volume in Railway.");
        }

        result.VolumeIds[service.Name] = attached.VolumeId;
        result.VolumeInstanceIds[service.Name] = attached.Id;
        await persistAsync().ConfigureAwait(false);
    }

    private async Task<RailwayVolumeInstance?> FindVolumeAsync(
        string serviceId, RailwayApplyResult result, string token, CancellationToken cancellationToken)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? after = null;
        RailwayVolumeInstance? match = null;
        while (true)
        {
            var response = await _client.EnvironmentAsync(
                result.EnvironmentId, result.ProjectId, token, after, first: 50, cancellationToken).ConfigureAwait(false);
            RailwayGraphQLClient.ThrowIfFailed(response, "environment");
            if (response.Data?.Environment?.VolumeInstances is not { Edges: { } edges, PageInfo: { } page })
            {
                throw new InvalidOperationException("Railway returned an incomplete volume inventory.");
            }

            foreach (var edge in edges)
            {
                var node = edge?.Node ?? throw new InvalidOperationException("Railway returned an incomplete volume edge.");
                if (node.ServiceId == serviceId)
                {
                    if (match is not null)
                    {
                        throw new InvalidOperationException("Railway returned multiple mounts for one service.");
                    }

                    match = node;
                }
            }

            if (!page.HasNextPage)
            {
                return match;
            }

            after = page.EndCursor;
            if (string.IsNullOrWhiteSpace(after) || !seen.Add(after))
            {
                throw new InvalidOperationException("Missing or repeated volume inventory cursor.");
            }
        }
    }
}
