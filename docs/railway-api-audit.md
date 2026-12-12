# Railway GraphQL coverage audit

12 December 2026 · [CLI 5.81.1 schema](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/schema.json) · [Full field inventory](railway-api-inventory.csv) · [AppHost examples](websites-and-databases.md)

The integration uses Railway GraphQL v2. The [inventory](railway-api-inventory.csv) lists every root field in the published CLI snapshot, its arguments, return type, deprecation flag and whether the typed client defines an operation for it. The schema includes account, internal and legacy fields. Visibility in the snapshot does not establish token access or support for a particular plan.

| Root | CLI fields | CLI deprecated | [Live fields](railway-api-live-inventory.csv) | Live deprecated | In client |
| --- | ---: | ---: | ---: | ---: | ---: |
| Query | 166 | 7 | 172 | 5 | 16 |
| Mutation | 240 | 11 | 272 | 8 | 23 |
| Subscription | 14 | 1 | 13 | 0 | 0 |
| Total | 420 | 19 | 457 | 13 | 39 |

All 39 operation documents and field names on 14 typed input models validate against both schemas. The live inventory is a point-in-time list of public API signatures. Neither inventory contains project data. Counts include operations outside AppHost deployment. Schema checks cannot validate the contents of JSON scalars, token permissions or deployment outcomes.

## What changed

- **[Functions, builds and volumes](service-sources.md).** The client follows the [CLI Function encoding](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/commands/functions/common.rs). Runtime discovery can be permission restricted. A pinned version bypasses that lookup. GitHub deployments check the repository and manage trigger settings only when requested. Aspire's volume binding supplies the mount path.
- **Websites.** The [CLI Website operation](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/mutations/strings/WebsiteServiceCreate.graphql) sets `ServiceCreateInput.kind` to `WEBSITE`. The [repository source](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/mutations/strings/ServiceCreate.graphql) uses `source.repo`. The new path combines these fields and sends optional `rootDirectory` and `buildCommand` via `serviceInstanceUpdate`. It checks the [existing service kind](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/queries/strings/Project.graphql) before adoption. [Railway detects static builds](https://docs.railway.com/websites). The two input types expose no explicit static mode, output directory or SPA fallback field. These remain dashboard settings. The local CLI upload flow is outside this GraphQL client.
- **MySQL and MongoDB.** The [CLI database list](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/controllers/database.rs) has four engines. The new satellites complete this set alongside Postgres and Redis. They reuse the template workflow and [MySQL](https://docs.railway.com/databases/mysql) and [MongoDB](https://docs.railway.com/databases/mongodb) private variables. Template identity, service name and Aspire resource name can differ. Apply resolves actual names and ids before wiring references and rejects ambiguous matches.
- **Custom domains.** The old document requested subfields on [a Boolean result](https://github.com/railwayapp/cli/blob/056ff70e6b4ea394715e6ec2f770dd76eb861abd/src/gql/mutations/strings/CustomDomainUpdate.graphql). It now checks the Boolean and reads DNS details with `customDomain`. The client also rejects false Boolean mutation results and missing deployment ids. Tests use operation-specific scalar envelopes.
- **Ownership.** An integration-created project can contain services added manually later. Destroy checks recorded ownership before deleting services. It keeps the existing cross-environment guard and legacy state handling.

## Live deployment checks

On 12 December 2026 a disposable Railway project exercised the Aspire deployment pipeline and typed GraphQL documents. A temporary HTTP handler sent the documents through the authenticated Railway CLI. This checked the live schema and response handling. The production bearer-token transport was tested offline. The temporary branch was removed and Railway confirmed the project's deletion timestamp.

| Check | Result |
| --- | --- |
| Website | Railway built the GitHub branch with `/site` as root. Both the page and the example data returned HTTP 200. |
| Databases | MySQL, MongoDB, PostgreSQL and Redis reached `SUCCESS`. A GitHub Dockerfile build of the sample API returned `Healthy` for MySQL and MongoDB. PostgreSQL and Redis had provisioning checks only. |
| Function and volume | The pinned Bun runtime passed its health check. A POST incremented the counter and a later GET returned the same value after redeployment. |
| Bucket | Creation, credential retrieval and adoption succeeded. A new instance can return `BucketInstanceCredential not found` while keys are pending. Apply retries this case without re-provisioning. |
| GitHub and runtime settings | Disabling automatic deployments removed the trigger. Re-enabling restored it and apply updated the branch. The API reported the requested Dockerfile, watch pattern, tracing and IPv6 egress. |
| Restricted features | Railway denied runtime discovery and reported automatic instrumentation unavailable. Pinning the Bun version and omitting instrumentation allowed the combined deployment to complete. |

## Coverage and next steps

The [operation contract](graphql.md) describes the subset used by apply and destroy. The remaining fields fall into the following groups.

| Area | Current behavior | Candidate work or boundary |
| --- | --- | --- |
| Projects, environments and staged patches | Create, adopt, duplicate production and tear down owned environments. Commit bucket and registry patches. | Discovery pages through all three connections. Apply checks the target for staged changes and omits the blanket commit. The preflight cannot lock the environment against concurrent edits. |
| Services, deployment and builds | Images, Websites, GitHub builds and triggers, environment variables, limits, regions, sleep, health checks, restart, commands, cron and cutover. Apply polls each submitted deployment id until completion. | Check Website content over HTTPS. Source changes to a different repository require manual review. |
| Functions, templates and imports | Single-file Bun Functions and four single-server database templates. | Function version rollback remains manual. Multi-service templates also need a mapping from each created service to its owner. |
| Volumes, backups and HA | Single writable compute volumes, template-managed volumes and Postgres schedule union. | Keep restore, HA conversion, PITR and manual backup operations outside automatic apply. Product capabilities vary by engine. A public AppHost mapping needs verified engine-specific inputs and data-loss protections. |
| Buckets | Create, stage instance, commit, obtain S3 credentials and adopt. | Bucket updates and credential resets have separate lifecycle implications. No bucket deletion root appears in this snapshot. |
| Domains, DNS, CDN and networks | Generated and custom HTTP domains, DNS reporting, IPv6 egress and private service references. | Edge rules replace whole sections. Verify ownership and preserve dashboard configuration before supporting changes. TCP proxies, DNS registration and egress gateways remain outside this provider. |
| Metrics, logs, tracing and notifications | Deployment status and failure events, tracing, automatic instrumentation and DNS status. | Additional diagnostics could use logs, metrics or RailQL. Streaming subscriptions need a separate transport and cancellation policy. |
| Workspaces, billing, authentication, integrations, agents, sandboxes, flags and platform administration | No account administration. | Keep these separate from the application deployment lifecycle. Deprecated plugin operations are excluded. |

## Reproduce the audit

Use Python with `graphql-core==3.3.2` and a local checkout of the [Railway CLI](https://github.com/railwayapp/cli/tree/056ff70e6b4ea394715e6ec2f770dd76eb861abd) at the linked revision. Run from this repo's root.

```sh
python3 scripts/audit-graphql.py /path/to/cli/src/gql/schema.json > /tmp/railway-api-inventory.csv
diff -u docs/railway-api-inventory.csv /tmp/railway-api-inventory.csv
```

The script reads files only. It treats the upstream type system as supplied because this snapshot deprecates `Team.id` on an implementation of `Node`. GraphQL operation validation remains enabled. Review changes to the CSV before adopting a newer snapshot.

To compare a fresh live schema, run `railway api schema` with an authenticated CLI, save the response outside the checkout and pass its path to the same script. Compare the result with [the live inventory](railway-api-live-inventory.csv). The schema changes independently of CLI releases.
