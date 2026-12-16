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

- Always keep `<ExcludeAssets>runtime</ExcludeAssets>` on `Jellyfin.Controller` and `Jellyfin.Model`.
- `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` are enabled, so every public type and member needs XML documentation comments.

## Companion Plugin Integration Conventions

### File Transformation (non-destructive web UI injection)
- Integrates with `IAmParadox27/jellyfin-plugin-file-transformation` (v3+ for Jellyfin 12) at runtime via reflection over `AssemblyLoadContext.All` (never edit Jellyfin web files on disk).
- Locate assembly containing `.FileTransformation` and invoke `Jellyfin.Plugin.FileTransformation.PluginInterface.RegisterTransformation(JObject payload)` (and `RemoveTransformation(Guid id)` on cleanup/reload).
- Treat the reflection boundary as optional and fail open: log an actionable warning if File Transformation is missing or incompatible, without preventing Jellyfin from starting.
- Make every HTML/JS transformation idempotent (skip if already injected or if expected markers are missing).
- If also integrating with `IAmParadox27/jellyfin-plugin-pages` (v3+), register/remove user-facing sidebar pages via `PluginInterface.RegisterPage` / `PluginInterface.RemovePage`.

### Jellyfin 12 Web Client Rules
- Use `ApiClient.getUrl(...)` for plugin API routes and base-URL-safe relative paths for injected assets.
- Use `Authorization: MediaBrowser Token=...` for authenticated browser requests (Jellyfin 12 disables legacy `X-Emby-Token` / `api_key` query auth by default).
- Use `#/` routes rather than deprecated `#!/` routes.

### Playback Reporting History Dependency
- `jellyfin-plugin-playbackreporting` stores playback history in SQLite at `{IApplicationPaths.DataPath}/playback_reporting.db`.
- Main table: `PlaybackActivity` with columns `DateCreated`, `UserId`, `ItemId`, `ItemType`, `ItemName`, `PlaybackMethod`, `ClientName`, `DeviceName`, `PlayDuration`.
- Open `playback_reporting.db` in **read-only** mode so JellyFeed never locks or mutates Playback Reporting's database, and handle missing DB/table gracefully with a clear status message when Playback Reporting is not installed or has no records yet.
- Respect user privacy / visibility configuration (e.g., filtering excluded users, libraries, or minimum play duration before exposing items in the social feed).
