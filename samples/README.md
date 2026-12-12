# Run the examples

Install .NET SDK 11 and Aspire CLI 17.0.1. Run these commands from the repository root. Use the explicit AppHost path because the repository default is Playground. Local runs and plan generation need no Railway account, registry credentials or deployment token.

| Example | What runs locally | Railway plan |
| --- | --- | --- |
| [Website](Website.AppHost/AppHost.cs) | Python 3 serves the [interactive explorer](../site) on an Aspire-assigned port. Open **site** in the dashboard. | A GitHub-backed Railway Website with `/site` as its root. |
| [Databases](Databases.AppHost/AppHost.cs) | An [ASP.NET Core API](Databases.Api/Program.cs) waits for MySQL and MongoDB containers. Check `/health` for connectivity. | Two database templates and an API with private connection strings. |
| [Functions](Functions.AppHost/AppHost.cs) | Bun serves a counter. POST to increment, then GET to check the count. | A Railway Function with a persistent volume mounted at `/data`. |
| [Playground](Playground.AppHost/AppHost.cs) | Two [API](Playground.Api/Program.cs) replicas, PostgreSQL, Redis and an S3-compatible emulator. | A scaled API, two database templates and a bucket in Amsterdam. |

Start one example. Website needs `python3` on the path. Functions needs `bun` on the path. Databases and Playground need a running container engine. Allow time to pull the images on first run.

```sh
aspire run --apphost samples/Website.AppHost/Website.AppHost.csproj
aspire run --apphost samples/Databases.AppHost/Databases.AppHost.csproj
aspire run --apphost samples/Functions.AppHost/Functions.AppHost.csproj
aspire run --apphost samples/Playground.AppHost/Playground.AppHost.csproj
```

## Inspect the plan

```sh
aspire publish --apphost samples/Databases.AppHost/Databases.AppHost.csproj -o artifacts/example
```

Open `artifacts/example/railway/railway-plan.json`. Compare the API's `WithReference` calls to the `ConnectionStrings__mysql` and `ConnectionStrings__mongo` entries. On deploy the integration resolves template service names and Railway supplies the referenced values.

Before a real [deployment](../docs/publish-and-deploy.md), configure a registry and replace `api.example.com` for Playground only. Website and Databases need Railway GitHub access to a branch containing `/site` and the API build files respectively. For forks, update `WebsiteRepository` or `GitHubRepository` and set `Branch` as appropriate. Read [service sources and volumes](../docs/service-sources.md). See [Website and database limitations](../docs/websites-and-databases.md).

## Maintain the explorer

The [live explorer](https://intrepid-developer.github.io/aspire-hosting-railway/) shows the planned topology of these examples. It does not connect to a Railway account. Select a resource and switch between the C# source and the generated JSON. The inspector identifies a relevant GraphQL operation for each resource. The command at the bottom copies the full publish command for that example.

- Run `python3 scripts/site-examples.py` after changing a sample or plan format. Review the public [snapshot](../site/examples.json) before committing. Source and literal environment values are public.
- CI runs `python3 scripts/site-examples.py --check` to republish all four examples into a temporary directory and compare them with the snapshot.
- For a standalone preview run `python3 -m http.server 8080 --bind 127.0.0.1 --directory site` and visit [localhost](http://127.0.0.1:8080/).
- To publish on GitHub, select **GitHub Actions** under **Settings → Pages**, then run [Publish example explorer](../.github/workflows/pages.yml) on `main` after CI passes. The manual workflow uploads only `site/`. See [GitHub Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).
