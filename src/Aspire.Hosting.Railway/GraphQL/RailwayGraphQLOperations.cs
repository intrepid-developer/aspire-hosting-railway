namespace Aspire.Hosting.Railway;

/// <summary>
/// Confirmed Railway GraphQL v2 operation documents plus the documented
/// <c>project(id)</c> query. Do not invent extra mutations.
/// Deprecated: <c>pluginCreate</c>, <c>templateDeploy</c> v1.
/// </summary>
public static class RailwayGraphQLOperations
{
    /// <summary>
    /// Lists a project's services, environments, and buckets. Documented in
    /// Railway's GraphQL overview as <c>project(id)</c>; this is the same
    /// confirmed query, with the schema field <c>buckets</c> selected the same
    /// way as <c>services</c> (which also selects <c>kind</c> for Website adoption).
    /// Apply adopts existing services and buckets by name. This is not a new
    /// operation name.
    /// </summary>
    public const string Project = """
        query project($id: String!, $servicesAfter: String, $environmentsAfter: String, $bucketsAfter: String,
                      $services: Boolean!, $environments: Boolean!, $buckets: Boolean!) {
          project(id: $id) {
            name
            services(first: 100, after: $servicesAfter) @include(if: $services) {
              edges { node { id name kind } }
              pageInfo { hasNextPage endCursor }
            }
            environments(first: 100, after: $environmentsAfter) @include(if: $environments) {
              edges { node { id name unmergedChangesCount } }
              pageInfo { hasNextPage endCursor }
            }
            buckets(first: 100, after: $bucketsAfter) @include(if: $buckets) {
              edges { node { id name } }
              pageInfo { hasNextPage endCursor }
            }
          }
        }
        """;

    /// <summary>Discover Railway's current Bun runtime without embedding a registry tag.</summary>
    public const string FunctionRuntime = """
        query functionRuntime {
          functionRuntime(name: bun) { latestVersion { image } }
        }
        """;

    /// <summary>Verify the current service source before adopting a source-backed workload.</summary>
    public const string ServiceInstance = """
        query serviceInstance($environmentId: String!, $serviceId: String!) {
          serviceInstance(environmentId: $environmentId, serviceId: $serviceId) {
            source { repo image }
          }
        }
        """;

    /// <summary>Look up the service's deployment trigger in the target environment.</summary>
    public const string DeploymentTriggers = """
        query deploymentTriggers($projectId: String!, $environmentId: String!, $serviceId: String!) {
          deploymentTriggers(projectId: $projectId, environmentId: $environmentId, serviceId: $serviceId, first: 2) {
            edges { node { id repository branch checkSuites } }
            pageInfo { hasNextPage }
          }
        }
        """;

    /// <summary>Update only explicitly managed properties of the matching trigger.</summary>
    public const string DeploymentTriggerUpdate = """
        mutation deploymentTriggerUpdate($id: String!, $input: DeploymentTriggerUpdateInput!) {
          deploymentTriggerUpdate(id: $id, input: $input) { id repository branch checkSuites }
        }
        """;

    /// <summary>Read whether automatic deployment is enabled and available.</summary>
    public const string ServiceInstanceAutoDeployStatus = """
        query serviceInstanceAutoDeployStatus($projectId: String!, $environmentId: String!, $serviceId: String!) {
          serviceInstanceAutoDeployStatus(projectId: $projectId, environmentId: $environmentId, serviceId: $serviceId) {
            enabled canEnable
          }
        }
        """;

    /// <summary>Set automatic deployment for a service in one environment.</summary>
    public const string ServiceInstanceAutoDeployUpdate = """
        mutation serviceInstanceAutoDeployUpdate($input: ServiceInstanceAutoDeployUpdateInput!) {
          serviceInstanceAutoDeployUpdate(input: $input) { enabled }
        }
        """;

