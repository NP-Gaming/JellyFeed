<p align="center">
  <img src="assets/logo.png" alt="JellyFeed Logo" width="480" />
</p>

<h1 align="center">JellyFeed</h1>

<p align="center">
  A social video activity feed plugin for <strong>Jellyfin 12</strong> (<code>.NET 10</code>) so users on your server can see what others have been watching and get inspired.
</p>

> **AI-Assisted Project Notice:** This plugin was mostly created with AI assistance (architecture, C# backend, frontend UI, tests, and release automation), guided and live-tested on a real Jellyfin 12 server. While it is covered by automated tests and strict `.NET` analyzers, please review settings for your server and feel free to open issues or PRs if you spot edge cases or want improvements!

---

## Preview

<p align="center">
  <img src="assets/preview.png" alt="JellyFeed UI Preview (geometric placeholders)" width="820" />
</p>

*Rendered directly from JellyFeed's web UI using geometric placeholder artwork and sample users.*

---

## Features

- **Semi-private calendar-day delay** — By default, only shows activity watched **before today (midnight)** so nobody is watched in real time. Configurable in plugin settings (`0` to include today, `1` for before today, or `2+` calendar days).
- **Past Week & Earlier This Month sections** — Two non-overlapping rolling sections (**Yesterday – 7 days ago** and **8–30 days ago**), each cleanly split into **Movies** and **TV Shows** subsections.
- **Spoiler-free Series cards & smart deduplication** — TV episodes are resolved to their parent **Series** with no episode numbers shown. If someone has been watching a show over several weeks, it appears once in **Past Week**. If multiple users watch the same Movie or Series, they are combined onto a single card with stacked initials badges.
- **Percentage-of-runtime threshold** — Filters out accidental short clicks using a configurable percentage of each movie or episode's total runtime (default **10%**), summing paused/resumed sessions cleanly.
- **Standalone web page + optional in-app menu** — Works out of the box at **`https://<your-jellyfin>/JellyFeed/Web`** (reuses your existing Jellyfin Web login automatically on the same origin, with a built-in Jellyfin sign-in form fallback and zero extra UI plugins required!). If **Plugin Pages** + **File Transformation** are also installed, JellyFeed automatically registers an in-app navigation entry as well.
- **Discovery filters & strict permissions** — Filter by video type (**All Videos / Movies / TV Shows**) and **Hide what I watched** (hides only fully watched items). Every title is checked with Jellyfin's `BaseItem.IsVisible` so users never see items from libraries they don't have access to.
- **Admin controls** — Choose specific video libraries and users to include, toggle whether user attribution is shown (when disabled, user identities are completely stripped from API responses), and view live integration status right in Dashboard settings.

---

## Prerequisites

### Required
1. **Jellyfin Server 12.x** (`.NET 10`)
2. **[Playback Reporting](https://github.com/jellyfin/jellyfin-plugin-playbackreporting)** (`v19+` for Jellyfin 12, available in the official Jellyfin plugin catalog)

> JellyFeed opens `playback_reporting.db` in **read-only** mode and never writes to or locks Playback Reporting's database.

### Optional (only if you want an in-app sidebar entry without editing `config.json`)
- **[File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)** (`v3+`) + **[Plugin Pages](https://github.com/IAmParadox27/jellyfin-plugin-pages)** (`v3+`) from `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`
- *Alternatively*, you can link directly to `/JellyFeed/Web` in Jellyfin's built-in `config.json` `menuLinks` without installing any extra plugins:
  ```json
  "menuLinks": [
    { "name": "JellyFeed", "url": "/JellyFeed/Web", "icon": "dynamic_feed" }
  ]
  ```

---

## Installation

### Option 1: Install via Jellyfin Plugin Repository (Recommended)

1. In Jellyfin, open **Dashboard → Plugins → Manage Repositories** (or **Repositories** tab).
2. Click **`+`** to add a new repository:
   - **Repository Name:** `JellyFeed`
   - **Repository URL:**
     ```text
     https://raw.githubusercontent.com/NP-Gaming/JellyFeed/master/manifest.json
     ```
3. Click **Save**, open the **Catalog** tab, find **JellyFeed** under **General**, and click **Install**.
4. **Restart Jellyfin**, then open **`https://<your-jellyfin>/JellyFeed/Web`** (or hard-refresh Jellyfin Web if using optional Plugin Pages).
5. Open **Dashboard → Plugins → JellyFeed** to verify **Playback Reporting** shows `OK` and customize your libraries, users, and privacy preferences.

### Option 2: Manual Installation

1. Download the latest `JellyFeed_<version>.zip` from [GitHub Releases](https://github.com/NP-Gaming/JellyFeed/releases) (or `JellyFeed-dll` from the latest [CI workflow run](https://github.com/NP-Gaming/JellyFeed/actions/workflows/ci.yaml)).
2. Extract `Jellyfin.Plugin.JellyFeed.dll` into `{JellyfinDataDir}/plugins/JellyFeed/`.
3. Restart Jellyfin and hard-refresh the web client.

---

## Configuration

Open **Dashboard → Plugins → JellyFeed**:

| Setting | Default | Description |
| --- | --- | --- |
| **Privacy delay (calendar days)** | `1` | `1` = only activity watched before today (`00:00` server local time); `0` = include today; `2+` = older calendar days. |
| **Show which user watched what** | `Enabled` | Shows watcher initials chips on cards. When disabled, all user identities are stripped from the API response. |
| **Minimum watch duration (% of item runtime)** | `10` | Minimum percentage of a movie or episode's total runtime that must be watched (paused/resumed plays combine). |
| **Included Video Libraries** | `All` | Include all video libraries or pick specific libraries (always filtered by each viewer's own Jellyfin permissions). |
| **Included Users** | `All` | Include all users or select specific accounts that contribute to the feed. |
| **Enable JellyFeed page** | `Enabled` | Shows or hides the JellyFeed entry registered with Plugin Pages. |
| **Menu label** | `JellyFeed` | Display name shown in the navigation menu and page heading (updates immediately on save). |
| **Max cards per section** | `30` | Maximum cards returned per rolling time window (`1–200`). |

---

## Development & Building from Source

Requires the **.NET 10 SDK**.

```bash
# Restore and build (warnings are treated as errors)
dotnet restore Jellyfin.Plugin.JellyFeed.slnx
dotnet build Jellyfin.Plugin.JellyFeed.slnx --no-restore

# Run automated unit & SQLite tests
dotnet test Jellyfin.Plugin.JellyFeed.slnx --no-build

# Publish the single plugin DLL
dotnet publish Jellyfin.Plugin.JellyFeed/Jellyfin.Plugin.JellyFeed.csproj --no-restore --configuration Release
```

The compiled plugin DLL is output to `Jellyfin.Plugin.JellyFeed/bin/Release/net10.0/publish/Jellyfin.Plugin.JellyFeed.dll`.

### Publishing a New Release

Go to **GitHub → Actions → Release Plugin → Run workflow**, enter a 4-part version (e.g. `1.0.0.0`) and optional changelog, and run it. The workflow builds, tests, packages `JellyFeed_<version>.zip` with `meta.json`, computes the MD5 checksum, creates the GitHub Release, and updates `manifest.json` on `master` automatically.

---

## License

Licensed under the [GNU General Public License v3.0](LICENSE).
