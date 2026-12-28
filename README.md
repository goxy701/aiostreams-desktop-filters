# AIOStreams Desktop Filters 0.2.1

Unofficial Windows community preview. One executable, no Node.js installation or JavaScript launcher. Windows 10/11 with .NET Framework 4.8 and Task Scheduler. Run as your normal Windows user. This preview is unsigned. Review the source or build it yourself if you prefer.

## Getting started

1. Run **DesktopFilters.exe**. If Desktop is already running, close it before setup.
2. If Desktop is missing, **A** downloads the official Windows x64 portable build 0.33.0 from the project’s GitHub release. The installer checks its SHA-256 before extraction, refuses an existing folder and adds a Start menu shortcut. **D** opens [official downloads](https://aiostreams.org/download/). The patch targets `%LOCALAPPDATA%\Programs\AIOStreams Desktop\current\web`. Stop if you already use a different installation elsewhere.
3. **Already have a profile?** Press **Enter** to install just the filters. This step works offline. Open Desktop normally.
4. **Starting fresh?** Select **B**, read the online setup details and type **CREATE** if you agree. Press **V** in private to see your AIOStreams login. Select **O** to open Desktop, select the profile and enter its password. Reopen the installer and use **P → V** to retrieve both sets of login details. Save them in a password manager.
5. **Torrent versions are off by default.** If you accept the IP exposure and uploads involved, go to **Settings → Player → Streaming on this device → Play torrent versions** in Desktop. The installer leaves that choice to you. The starter uses a P2P-only source, so leaving this off can leave you with no playable versions.

Version 0.2.1 uses TMDB for series search. On the test host the previous TVDB search returned empty lists. Existing profiles are never edited. For a profile created with 0.2.0, change the series search provider to TMDB in that profile's AIOMetadata search settings and save. Previous searches may stay cached temporarily.

## What the optional Movies & TV setup includes

- Torrentio (P2P), AIOMetadata Discovery and OpenSubtitles. P2P playback can expose your IP to peers. Use only content you are authorized to access.
- 4K, 1080p and 720p, descending by resolution then seeders. Excludes CAM, SCR, TS, TC, unknown quality and 3D. The requested limit is 300. The host may apply its own limits.
- 53 catalog rows rebuilt from a reference setup, including trending, top rated, genres, year, language, Netflix, Prime Video, Disney+, Apple TV+ and HBO Max. Uses US availability and English metadata. Results vary by provider and date. No subscription or access to paid services is included.

**Privacy.** B installs the local filters first. Only CREATE requests new hosted configurations from aiometadata.stremio.ru and aiostreams-nightly.fortheweak.cloud. Each service receives its configuration and a unique generated password. AIOStreams receives the new metadata manifest URL. Each host sees the connecting IP. This installer never imports the author's account, tokens, passwords, watch history or service keys. The included starter.json is a recipe for this installer, not an AIOStreams template import.

The login backup is encrypted for the current Windows user using Windows Data Protection at `%LOCALAPPDATA%\AIOStreams Desktop Starter\profile.dat`. Never share that file, sign-in links or screenshots of **P → V**. **P → O** reconnects. If only metadata creation succeeded, **B** resumes using that saved configuration. A lost server response can leave an orphaned configuration. **P → F** forgets local credentials only. Keep backups first. Manage hosted profiles separately on their respective services.

## Using the filters

In Discover or a collection grid, select a year, minimum rating and order. Ratings use IMDb when present, otherwise the community score. Stock Jellyfin Discover keeps its native controls. Filtered results are deduplicated. **Partial** means more pages are available. Filtering scans roughly 300 titles automatically. **Load more** requests about 1,000 additional titles in page increments. **Pause**, **Retry page** and **Reset** control loading. Results may reorder as pages arrive.

## Updates and removal

A limited Windows task called **AIOStreams Desktop Filters - <username>** checks local files once a minute while you are signed in. It runs `DesktopFilters.exe repair` from `%LOCALAPPDATA%\Programs\AIOStreams Desktop Filters`. It never makes network requests. The installer also verifies the task after registration. Upgrading from 0.1 replaces the earlier task and removes the helper's private Node copy. System Node installations are untouched.

The helper checks the layout of both catalog components, builds a separate script and switches the script reference in index.html. Desktop's original script stays intact. Allow a minute after a Desktop update, then reopen Desktop if it launched before repair finished. Incompatible layouts are skipped. This tool does not update itself.

- **S** shows the last status change, task result and current patch check. A result of 0 means success.
- **R** disables automatic repair and restores the stock script. Reopen Desktop. The portable app, local login backup and hosted accounts are kept. If Desktop will not open, run R from the downloaded executable. If original files are missing, use the official Desktop installer to repair them.
- To report a problem include the Desktop build, Windows version and short error text with personal paths removed. Do not post full logs or credentials.

## Rebuild and test

Run `build.cmd` from the extracted source. It uses the Windows .NET Framework C# compiler. No external packages are required. For CLI use, the executable accepts install, status and remove. Online setup is available only through the interactive menu.

Run `build.cmd test` and `Tests.exe` on a reference system to test temporary copies, simulated hosted setup and recovery. Append `preflight` for public read-only host checks and a second argument pointing to the official 0.33.0 Windows x64 ZIP for extraction tests. Optional developer tests with `node test.cjs` check JavaScript syntax and mock both grids. Node is never used by the installer or scheduled repair.

Reference builds tested at file level: 0.32.2-nightly.202612252150 and 0.33.0 x64. The 0.2.1 release also passed a separate live test with fresh hosted profiles, encrypted login recovery, Desktop API login, movie and TV searches, seasons, episodes, pagination, filters, version ordering and subtitle listings. The actual Desktop window, interactive sign-in handoff and media playback have not been tested.