    /// <summary>Create and mount a volume on one service in the target environment.</summary>
    public const string VolumeCreate = """
        mutation volumeCreate($input: VolumeCreateInput!) {
          volumeCreate(input: $input) { id }
        }
        """;

    /// <summary>Read deployment phases without retrieving logs or arbitrary event payloads.</summary>
    public const string DeploymentEvents = """
        query deploymentEvents($id: String!) {
          deploymentEvents(id: $id, last: 10) { edges { node { step completedAt } } }
        }
        """;

    /// <summary>Reads the status of the exact deployment returned by serviceInstanceDeployV2.</summary>
    public const string Deployment = """
        query deployment($id: String!) {
          deployment(id: $id) { status }
        }
        """;

    /// <summary>Creates a Railway project. Requires an account or workspace token.</summary>
    public const string ProjectCreate = """
        mutation projectCreate($input: ProjectCreateInput!) {
          projectCreate(input: $input) {
            id
            name
            environments {
              edges {
                node {
                  id
                  name
                }
              }
            }
          }
        }
        """;

    /// <summary>Creates an environment. Pass <c>sourceEnvironmentId</c> to duplicate; <c>ephemeral</c> is reserved for later PRs.</summary>
    public const string EnvironmentCreate = """
        mutation environmentCreate($input: EnvironmentCreateInput!) {
          environmentCreate(input: $input) {
            id
            name
          }
        }
        """;

    /// <summary>Creates a service. Always pass <c>environmentId</c>.</summary>
    public const string ServiceCreate = """
        mutation serviceCreate($input: ServiceCreateInput!) {
          serviceCreate(input: $input) {
            id
            name
          }
        }
        """;

    /// <summary>
    /// Updates a service instance. Always pass <c>environmentId</c> (official docs and
    /// this apply path; the live schema marks it optional). Confirmed input fields:
    /// <c>source.image</c>, <c>multiRegionConfig</c>, <c>sleepApplication</c>,
    /// <c>numReplicas</c> when only <c>WithReplicas</c> is set, plus optional
    /// <c>healthcheckPath</c> (String), <c>healthcheckTimeout</c> (Int seconds),
    /// <c>restartPolicyType</c> (<c>RestartPolicyType</c>: <c>ALWAYS</c> |
    /// <c>NEVER</c> | <c>ON_FAILURE</c>), <c>restartPolicyMaxRetries</c>
    /// (Int), <c>startCommand</c> (String), <c>preDeployCommand</c>
    /// (<c>[String!]</c>), <c>overlapSeconds</c> (Int),
    /// <c>drainingSeconds</c> (Int), and <c>cronSchedule</c> (String)
    /// verified on the live schema 2026-08-20. Never send
    /// <c>numReplicas</c> and <c>multiRegionConfig</c> together. Official
    /// Postgres / Redis templates send <c>region</c> plus
    /// <c>numReplicas</c> 1 when a compute region is set; they do not
    /// send <c>multiRegionConfig</c>. Omit unset
    /// healthcheck, restart-policy, start-command, pre-deploy, teardown,
    /// and cron fields; do not send <c>null</c>. ServiceInstance has no
    /// <c>multiRegionConfig</c> read field. Do not send
    /// <c>registryCredentials</c> here — that slice lives on
    /// <c>EnvironmentConfig.services.{id}.deploy</c>.
    /// </summary>
    public const string ServiceInstanceUpdate = """
        mutation serviceInstanceUpdate($serviceId: String!, $environmentId: String!, $input: ServiceInstanceUpdateInput!) {
          serviceInstanceUpdate(serviceId: $serviceId, environmentId: $environmentId, input: $input)
        }
        """;

