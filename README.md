# AIOStreams Desktop Filters 0.3.0 beta

Filter movies and TV by year and rating. Sort by rating, release year or title in Discover and collections. Results cover loaded titles. **Load more** expands the list.

Unofficial, unsigned Windows 10/11 installer. Requires .NET Framework 4.8 and Task Scheduler. No Node.js or admin access needed.

## Install

1. Close Desktop and open **DesktopFilters-Setup-v0.3.0.exe**.
2. Choose **Filters only** to keep your profile, or **Filters and Movies & TV** to set up a separate online profile.
3. Select **Next**, review the changes and select **Install**.
4. Select **Open AIOStreams Desktop** or **Finish**.

The wizard expects `%LOCALAPPDATA%\Programs\AIOStreams Desktop`. If Desktop is missing on an x64 PC, setup offers the [official portable app](https://github.com/Viren070/AIOStreams/releases/tag/desktop-v0.33.0) and checks its SHA-256 before extraction. Cancel if you use a portable copy elsewhere.

## Manage or uninstall

Open **AIOStreams Desktop Filters** in the Start menu. Choose **Setup** to repair or update. To remove the patch, choose **Uninstall filters** or use Windows Settings - Apps - Installed apps. Desktop and your online accounts stay in place.

The patch keeps the original Desktop script and loads a modified copy. A Windows task checks local files once a minute while you are signed in. It reapplies compatible patches offline and skips unfamiliar layouts. Reopen Desktop after updates.

## Optional Movies & TV setup

The starter includes AIOMetadata, OpenSubtitles, Torrentio and 53 US catalog rows. After installation, select **View sign-in details**. Open your profile in Desktop and enter the AIOStreams password.

- The starter uses P2P only. Playback exposes your IP and uploads to peers. To opt in, open **Settings - Player - Streaming on this device - Play torrent versions**.
- If you agree to online setup, `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud` receive settings and separate generated passwords. AIOStreams receives the metadata link. Both hosts see your IP.
- Windows encrypts your login backup at `%LOCALAPPDATA%\AIOStreams Desktop Starter\profile.dat`. Use **Saved profile** to view it or **Forget local logins** to delete it. Uninstalling keeps this backup.

## Verify or build

Compare `Get-FileHash .\DesktopFilters-Setup-v0.3.0.exe` in PowerShell with the supplied checksum. Run `build.cmd` to compile. Run `build.cmd test` and `Tests.exe` for layout and local tests on a reference Desktop build.

Tested on Desktop files from 0.33.0 and a 0.32.2 nightly. The wizard has had headless layout tests and isolated installation tests. Interactive sign-in and playback remain untested.

[Report a bug](https://github.com/goxy701/aiostreams-desktop-filters/issues) with your Windows and Desktop versions. Leave out credentials, profile links and logs.
