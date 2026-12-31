|Project| Branch |Status|
|---|--------|---|
|Deploy | main | [![AMF Deploy](https://github.com/xxnickles/anime-feed-manager/actions/workflows/amf-deploy.yml/badge.svg)](https://github.com/xxnickles/anime-feed-manager/actions/workflows/amf-deploy.yml) |

Anime Feed Manager
=================

Personal anime season library and episode-feed notifier. Series metadata comes from the [AnimeSchedule](https://animeschedule.net/) API; episode releases come from [nyaa](https://nyaa.si/) RSS, and the [SubsPlease](https://subsplease.org/schedule/) schedule binds the series it carries. Subscribers get an email when new episodes of their series land.

## What it does

| Feature | Behavior |
|---|---|
| Season library | Imports each season's TV series (titles, synopsis, cover, broadcast time, streaming links) from AnimeSchedule |
| Feed bindings | Ties a series to one nyaa release line (group + title + variant). SubsPlease series bind automatically from its schedule; any other group is bound by hand from the admin feed manager |
| Hourly nyaa run | Polls nyaa, catalogues releases of bound series (backfilling after downtime) and emails subscribers about new episodes |
| Feed settlement | Daily: marks a feed complete once its known episode count is catalogued, and retires it six days later (completing the library series), leaving time for v2 releases |
| Releases page | Public page per series (`/tv/releases/{id}`): episodes newest first with magnet, torrent and nyaa links, revisions folded under the latest, observed weekly cadence |
| Subscriptions | Subscribe to airing series, or mark upcoming ones as interested to auto-subscribe when they start |
| Accounts | Passkeys only, no passwords: registration and recovery by emailed link; users rename or remove their passkeys and delete their account |
| Admin | Stats, live job status over SignalR, feed manager, featured season and artwork, account lookup and roles, and maintenance triggers (library import, hourly nyaa run, automated binding, settlement, email link cleanup) |

Process schedules and their Azure settings: [deployment/README.md](deployment/README.md).

| Layer | Stack |
|---|---|
| Web | Blazor SSR (no `blazor.web.js`), [htmx 4](https://four.htmx.org), [hyperscript](https://hyperscript.org/), Tailwind CSS 4 + DaisyUI 5, ApexCharts, passkeys via the ASP.NET Core Identity passkey handler |
| Backend | [Azure Functions](https://learn.microsoft.com/azure/azure-functions/dotnet-isolated-process-guide) (isolated worker, .NET 11), Azure Storage tables/queues/blobs, Azure SignalR |
| Telemetry | OpenTelemetry: Aspire dashboard locally, Application Insights in Azure |
| Local orchestration | [Aspire](https://aspire.dev) |

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Node.js](https://nodejs.org) LTS (CSS and JS builds)
- [Aspire CLI](https://aspire.dev): `curl -sSL https://aspire.dev/install.sh | bash` (PowerShell: `Invoke-RestMethod -Uri "https://aspire.dev/install.ps1" | Invoke-Expression`)
- [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local)
- Docker (Aspire runs the emulators and the mail inbox as containers)

## Quick start

1. `aspire run` from the repository root
2. Sign in as the [first admin](#local-configuration) and import a season from `/admin`

Aspire starts Azurite (data persists in `../azurite-data`, beside the repository; override with the AppHost setting `AzuriteDataPath`), the Azure SignalR emulator, the Mailpit inbox, the JS/CSS watch, Functions and the Web app; its dashboard shows logs and traces from both hosts.

## Local configuration

None is required: the AppHost supplies every required setting, and its values win over a `local.settings.json`.

> **Go easy on AnimeSchedule.** Request bursts, such as exploring its API or repeated imports, can get a `429` that bans the caller's whole IP range for days. The library import runs hourly locally. To lower the risk, or to keep working through an IPv6 ban, create `src/AnimeFeedManager.Functions/local.settings.json` (gitignored):
>
> ```json
> {
>   "IsEncrypted": false,
>   "Values": {
>     "AzureWebJobs.ScheduledTvLibraryUpdate.Disabled": "true",
>     "AzureWebJobs.SeasonRushTvLibraryUpdate.Disabled": "true",
>     "DOTNET_SYSTEM_NET_DISABLEIPV6": "1"
>   }
> }
> ```
>
> The first two settings stop the scheduled imports, leaving imports to the admin UI; the third makes Functions use IPv4 only.

**Email**: every email lands in a local [Mailpit](https://mailpit.axllent.org) inbox, linked from the `mailpit` resource in the Aspire dashboard; nothing is delivered externally, so any made-up address works. Messages are discarded when Aspire stops.

**First admin**: `admin@afm.test` is created at startup without a passkey. To sign in as admin:

1. Open `/recover` in the web app and enter `admin@afm.test`
2. Open the link that arrives in Mailpit and create the passkey

Repeat the steps if the passkey is lost. Other users register with any address, e.g. `user1@afm.test`.

The local inbox and admin exist only in Debug builds, the default for `aspire run` and IDE Run/Debug.

**Real SMTP provider** (optional; replaces Mailpit), e.g. Resend, as AppHost user secrets:

```bash
cd src/AnimeFeedManager.AspireHost
dotnet user-secrets set "Smtp:Host" "smtp.resend.com"
dotnet user-secrets set "Smtp:Username" "resend"
dotnet user-secrets set "Parameters:smtp-password" "<resend-api-key>"
dotnet user-secrets set "Parameters:smtp-from-email" "<sender-address>"
dotnet user-secrets set "DevAdmin:Email" "<address-you-can-read>"
```

`Smtp:Port` defaults to 587 (STARTTLS required). Without `DevAdmin:Email` no admin is created in this mode. Remove `Smtp:Host` to return to Mailpit. Use a separate Resend key for development (Sending access, restricted to the sender domain). Full settings reference: [src/README.md](src/README.md#configuration).

## Documentation

| Document | Contents |
|---|---|
| [src/README.md](src/README.md) | Project map, configuration reference, build and test commands |
| [docs/telemetry.md](docs/telemetry.md) | Telemetry conventions and key dictionary |
| [docs/telemetry-queries.md](docs/telemetry-queries.md) | App Insights KQL for ad-hoc investigation |
| [deployment/README.md](deployment/README.md) | Azure resources, GitHub secrets, workflows, schedules |
| [src/AnimeFeedManager.SourceGenerators/README.md](src/AnimeFeedManager.SourceGenerators/README.md) | Source generators |
| [src/AnimeFeedManager.Web/docs/CUSTOM-EVENTS.md](src/AnimeFeedManager.Web/docs/CUSTOM-EVENTS.md) | Custom client-side events |

## Deployment

GitHub Actions deploy Bicep infrastructure, Functions and the Web app to Azure on push to `main`; see [deployment/README.md](deployment/README.md).

## Credits

Not affiliated with any of the sites below. The app links to releases listed on nyaa; it hosts no media.

| Source | Used for |
|---|---|
| [AnimeSchedule](https://animeschedule.net/) | Season library: titles, synopses, cover art, broadcast times, streaming links |
| [nyaa](https://nyaa.si/) | Release RSS; the magnet, torrent and release-page links on the releases page |
| [SubsPlease](https://subsplease.org/) | Release schedule that drives automatic bindings, and many of the releases themselves |
| Release groups | Every group whose releases are bound and listed |
| [Vecteezy](https://www.vecteezy.com/) | 404 illustration |
| [Recraft](https://www.recraft.ai/) | Season illustrations |
| [CDNFonts](https://www.cdnfonts.com/) | Prettier Script (logo) and SF Mono (body) fonts |
| [Heroicons](https://heroicons.com/) (MIT), [Lucide](https://lucide.dev/) (ISC) | Inline SVG icons |

| Library / platform | Link |
|---|---|
| .NET, ASP.NET Core Blazor, SignalR | [dotnet.microsoft.com](https://dotnet.microsoft.com/) |
| Aspire | [aspire.dev](https://aspire.dev) |
| Azure Functions, Storage, SignalR Service, Application Insights | [azure.microsoft.com](https://azure.microsoft.com/) |
| htmx | [htmx.org](https://htmx.org/) |
| hyperscript | [hyperscript.org](https://hyperscript.org/) |
| Tailwind CSS | [tailwindcss.com](https://tailwindcss.com/) |
| daisyUI | [daisyui.com](https://daisyui.com/) |
| ApexCharts | [apexcharts.com](https://apexcharts.com/) |
| OpenTelemetry | [opentelemetry.io](https://opentelemetry.io/) |

## AI assistance

This project is built with AI assistance. A large share of the recent code, tests and documentation was written with [Claude Code](https://claude.com/claude-code), Anthropic's agentic coding tool, working under the maintainer's direction; the maintainer reviews, verifies and commits every change.