    /// <summary>
    /// Updates per-replica CPU and memory. Always pass <c>environmentId</c> and
    /// <c>serviceId</c> on <c>ServiceInstanceLimitsUpdateInput</c>. Confirmed
    /// optional fields: <c>vCPUs</c> and <c>memoryGB</c> (floats). This is a
    /// different mutation from <c>serviceInstanceUpdate</c>; do not add those
    /// fields onto <c>ServiceInstanceUpdateInput</c>. Official
    /// <see href="https://docs.railway.com/guides/manage-services"/> and live
    /// schema 2026-08-20. Config-as-code equivalent is
    /// <c>deploy.limitOverride.containers</c> (<c>cpu</c> / <c>memoryBytes</c>)
    /// and is not the apply path.
    /// </summary>
    public const string ServiceInstanceLimitsUpdate = """
        mutation serviceInstanceLimitsUpdate($input: ServiceInstanceLimitsUpdateInput!) {
          serviceInstanceLimitsUpdate(input: $input)
        }
        """;

    /// <summary>Deploys a service instance from its current source image.</summary>
    public const string ServiceInstanceDeployV2 = """
        mutation serviceInstanceDeployV2($serviceId: String!, $environmentId: String!) {
          serviceInstanceDeployV2(serviceId: $serviceId, environmentId: $environmentId)
        }
        """;

    /// <summary>Upserts a collection of service or shared variables.</summary>
    public const string VariableCollectionUpsert = """
        mutation variableCollectionUpsert($input: VariableCollectionUpsertInput!) {
          variableCollectionUpsert(input: $input)
        }
        """;

    /// <summary>
    /// Creates a Railway-provided HTTP domain. Confirmed
    /// <c>ServiceDomainCreateInput.targetPort</c> (Int, live schema
    /// 2026-08-20) is optional; omit when unset.
    /// </summary>
    public const string ServiceDomainCreate = """
        mutation serviceDomainCreate($input: ServiceDomainCreateInput!) {
          serviceDomainCreate(input: $input) {
            id
            domain
          }
        }
        """;

    /// <summary>
    /// Lists Railway-provided and custom domains for a service. Confirmed
    /// <c>domains(environmentId, projectId, serviceId)</c> (live schema
    /// 2026-08-20) returns <c>AllDomains</c>. Always pass all three ids.
    /// </summary>
    public const string Domains = """
        query domains($environmentId: String!, $projectId: String!, $serviceId: String!) {
          domains(environmentId: $environmentId, projectId: $projectId, serviceId: $serviceId) {
            customDomains {
              id
              domain
              targetPort
              status {
                verified
                verificationToken
                verificationDnsHost
                certificateStatus
                dnsRecords {
                  fqdn
                  recordType
                  requiredValue
                  purpose
                  status
                }
              }
            }
            serviceDomains {
              id
              domain
            }
          }
        }
        """;

    /// <summary>
    /// Reads one custom domain by id. Confirmed
    /// <c>customDomain(id, projectId)</c> (live schema 2026-08-20). Used to
    /// re-query status after adopt. <c>verificationToken</c> lives on
    /// <c>CustomDomainStatus</c>, not on <c>DNSRecords</c>.
    /// </summary>
    public const string CustomDomain = """
        query customDomain($id: String!, $projectId: String!) {
          customDomain(id: $id, projectId: $projectId) {
            id
            domain
            targetPort
            status {
              verified
              verificationToken
              verificationDnsHost
              certificateStatus
              dnsRecords {
                fqdn
                recordType
                requiredValue
                purpose
                status
              }
            }
          }
        }
        """;

    /// <summary>
    /// Checks whether a custom hostname can be added. Confirmed
    /// <c>customDomainAvailable(domain)</c> (live schema 2026-08-20) returns
    /// <c>DomainAvailable { available, message }</c>.
    /// </summary>
    public const string CustomDomainAvailable = """
        query customDomainAvailable($domain: String!) {
          customDomainAvailable(domain: $domain) {
            available
            message
          }
        }
        """;

