namespace Aspire.Hosting.Railway;

/// <summary>
/// Validates plan-time compute settings and maps them onto confirmed
/// <c>serviceInstanceUpdate</c> and <c>serviceInstanceLimitsUpdate</c> input fields.
/// </summary>
internal static class RailwayServiceComputeSettings
{
    /// <summary>
    /// Validates region ids, replica counts, and cpu/memory on every compute
    /// service in <paramref name="plan"/>. Managed templates and buckets are
    /// not in <see cref="RailwayPlan.Services"/> and are not validated here.
    /// </summary>
    public static void ValidatePlanServices(RailwayPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        foreach (var managed in plan.ManagedServices)
        {
            // Template deployment state is keyed by code. Never collapse two
            // database resources onto a single volume or an image service.
            if (managed.RequiresTemplateNameLookup &&
                (plan.Services.Exists(service => managed.MatchesServiceName(service.Name)) ||
                 plan.ManagedServices.Exists(other => other != managed &&
                     (managed.MatchesServiceName(other.Name) || other.MatchesServiceName(managed.Name) ||
                      other.TemplateCode == managed.TemplateCode))))
            {
                throw new InvalidOperationException(
                    $"Railway template '{managed.TemplateCode}' needs a unique service name and can only be used once per environment.");
            }
        }

        foreach (var service in plan.Services)
        {
            Validate(service);
            if ((!service.RequiresImage || service.VolumeMountPath is not null || HasNetworkOrTracing(service)) &&
                IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException($"Railway service '{service.Name}' conflicts with a managed resource.");
            }

            if (HasReplicaPlacement(service) && IsVolumeBackedManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is volume-backed and cannot be scaled. " +
                    "Replicas cannot be used with volumes (https://docs.railway.com/volumes/reference). " +
                    "Use the region setting on the database publisher for a single instance.");
            }

            if (HasResourceLimits(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set cpu / memoryGb. " +
                    "serviceInstanceLimitsUpdate is not sent for managed databases or buckets.");
            }

            if (HasHealthcheck(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set healthcheckPath / healthcheckTimeout. " +
                    "Those fields are not sent for managed databases or buckets.");
            }

            if (HasRestartPolicy(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set restartPolicyType / restartPolicyMaxRetries. " +
                    "Those fields are not sent for managed databases or buckets.");
            }

            if (HasStartOrPreDeployCommand(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set startCommand / preDeployCommand. " +
                    "Those fields are not sent for managed databases or buckets.");
            }

            if (HasDeploymentTeardown(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set overlapSeconds / drainingSeconds. " +
                    "Those fields are not sent for managed databases or buckets.");
            }

            if (HasCronSchedule(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set cronSchedule. " +
                    "That field is not sent for managed databases or buckets.");
            }

            if (HasCustomDomains(service) && IsManagedService(plan, service.Name))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' is a managed database or bucket and cannot set customDomains. " +
                    "Custom hostnames are not sent for managed databases or buckets.");
            }
        }
    }

    /// <summary>
    /// Validates official region ids and replica bounds on a compute service plan entry.
    /// </summary>
    public static void Validate(RailwayPlanService service)
    {
        ArgumentNullException.ThrowIfNull(service);

        ValidateSource(service);
        if (service.VolumeMountPath is { } mount &&
            (!mount.StartsWith('/') || mount.Split('/').Skip(1).Any(p => p is "." or ".." || string.IsNullOrWhiteSpace(p)) ||
             mount.Any(char.IsControl) || mount.Contains('\\') || service.Replicas is > 1 ||
             service.ReplicaRegions is { Count: > 0 } || service.WebsiteRepository is not null))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' needs an absolute volume path and one replica in a single region.");
        }

        if (service.TracingEnabled is false && service.AutoInstrumentationEnabled is true)
        {
            throw new InvalidOperationException("Automatic instrumentation requires tracing.");
        }

        if (!string.IsNullOrWhiteSpace(service.Region))
        {
            RailwayRegionMapper.RequireOfficialRegionId(service.Name, service.Region);
        }

        if (service.Replicas is { } replicas)
        {
            EnsureReplicaCount(service.Name, replicas, "replica count");
        }

        if (service.Cpu is { } cpu)
        {
            EnsurePositiveLimit(service.Name, cpu, "cpu");
        }

        if (service.MemoryGb is { } memoryGb)
        {
            EnsurePositiveLimit(service.Name, memoryGb, "memoryGb");
        }

        if (service.HealthcheckTimeout is { } healthcheckTimeout)
        {
            EnsurePositiveTimeout(service.Name, healthcheckTimeout);
        }

        if (service.HealthcheckPath is not null && string.IsNullOrWhiteSpace(service.HealthcheckPath))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' healthcheckPath must be a non-empty HTTP path (for example /health).");
        }

        if (!string.IsNullOrWhiteSpace(service.RestartPolicyType))
        {
            RailwayRestartPolicyMapper.RequireOfficialType(service.Name, service.RestartPolicyType);
        }

        if (service.RestartPolicyMaxRetries is { } restartRetries)
        {
            EnsurePositiveRetries(service.Name, restartRetries);
        }

        if (service.StartCommand is not null && string.IsNullOrWhiteSpace(service.StartCommand))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' startCommand must be a non-empty command.");
        }

        if (service.PreDeployCommand is { Count: > 0 } preDeployCommand &&
            preDeployCommand.Exists(static step => string.IsNullOrWhiteSpace(step)))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' preDeployCommand steps must be non-empty commands.");
        }

        if (service.OverlapSeconds is { } overlapSeconds)
        {
            EnsureNonNegativeSeconds(service.Name, overlapSeconds, "overlapSeconds");
        }

        if (service.DrainingSeconds is { } drainingSeconds)
        {
            EnsureNonNegativeSeconds(service.Name, drainingSeconds, "drainingSeconds");
        }

        if (service.CronSchedule is not null)
        {
            EnsureCronSchedule(service);
        }

        if (service.CustomDomains is { Count: > 0 })
        {
            EnsureCustomDomains(service);
        }

        if (service.ReplicaRegions is not { Count: > 0 } replicaRegions)
        {
            return;
        }

        var total = 0;
        foreach (var pair in replicaRegions)
        {
            RailwayRegionMapper.RequireOfficialRegionId(service.Name, pair.Key);
            EnsureReplicaCount(service.Name, pair.Value, $"replica count for region '{pair.Key}'");
            total = checked(total + pair.Value);
        }

        if (total > RailwayConstants.MaxReplicas)
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' total replicas must be at most {RailwayConstants.MaxReplicas} across all regions. See https://docs.railway.com/cli/scale.");
        }
    }

    private static bool HasNetworkOrTracing(RailwayPlanService service) =>
        service.TracingEnabled.HasValue || service.AutoInstrumentationEnabled.HasValue || service.IPv6EgressEnabled.HasValue;

    private static void ValidateSource(RailwayPlanService service)
    {
        if (service.WebsiteRepository is not null && service.GitHubRepository is not null ||
            service.Repository is not null && service.FunctionSourcePath is not null ||
            !service.RequiresImage && service.Image is not null)
        {
            throw new InvalidOperationException($"Railway service '{service.Name}' must have only one source.");
        }

        if (service.FunctionRuntimeVersion is { } version &&
            (service.FunctionSourcePath is null || version.Split('.') is not [_, _, _] ||
             version.Split('.').Any(part => part.Length == 0 || !part.All(char.IsAsciiDigit))))
        {
            throw new InvalidOperationException("FunctionRuntimeVersion requires a Function source and a numeric major.minor.patch version.");
        }

        if (service.FunctionSourcePath is { } path)
        {
            RailwayFunction.ValidatePath(path);
            if (HasStartOrPreDeployCommand(service))
            {
                throw new InvalidOperationException("Railway Functions manage their own start command and cannot run a pre-deploy command.");
            }
        }

        if (service.WebsiteRepository is not null &&
            (service.TargetPort is not null || service.Serverless is not null || service.DockerfilePath is not null ||
             HasReplicaPlacement(service) || HasResourceLimits(service) || HasHealthcheck(service) ||
             HasRestartPolicy(service) || HasStartOrPreDeployCommand(service) || HasNetworkOrTracing(service) ||
             HasDeploymentTeardown(service) || HasCronSchedule(service)))
        {
            throw new InvalidOperationException($"Railway Website '{service.Name}' cannot specify container runtime settings.");
        }

        if (service.Repository is { } repository)
        {
            if (repository.Split('/') is not [var owner, var repo] ||
                !IsRepositoryPart(owner) || !IsRepositoryPart(repo))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' requires a GitHub owner/repo without a URL or credentials.");
            }

            if (service.AutoDeploy is false && (service.Branch is not null || service.WaitForChecks.HasValue))
            {
                throw new InvalidOperationException(
                    "AutoDeploy = false removes the GitHub trigger. Omit Branch and WaitForChecks or enable automatic deployments.");
            }

            string?[] values = [service.RootDirectory, service.BuildCommand, service.RailwayConfigFile,
                service.DockerfilePath, service.Branch];
            if (values.Any(value => value is not null && (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))) ||
                service.WatchPatterns?.Any(string.IsNullOrWhiteSpace) is true ||
                service.Branch?.Any(char.IsWhiteSpace) is true)
            {
                throw new InvalidOperationException($"Invalid repository settings for Railway service '{service.Name}'.");
            }
        }
        else if (service.RootDirectory is not null || service.BuildCommand is not null || service.Branch is not null ||
                 service.RailwayConfigFile is not null || service.DockerfilePath is not null ||
                 service.WatchPatterns is { Count: > 0 } || service.AutoDeploy.HasValue || service.WaitForChecks.HasValue)
        {
            throw new InvalidOperationException($"Railway service '{service.Name}' requires a GitHub repository for build settings.");
        }
    }

    private static bool IsRepositoryPart(string part) =>
        part is not ("" or "." or "..") &&
        part.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    /// <summary>
    /// Builds <c>serviceInstanceUpdate</c> input for an image or Website, plus
    /// confirmed scale/serverless/region/healthcheck/restart-policy/start-command
    /// /overlap/drain/cron fields when the plan requested them.
    /// </summary>
    public static ServiceInstanceUpdateInput CreateUpdateInput(RailwayPlanService service, string? image)
    {
        ArgumentNullException.ThrowIfNull(service);
        Validate(service);
        if (service.Repository is null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(image);
        }

        var input = new ServiceInstanceUpdateInput
        {
            Source = service.Repository is { } repository
                ? new ServiceSourceInput { Repo = repository }
                : new ServiceSourceInput { Image = image },
            RootDirectory = service.RootDirectory,
            BuildCommand = service.BuildCommand,
            DockerfilePath = service.DockerfilePath,
            RailwayConfigFile = service.RailwayConfigFile,
            WatchPatterns = service.WatchPatterns is { Count: > 0 } ? service.WatchPatterns : null,
            TracingEnabled = service.TracingEnabled ?? (service.AutoInstrumentationEnabled is true ? true : null),
            AutoInstrumentationEnabled = service.AutoInstrumentationEnabled,
            IPv6EgressEnabled = service.IPv6EgressEnabled
        };

        if (service.Serverless is { } serverless)
        {
            input.SleepApplication = serverless;
        }

        var multiRegionConfig = CreateMultiRegionConfig(service);
        if (multiRegionConfig is { Count: > 0 })
        {
            input.MultiRegionConfig = multiRegionConfig;
        }
        else if (service.Replicas is { } replicas)
        {
            input.NumReplicas = replicas;
        }

        ApplyHealthcheck(service, input);
        ApplyRestartPolicy(service, input);
        ApplyStartAndPreDeployCommand(service, input);
        ApplyDeploymentTeardown(service, input);
        ApplyCronSchedule(service, input);
        return input;
    }

    /// <summary>
    /// Builds <c>serviceInstanceLimitsUpdate</c> input when the plan requested
    /// cpu and/or memoryGb. Returns <see langword="null"/> when both are unset
    /// so apply does not send an empty limits mutation.
    /// </summary>
    public static ServiceInstanceLimitsUpdateInput? CreateLimitsUpdateInput(
        RailwayPlanService service,
        string serviceId,
        string environmentId)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        Validate(service);

        if (!HasResourceLimits(service))
        {
            return null;
        }

        return new ServiceInstanceLimitsUpdateInput
        {
            ServiceId = serviceId,
            EnvironmentId = environmentId,
            VCpus = service.Cpu,
            MemoryGb = service.MemoryGb
        };
    }

    internal static bool HasReplicaPlacement(RailwayPlanService service) =>
        service.Replicas is not null ||
        !string.IsNullOrWhiteSpace(service.Region) ||
        service.ReplicaRegions is { Count: > 0 };

    internal static bool HasResourceLimits(RailwayPlanService service) =>
        service.Cpu is not null || service.MemoryGb is not null;

    internal static bool HasHealthcheck(RailwayPlanService service) =>
        !string.IsNullOrWhiteSpace(service.HealthcheckPath) || service.HealthcheckTimeout is not null;

    internal static bool HasRestartPolicy(RailwayPlanService service) =>
        !string.IsNullOrWhiteSpace(service.RestartPolicyType) || service.RestartPolicyMaxRetries is not null;

    internal static bool HasStartOrPreDeployCommand(RailwayPlanService service) =>
        service.StartCommand is not null || service.PreDeployCommand is { Count: > 0 };

    internal static bool HasDeploymentTeardown(RailwayPlanService service) =>
        service.OverlapSeconds is not null || service.DrainingSeconds is not null;

    internal static bool HasCronSchedule(RailwayPlanService service) =>
        service.CronSchedule is not null;

    internal static bool HasCustomDomains(RailwayPlanService service) =>
        service.CustomDomains is { Count: > 0 };

    internal static bool IsVolumeBackedManagedService(RailwayPlan plan, string serviceName) =>
        plan.ManagedServices.Any(managed =>
            !string.IsNullOrWhiteSpace(managed.TemplateCode) &&
            string.Equals(managed.Name, serviceName, StringComparison.OrdinalIgnoreCase));

    internal static bool IsManagedService(RailwayPlan plan, string serviceName) =>
        plan.ManagedServices.Any(managed =>
            string.Equals(managed.Name, serviceName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Prefer <c>replicaRegions</c> over <c>region</c> + <c>WithReplicas</c>. An empty
    /// map is treated as unset so it is not sent.
    /// </summary>
    internal static Dictionary<string, ServiceInstanceRegionConfig>? CreateMultiRegionConfig(
        RailwayPlanService service)
    {
        if (service.ReplicaRegions is { Count: > 0 } replicaRegions)
        {
            return replicaRegions.ToDictionary(
                static pair => pair.Key,
                static pair => new ServiceInstanceRegionConfig { NumReplicas = pair.Value },
                StringComparer.Ordinal);
        }

        if (string.IsNullOrWhiteSpace(service.Region))
        {
            return null;
        }

        return new Dictionary<string, ServiceInstanceRegionConfig>(StringComparer.Ordinal)
        {
            [service.Region] = new ServiceInstanceRegionConfig { NumReplicas = service.Replicas ?? 1 }
        };
    }

    private static void ApplyHealthcheck(RailwayPlanService service, ServiceInstanceUpdateInput input)
    {
        if (!string.IsNullOrWhiteSpace(service.HealthcheckPath))
        {
            input.HealthcheckPath = service.HealthcheckPath;
        }

        if (service.HealthcheckTimeout is { } timeout)
        {
            input.HealthcheckTimeout = timeout;
        }
    }

    private static void ApplyRestartPolicy(RailwayPlanService service, ServiceInstanceUpdateInput input)
    {
        if (!string.IsNullOrWhiteSpace(service.RestartPolicyType))
        {
            input.RestartPolicyType = service.RestartPolicyType;
        }

        if (service.RestartPolicyMaxRetries is { } retries)
        {
            input.RestartPolicyMaxRetries = retries;
        }
    }

    private static void ApplyStartAndPreDeployCommand(RailwayPlanService service, ServiceInstanceUpdateInput input)
    {
        if (!string.IsNullOrWhiteSpace(service.StartCommand))
        {
            input.StartCommand = service.StartCommand;
        }

        if (service.PreDeployCommand is { Count: > 0 } steps)
        {
            input.PreDeployCommand = steps;
        }
    }

    private static void ApplyDeploymentTeardown(RailwayPlanService service, ServiceInstanceUpdateInput input)
    {
        if (service.OverlapSeconds is { } overlapSeconds)
        {
            input.OverlapSeconds = overlapSeconds;
        }

        if (service.DrainingSeconds is { } drainingSeconds)
        {
            input.DrainingSeconds = drainingSeconds;
        }
    }

    private static void ApplyCronSchedule(RailwayPlanService service, ServiceInstanceUpdateInput input)
    {
        if (!string.IsNullOrWhiteSpace(service.CronSchedule))
        {
            input.CronSchedule = service.CronSchedule;
        }
    }

    private static void EnsureCronSchedule(RailwayPlanService service)
    {
        if (string.IsNullOrWhiteSpace(service.CronSchedule))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' cronSchedule must be a non-empty five-field crontab (UTC).");
        }

        var fields = service.CronSchedule.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (fields.Length != 5)
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' cronSchedule must be a five-field crontab (minute hour day month weekday) in UTC. " +
                "Timezone names are not converted. See https://docs.railway.com/cron-jobs.");
        }

        if (IsFasterThanEveryFiveMinutes(fields[0]))
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' cronSchedule cannot run more often than every 5 minutes. " +
                "Railway's minimum frequency is every 5 minutes (UTC). See https://docs.railway.com/cron-jobs.");
        }

        if (GetReplicaCountForCronConflict(service) > 1)
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' cannot combine cronSchedule with replicas greater than 1. " +
                "Cron services are must-exit jobs, not multi-replica always-on services.");
        }

        if (service.Serverless is true)
        {
            throw new InvalidOperationException(
                $"Railway service '{service.Name}' cannot combine cronSchedule with serverless / sleepApplication. " +
                "Cron services are must-exit jobs, not always-on sleep-when-idle services.");
        }
    }

    /// <summary>
    /// Rejects the obvious faster-than-every-5-minutes minute fields without a
    /// cron parser: <c>*</c>, and <c>*/1</c> through <c>*/4</c>.
    /// </summary>
    private static bool IsFasterThanEveryFiveMinutes(string minuteField)
    {
        if (string.Equals(minuteField, "*", StringComparison.Ordinal))
        {
            return true;
        }

        if (minuteField.StartsWith("*/", StringComparison.Ordinal) &&
            int.TryParse(minuteField.AsSpan(2), out var step) &&
            step is >= 1 and <= 4)
        {
            return true;
        }

        return false;
    }

    private static int GetReplicaCountForCronConflict(RailwayPlanService service)
    {
        if (service.ReplicaRegions is { Count: > 0 } replicaRegions)
        {
            var total = 0;
            foreach (var count in replicaRegions.Values)
            {
                total = checked(total + count);
            }

            return total;
        }

        return service.Replicas ?? 1;
    }

    private static void EnsureCustomDomains(RailwayPlanService service)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hostname in service.CustomDomains!)
        {
            if (string.IsNullOrWhiteSpace(hostname))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' customDomains entries must be non-empty hostnames.");
            }

            if (!seen.Add(hostname))
            {
                throw new InvalidOperationException(
                    $"Railway service '{service.Name}' customDomains cannot contain duplicate hostname '{hostname}'.");
            }
        }
    }

    private static void EnsureNonNegativeSeconds(string serviceName, int seconds, string what)
    {
        if (seconds >= 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Railway service '{serviceName}' {what} must be greater than or equal to 0.");
    }

    private static void EnsurePositiveTimeout(string serviceName, int timeout)
    {
        if (timeout > 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Railway service '{serviceName}' healthcheckTimeout must be greater than 0.");
    }

    private static void EnsurePositiveRetries(string serviceName, int retries)
    {
        if (retries > 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Railway service '{serviceName}' restartPolicyMaxRetries must be greater than 0.");
    }

    private static void EnsurePositiveLimit(string serviceName, double value, string what)
    {
        if (double.IsFinite(value) && value > 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Railway service '{serviceName}' {what} must be greater than 0.");
    }

    private static void EnsureReplicaCount(string serviceName, int count, string what)
    {
        if (count < 1)
        {
            throw new InvalidOperationException(
                $"Railway service '{serviceName}' {what} must be at least 1.");
        }

        if (count > RailwayConstants.MaxReplicas)
        {
            throw new InvalidOperationException(
                $"Railway service '{serviceName}' {what} must be at most {RailwayConstants.MaxReplicas}. " +
                "See https://docs.railway.com/cli/scale.");
        }
    }
}
