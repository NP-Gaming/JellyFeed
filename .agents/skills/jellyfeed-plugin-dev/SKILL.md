---
name: jellyfeed-plugin-dev
description: Build, verify, and develop the JellyFeed Jellyfin 12 (.NET 10) plugin using File Transformation and Playback Reporting history.
---
# JellyFeed Plugin Development

## Project Overview

- **Plugin Name**: `JellyFeed`
- **Assembly / Root Namespace**: `Jellyfin.Plugin.JellyFeed`
- **Plugin GUID**: `6467207c-ec5a-4382-9ac7-6d3cc1843ed4`
- **Target Runtime**: `.NET 10` (`net10.0`)
- **Target Jellyfin ABI**: `12.0.0.0` (`Jellyfin.Controller` `12.0.0`, `Jellyfin.Model` `12.0.0`)
- **Metadata**: Keep `build.yaml`, `Jellyfin.Plugin.JellyFeed/Jellyfin.Plugin.JellyFeed.csproj`, `Plugin.cs`, and `Configuration/configPage.html` synchronized (GUID, name, `targetAbi`, `framework`, artifact DLL name).

## Build & Verification Commands

Run all commands from the repository root:

```bash
# Restore NuGet dependencies
dotnet restore Jellyfin.Plugin.JellyFeed.slnx

# Debug build (warnings are treated as errors; StyleCop, SerilogAnalyzer, and MultithreadingAnalyzer are active)
dotnet build Jellyfin.Plugin.JellyFeed.slnx --no-restore

# Release publish (check publish output only bundles JellyFeed + intentional runtime deps, never Jellyfin host DLLs)
dotnet publish Jellyfin.Plugin.JellyFeed.slnx --no-restore --configuration Release
```

- Always keep `<ExcludeAssets>runtime</ExcludeAssets>` on `Jellyfin.Controller`, `Jellyfin.Model`, and `Microsoft.Data.Sqlite.Core`.
- Keep `Microsoft.Data.Sqlite.Core` pinned at `10.0.0` (not newer `10.0.x` patches) so `.NET` rolls forward cleanly to whichever `Microsoft.Data.Sqlite` `10.0.x` version the user's Jellyfin 12 server ships.
- `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` are enabled, so every public type and member needs XML documentation comments.

## Companion Plugin Integration Conventions

### Plugin Pages (user-facing navigation & page container)
- Integrates with `IAmParadox27/jellyfin-plugin-pages` (v3+ for Jellyfin 12, which uses File Transformation under the hood — never edit Jellyfin web files on disk).
- Registers `Jellyfin.Plugin.JellyFeed` pointing to `/JellyFeed/Page` via reflection over `AssemblyLoadContext.All` -> `Jellyfin.Plugin.PluginPages.PluginInterface.RegisterPage(JObject)` (removing first via `RemovePage(string)` so label updates take effect cleanly).
- Construct the `JObject` using `RegisterPage`'s own parameter type's `Parse(string)` method to avoid `Newtonsoft.Json` `AssemblyLoadContext` mismatches.
- Provide `IsEnabledAssembly`, short class name `IsEnabledClass` (`PluginPagesIntegration`), and `IsEnabledMethod` (`IsPageEnabled(string? pageId)`).
- Treat the reflection boundary as optional and fail open: log an actionable warning if Plugin Pages is missing or incompatible, without preventing Jellyfin from starting.

### Jellyfin 12 Web Client Rules
- Use `ApiClient.getUrl(...)` for plugin API routes and base-URL-safe relative paths for injected assets.
- Use `Authorization: MediaBrowser Token=...` for authenticated browser requests (Jellyfin 12 disables legacy `X-Emby-Token` / `api_key` query auth by default).
- Use `#/` routes rather than deprecated `#!/` routes.

### Playback Reporting History Dependency
- `jellyfin-plugin-playbackreporting` stores playback history in SQLite at `{IApplicationPaths.DataPath}/playback_reporting.db`.
- Main table: `PlaybackActivity` with columns `DateCreated`, `UserId`, `ItemId`, `ItemType`, `ItemName`, `PlaybackMethod`, `ClientName`, `DeviceName`, `PlayDuration`.
- Open `playback_reporting.db` in **read-only** mode so JellyFeed never locks or mutates Playback Reporting's database, and handle missing DB/table gracefully with a clear status message when Playback Reporting is not installed or has no records yet.
- Respect user privacy / visibility configuration (e.g., filtering excluded users, libraries, or minimum play duration before exposing items in the social feed).