    /// <summary>
    /// Creates a custom hostname. Confirmed
    /// <c>customDomainCreate(input: CustomDomainCreateInput!)</c> (live
    /// schema 2026-08-20). Required input: <c>domain</c>,
    /// <c>environmentId</c>, <c>projectId</c>, <c>serviceId</c>. Optional
    /// <c>targetPort</c> Int; omit when unset. Do not send <c>null</c>. Do
    /// not call <c>customDomainDelete</c> or
    /// <c>customDomainIssueCertificate</c> on this path.
    /// </summary>
    public const string CustomDomainCreate = """
        mutation customDomainCreate($input: CustomDomainCreateInput!) {
          customDomainCreate(input: $input) {
            id
            domain
            targetPort
            status {
              verified
              verificationToken
              verificationDnsHost
              certificateStatus
              dnsRecords {
                fqdn
                recordType
                requiredValue
                purpose
                status
              }
            }
          }
        }
        """;

    /// <summary>
    /// Updates an adopted custom domain target port. Confirmed
    /// <c>customDomainUpdate(environmentId, id, targetPort)</c> (live schema
    /// 2026-08-20). Call only when the Aspire HTTP target port is known and
    /// differs from the adopted domain. Always pass <c>environmentId</c>.
    /// </summary>
    public const string CustomDomainUpdate = """
        mutation customDomainUpdate($environmentId: String!, $id: String!, $targetPort: Int) {
          customDomainUpdate(environmentId: $environmentId, id: $id, targetPort: $targetPort)
        }
        """;

    /// <summary>Fetches a template by code. Pass the returned <c>id</c> as <c>templateId</c> and use <c>serializedConfig</c>; never invent template UUIDs.</summary>
    public const string Template = """
        query template($code: String) {
          template(code: $code) {
            id
            code
            serializedConfig
          }
        }
        """;

    /// <summary>Deploys a template using the fetched <c>templateId</c> and serialized config.</summary>
    public const string TemplateDeployV2 = """
        mutation templateDeployV2($input: TemplateDeployV2Input!) {
          templateDeployV2(input: $input) {
            projectId
            workflowId
          }
        }
        """;

    /// <summary>Polls a workflow started by template deploy.</summary>
    public const string WorkflowStatus = """
        query workflowStatus($workflowId: String!) {
          workflowStatus(workflowId: $workflowId) {
            status
            error
          }
        }
        """;

    /// <summary>
    /// Creates the project-level bucket record. Confirmed
    /// <c>BucketCreateInput</c> (live schema 2026-08-23): <c>projectId</c>
    /// (String!), optional <c>environmentId</c> and <c>name</c>. There is no
    /// <c>region</c> field. <c>environmentId</c> is documented as
    /// unimplemented for deploying instances. The instance is provisioned
    /// with <see cref="EnvironmentStageChanges"/> then
    /// <see cref="EnvironmentPatchCommit"/>.
    /// </summary>
    public const string BucketCreate = """
        mutation bucketCreate($input: BucketCreateInput!) {
          bucketCreate(input: $input) {
            id
            name
          }
        }
        """;

    /// <summary>
    /// Reads S3 credentials for a bucket. <c>projectId</c> is required by Railway.
    /// The payload field is <c>bucketName</c> (not <c>bucket</c>). Prefer returned
    /// <c>endpoint</c> (documented host is https://t3.storageapi.dev;
    /// <c>storage.railway.app</c> is a legacy alias). Select <c>urlStyle</c>
    /// (<c>virtual</c> / <c>path</c>). Callers must not persist the secret.
    /// </summary>
    public const string BucketS3Credentials = """
        query bucketS3Credentials($bucketId: String!, $environmentId: String!, $projectId: String!) {
          bucketS3Credentials(bucketId: $bucketId, environmentId: $environmentId, projectId: $projectId) {
            accessKeyId
            secretAccessKey
            endpoint
            region
            bucketName
            urlStyle
          }
        }
        """;

