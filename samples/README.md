# Run the examples

Run one example at a time from the [repository root](https://github.com/intrepid-developer/aspire-hosting-railway). You can try all four without a Railway account.

Follow the [quickstart](../docs/quickstart.md) to install the .NET 11 SDK and Aspire CLI. Each command specifies the AppHost because the repository defaults to Playground. Stop the local app with Ctrl+C before publishing its plan.

## Website

Python 3 serves the [documentation site](../site) on an Aspire-assigned port. Open **site** in the dashboard. The plan builds a Railway Website from the GitHub repository with `/site` as its root.

```sh
aspire run --apphost samples/Website.AppHost/Website.AppHost.csproj
```

```sh
aspire publish --apphost samples/Website.AppHost/Website.AppHost.csproj -o artifacts/example
```

[Explore the graph](https://aspire-railway.intrepid-developer.com/#Website) · [View AppHost.cs](Website.AppHost/AppHost.cs)

## Databases

Start a container engine. The [ASP.NET Core API](Databases.Api/Program.cs) waits for MySQL and MongoDB. Open the API endpoint at `/health` to check both connections. Railway uses two database templates and builds the API from GitHub.

```sh
aspire run --apphost samples/Databases.AppHost/Databases.AppHost.csproj
```

```sh
aspire publish --apphost samples/Databases.AppHost/Databases.AppHost.csproj -o artifacts/example
```

[Explore the graph](https://aspire-railway.intrepid-developer.com/#Databases) · [View AppHost.cs](Databases.AppHost/AppHost.cs)

## Functions

Install Bun and make sure `bun` is on the path. Send a POST to the counter endpoint to increment it, then GET to check the count. The plan maps [counter.ts](Functions.AppHost/counter.ts) to a Railway Function with persistent storage at `/data`.

```sh
aspire run --apphost samples/Functions.AppHost/Functions.AppHost.csproj
```

```sh
aspire publish --apphost samples/Functions.AppHost/Functions.AppHost.csproj -o artifacts/example
```

[Explore the graph](https://aspire-railway.intrepid-developer.com/#Functions) · [View AppHost.cs](Functions.AppHost/AppHost.cs)

## Playground

Start a container engine. The [API](Playground.Api/Program.cs) runs with two replicas, PostgreSQL, Redis and an S3-compatible emulator. In the plan, look for the two database templates and the uploads bucket in Amsterdam.

```sh
aspire run --apphost samples/Playground.AppHost/Playground.AppHost.csproj
```

```sh
aspire publish --apphost samples/Playground.AppHost/Playground.AppHost.csproj -o artifacts/example
```

[Explore the graph](https://aspire-railway.intrepid-developer.com/#Playground) · [View AppHost.cs](Playground.AppHost/AppHost.cs)

## Inspect the plan

Open `artifacts/example/railway/railway-plan.json`. For Databases, compare the API's `WithReference` calls to the `ConnectionStrings__mysql` and `ConnectionStrings__mongo` entries. On deploy the integration resolves template service names and Railway supplies the referenced values.

Before a real [deployment](../docs/publish-and-deploy.md), configure a registry and replace `api.example.com` for Playground only. Website and Databases need Railway GitHub access to a branch containing `/site` and the API build files respectively. For forks, update `WebsiteRepository` or `GitHubRepository` and set `Branch` as appropriate. Read [service sources and volumes](../docs/service-sources.md). See [Website and database limitations](../docs/websites-and-databases.md).

## Maintain the explorer

The [live explorer](https://aspire-railway.intrepid-developer.com/) shows the planned topology of these examples. It does not connect to a Railway account. Select a resource and switch between the C# source and the generated JSON. The inspector identifies a relevant GraphQL operation for each resource. The command at the bottom copies the full publish command for that example.

- To rebuild the static guides and local search index, install `markdown-it-py==4.3.0` in a virtual environment and run `python3 scripts/site-guides.py`. Edit Markdown sources and the shared layout in `site/index.html`, then regenerate before committing. CI checks both snapshots.
- Run `python3 scripts/site-examples.py` after changing a sample or plan format. Review the public [snapshot](../site/examples.json) before committing. Source and literal environment values are public.
- CI runs `python3 scripts/site-examples.py --check` to republish all four examples into a temporary directory and compare them with the snapshot.
- For a standalone preview run `python3 -m http.server 8080 --bind 127.0.0.1 --directory site` and visit [localhost](http://127.0.0.1:8080/).
- To publish on GitHub, select **GitHub Actions** under **Settings → Pages**, then run [Publish example explorer](../.github/workflows/pages.yml) on `main` after CI passes. The manual workflow uploads only `site/`. See [GitHub Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages).
