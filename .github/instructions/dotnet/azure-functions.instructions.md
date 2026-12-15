---
applyTo: "api/**,batch/**,weather-forecast/**"
---

# C# Azure Functions Instructions (api, batch, weather-forecast)

## Runtimes & Tooling

- **Target framework:** `net11.0` for all projects
- **Azure Functions:** isolated worker model, v4, project SDK `<Project Sdk="Azure.Functions.Sdk">` (version pinned in root `global.json` `msbuild-sdks`; it sets `OutputType` and `AzureFunctionsVersion`, so do not add them or `Microsoft.Azure.Functions.Worker.Sdk`)
- **.NET SDK required:** 11.0.x (root `global.json`)
- **C# language version:** 15.0
- **Package versions:** central, in root `Directory.Packages.props` (no `Version` on `<PackageReference>`)
- **Nullable reference types:** enabled — always handle nullability correctly
- `batch/` has **`TreatWarningsAsErrors=true`** — every compiler warning is a build failure

## Project Structure

```
api/
├── api.csproj          # Project file; references ../weather-forecast/src/
├── api.slnx
├── host.json           # Azure Functions host config
├── local.settings.json # Local only — NEVER commit; gitignored
└── src/                # Function trigger classes

batch/
├── batch.slnx
├── src/
│   ├── batch.csproj        # References ../../weather-forecast/src/
│   ├── host.json
│   ├── local.settings.json # NEVER commit
│   ├── dkim_private.pem    # Placeholder only; real key injected by CI
│   ├── Program.cs          # DI/host setup
│   ├── LocationLoop2.cs    # Timer trigger: loops over subscriber locations
│   ├── NotifyAtLocation2.cs
│   ├── SendNotification2.cs
│   ├── Health.cs           # Health-check HTTP trigger
│   ├── Models/
│   └── Services/
└── tests/                  # xUnit test project (batch.Tests)


weather-forecast/
├── src/
│   ├── weather-forecast.csproj        # Shared library; no Azure Functions dependency
│   ├── Forecast.cs
│   ├── WeatherForecastService.cs      # What the apps call: adjustment and threshold of the location
│   ├── IWeatherForecastProvider.cs    # One implementation per weather API
│   ├── ServiceCollectionExtensions.cs # AddWeatherForecast(): each app adds its resilience to the returned builder
│   └── OpenMeteo/                     # Open-Meteo provider
└── tests/                             # xUnit test project (weather-forecast.Tests)
```

## Build Commands

Always build from the solution to ensure the shared `weather-forecast` library is included:

```bash
# api
dotnet restore api/api.slnx
dotnet build api/api.slnx --configuration Release

# batch
dotnet restore batch/batch.slnx
dotnet build batch/batch.slnx --configuration Release
# batch: fix ALL warnings — TreatWarningsAsErrors=true

# weather-forecast (built transitively via api.slnx / batch.slnx)
# If editing standalone:
dotnet build weather-forecast/src/weather-forecast.csproj
dotnet test weather-forecast/tests
```

## Dependencies & Conventions

- `api`, `batch` and `mobile-api` reference `weather-forecast` via `<ProjectReference>` — changes to `weather-forecast` affect all three
- `MailKit` is used for email sending in `batch` and `admin`
- `Polly.Core` is used for resilience/retry in `batch`; `Microsoft.Extensions.Http.Resilience` (built on Polly) for the weather API client of each app
- Dependency injection is configured in `batch/src/Program.cs`
- `local.settings.json` holds connection strings for local dev (Azure Tables via Azurite) — never commit
- `dkim_private.pem` in `batch/src/` is a placeholder; the real DKIM key is downloaded by the CI secure-file task
- Always use `async`/`await` properly; avoid blocking `.Result` or `.Wait()`
- Follow existing patterns: functions are in root or `Services/` directory, models in `Models/`