    /// <summary>
    /// Stages an <c>EnvironmentConfig</c> patch. Confirmed
    /// <c>environmentStageChanges(environmentId: String!, input: EnvironmentConfig!, merge: Boolean) → EnvironmentPatch!</c>
    /// (live schema 2026-08-23). <c>EnvironmentConfig</c> is a scalar whose
    /// JSON Schema is <c>https://backboard.railway.com/schema/environment.schema.json</c>.
    /// Slices used: <c>buckets.{id}.region</c> + <c>isCreated</c> after
    /// <c>bucketCreate</c>, and
    /// <c>services.{serviceId}.deploy.registryCredentials</c>
    /// (<c>{ username, password }</c>) so Railway can pull private images.
    /// Send a JSON object, not a string. Merge when adding onto an existing
    /// staged patch. Do not add registry fields onto
    /// <c>serviceInstanceUpdate</c>.
    /// </summary>
    public const string EnvironmentStageChanges = """
        mutation environmentStageChanges($environmentId: String!, $input: EnvironmentConfig!, $merge: Boolean) {
          environmentStageChanges(environmentId: $environmentId, input: $input, merge: $merge) {
            id
            status
          }
        }
        """;

    /// <summary>
    /// Commits the provided <c>EnvironmentConfig</c> patch. Confirmed
    /// <c>environmentPatchCommit(commitMessage: String, environmentId: String!, patch: EnvironmentConfig) → String!</c>
    /// (live schema 2026-08-23). This is the apply-now path the official
    /// CLI uses after <c>bucketCreate</c> and for private-registry
    /// credentials. Always pass <c>environmentId</c> and the patch object.
    /// Omit unset; do not send <c>null</c>.
    /// </summary>
    public const string EnvironmentPatchCommit = """
        mutation environmentPatchCommit($environmentId: String!, $patch: EnvironmentConfig, $commitMessage: String) {
          environmentPatchCommit(environmentId: $environmentId, patch: $patch, commitMessage: $commitMessage)
        }
        """;

    /// <summary>Commits staged environment patches.</summary>
    public const string EnvironmentPatchCommitStaged = """
        mutation environmentPatchCommitStaged($environmentId: String!) {
          environmentPatchCommitStaged(environmentId: $environmentId)
        }
        """;

    /// <summary>Lists Railway regions.</summary>
    public const string Regions = """
        query regions {
          regions {
            name
          }
        }
        """;

    /// <summary>
    /// Reads an environment including <c>volumeInstances</c>. Confirmed
    /// <c>environment(id: String!, projectId: String)</c> (live schema
    /// 2026-08-20). <c>Environment.volumeInstances</c> is
    /// <c>EnvironmentVolumeInstancesConnection</c> with Relay
    /// <c>edges</c> / <c>pageInfo</c>. Edge type is
    /// <c>EnvironmentVolumeInstancesConnectionEdge</c> (<c>cursor</c>,
    /// <c>node</c>). <c>VolumeInstance</c> fields used here:
    /// <c>id</c>, <c>serviceId</c>, <c>volumeId</c>,
    /// <c>environmentId</c>, <c>mountPath</c>. Optional connection args
    /// <c>after</c> / <c>first</c> are omitted when unset. Do not use
    /// <c>adminVolumeInstancesForVolume</c>. <c>volumeInstance(id)</c>
    /// is not used unless the id is already known. Service has no
    /// <c>volumes</c> field; ServiceInstance has no <c>volume</c> field.
    /// </summary>
    public const string Environment = """
        query environment($id: String!, $projectId: String, $after: String, $first: Int) {
          environment(id: $id, projectId: $projectId) {
            volumeInstances(after: $after, first: $first) {
              edges {
                node {
                  id
                  serviceId
                  volumeId
                  environmentId
                  mountPath
                  region
                  isPendingDeletion
                }
              }
              pageInfo {
                hasNextPage
                endCursor
              }
            }
          }
        }
        """;

