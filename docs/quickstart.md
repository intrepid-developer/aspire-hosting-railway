# Getting started

Run this site from an Aspire AppHost, then publish a Railway plan for it without creating any cloud resources.

## Prerequisites

- Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) for the samples, as specified in [global.json](../global.json). The [Aspire prerequisites](https://aspire.dev/get-started/prerequisites/) list .NET 10 for C# AppHosts. The samples target `net11.0`.
- For the Website example, install Git and make sure `python3` is on your path. For the database examples, start a container runtime such as Docker Desktop or Podman.
- You can run the examples and publish plans without a Railway account.

## Install the Aspire CLI

Use the [official Aspire installer](https://aspire.dev/get-started/install-cli/) for your operating system. Choose one of the following commands for the stable release.

**macOS or Linux**

```bash
curl -sSL https://aspire.dev/install.sh | bash
```

**Windows PowerShell**

```powershell
irm https://aspire.dev/install.ps1 | iex
```

Open a new terminal if the command is missing from your path. Verify the installation before continuing.

```sh
aspire --version
dotnet --list-sdks
```

Run `aspire doctor` to diagnose setup problems. To match [this repository’s CI](../.github/workflows/ci.yml) exactly, use the versioned installer for **17.0.1** in place of the stable command above.

```bash
curl -sSL https://aspire.dev/install.sh | bash -s -- --version 17.0.1
```

```powershell
iex "& { $(irm https://aspire.dev/install.ps1) } -Version 17.0.1"
```

## Get the sample

Clone the repository and run the sample commands from its root.

```sh
git clone https://github.com/intrepid-developer/aspire-hosting-railway.git
cd aspire-hosting-railway
```

## Install the package

The sample already references the integration. **Skip this step for the sample.** To use your own Aspire 17.0.1 AppHost targeting .NET 10 or 11, run this command in its project directory.

```sh
dotnet add package IntrepidDeveloper.Aspire.Hosting.Railway --version 17.1.0
```

See [AppHost setup](getting-started.md) for project files, registry settings and credentials.

## Configure your AppHost

Open [Website.AppHost/AppHost.cs](../samples/Website.AppHost/AppHost.cs). The local executable serves the files with Python. During publish, `AddRailwayEnvironment` registers the target and `PublishAsRailwayService` selects the GitHub repository and site directory.

```csharp
using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);
builder.AddRailwayEnvironment("railway");

var site = builder.AddExecutable("site", "python3", "../../site", "-m", "http.server")
    .WithHttpEndpoint(name: "http")
    .WithExternalHttpEndpoints()
    .PublishAsRailwayService(s =>
    {
        s.WebsiteRepository = "intrepid-developer/aspire-hosting-railway";
        s.RootDirectory = "/site";
    });

site.WithArgs(site.GetEndpoint("http").Property(EndpointProperty.TargetPort), "--bind", "127.0.0.1");

builder.Build().Run();
```

## Run locally

```sh
aspire run --apphost samples/Website.AppHost/Website.AppHost.csproj
```

Open the **site** endpoint in the Aspire dashboard. You should see the documentation homepage. Stop the AppHost with Ctrl+C before publishing.

## Publish the plan

```sh
aspire publish --apphost samples/Website.AppHost/Website.AppHost.csproj -o artifacts/example
```

Open `artifacts/example/railway/railway-plan.json`. Look for the service named `site`, its `websiteRepository` and the `/site` root directory. Compare it with the [interactive Website graph](https://aspire-railway.intrepid-developer.com/#Website).

Publishing writes local files. Keep secrets in Aspire parameters because literal environment values appear in the plan.

## Deploy to Railway

Deployment is optional and can incur charges. Fork the sample, set `WebsiteRepository` to your fork and grant Railway access to that repository. Check the [Website requirements](websites-and-databases.md#railway-websites) and configure an [account or workspace token](getting-started.md#token-setup) securely before running the deploy command.

```sh
aspire deploy --apphost samples/Website.AppHost/Website.AppHost.csproj
```

Review [deployment outcomes](publish-and-deploy.md#deployment-outcomes) and [what destroy removes](publish-and-deploy.md#destroy). To explore databases, Functions and storage, try the [other examples](../samples/README.md).