    /// <summary>
    /// Lists volume backup schedules. Confirmed
    /// <c>volumeInstanceBackupScheduleList(volumeInstanceId: String!)</c>
    /// (live schema 2026-08-20) returns
    /// <c>[VolumeInstanceBackupSchedule]</c> (a list, not a connection).
    /// Fields: <c>id</c>, <c>kind</c>, <c>name</c>, <c>cron</c>,
    /// <c>createdAt</c>, <c>retentionSeconds</c>.
    /// </summary>
    public const string VolumeInstanceBackupScheduleList = """
        query volumeInstanceBackupScheduleList($volumeInstanceId: String!) {
          volumeInstanceBackupScheduleList(volumeInstanceId: $volumeInstanceId) {
            id
            kind
            name
            cron
            createdAt
            retentionSeconds
          }
        }
        """;

    /// <summary>
    /// Replaces the volume backup schedule kinds set. Confirmed
    /// <c>volumeInstanceBackupScheduleUpdate(kinds: [VolumeInstanceBackupScheduleKind!]!, volumeInstanceId: String!)</c>
    /// returns <c>Boolean!</c> (live schema 2026-08-20). Enum values:
    /// <c>DAILY</c>, <c>WEEKLY</c>, <c>MONTHLY</c>. No input wrapper.
    /// Do not send <c>null</c>. Apply unions requested kinds with
    /// already-present kinds so a dashboard schedule this plan did not
    /// mention is not removed. Do not call
    /// <c>volumeInstanceBackupCreate</c> / <c>Delete</c> / <c>Lock</c> /
    /// <c>Restore</c>, <c>volumeInstancePITRRestore</c>,
    /// <c>enablePitrForHaCluster</c>, or <c>pluginCreate</c>.
    /// </summary>
    public const string VolumeInstanceBackupScheduleUpdate = """
        mutation volumeInstanceBackupScheduleUpdate($kinds: [VolumeInstanceBackupScheduleKind!]!, $volumeInstanceId: String!) {
          volumeInstanceBackupScheduleUpdate(kinds: $kinds, volumeInstanceId: $volumeInstanceId)
        }
        """;

    /// <summary>
    /// Deletes a service. Confirmed
    /// <c>serviceDelete(environmentId: String, id: String!) → Boolean!</c>
    /// (live schema 2026-08-20). Always pass <c>environmentId</c> when
    /// known. For non-fork environments the live schema deletes the
    /// service in every non-fork environment — destroy skips this
    /// mutation when another persistent environment remains. Do not
    /// invent <c>serviceInstanceDelete</c>.
    /// </summary>
    public const string ServiceDelete = """
        mutation serviceDelete($id: String!, $environmentId: String) {
          serviceDelete(id: $id, environmentId: $environmentId)
        }
        """;

    /// <summary>
    /// Deletes a Railway-provided HTTP domain. Confirmed
    /// <c>serviceDomainDelete(id: String!) → Boolean!</c> (live schema
    /// 2026-08-20). Destroy only; deploy does not call this.
    /// </summary>
    public const string ServiceDomainDelete = """
        mutation serviceDomainDelete($id: String!) {
          serviceDomainDelete(id: $id)
        }
        """;

    /// <summary>
    /// Deletes a custom hostname. Confirmed
    /// <c>customDomainDelete(id: String!) → Boolean!</c> (live schema
    /// 2026-08-20). Destroy only; deploy does not call this.
    /// </summary>
    public const string CustomDomainDelete = """
        mutation customDomainDelete($id: String!) {
          customDomainDelete(id: $id)
        }
        """;

    /// <summary>
    /// Deletes a Railway environment. Confirmed
    /// <c>environmentDelete(id: String!) → Boolean!</c> (live schema
    /// 2026-08-20). Destroy calls this only when this integration
    /// created the environment (<c>environmentCreate</c>), not when it
    /// was adopted or bundled with <c>projectCreate</c>.
    /// </summary>
    public const string EnvironmentDelete = """
        mutation environmentDelete($id: String!) {
          environmentDelete(id: $id)
        }
        """;
}
