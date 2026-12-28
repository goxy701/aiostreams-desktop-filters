# AIOStreams Desktop Filters

Filter movies and TV by year and rating. Sort by rating, release year or title in Discover and collections. Results cover loaded titles. **Load more** expands the list.

[Download v0.2.1 beta](https://github.com/goxy701/aiostreams-desktop-filters/releases/download/v0.2.1/DesktopFilters-v0.2.1.exe) - [Source and checksums](https://github.com/goxy701/aiostreams-desktop-filters/releases/tag/v0.2.1)

Unofficial, unsigned Windows 10/11 app. Requires .NET Framework 4.8 and Task Scheduler. No Node.js or admin access needed.

## Install

Close Desktop. Run the installer as your usual Windows user.

- **Enter** - Install offline and keep your profile.
- **A** - If Desktop is missing, download the [official Windows x64 portable app](https://github.com/Viren070/AIOStreams/releases/tag/desktop-v0.33.0). The installer checks the file hash before extraction.
- **B** - Install filters and offer a new Movies & TV profile.
- **S** - Check status.
- **R** - Remove the patch and scheduled task. Desktop and your accounts stay in place.

Reopen Desktop. The installer expects `%LOCALAPPDATA%\Programs\AIOStreams Desktop`.

## Optional profile

Type **CREATE** to set up AIOMetadata, OpenSubtitles and Torrentio with 53 US catalog rows. **V** shows your login. **O** opens Desktop. Select your profile and enter the password.

The starter uses P2P only. Playback exposes your IP to peers and uploads data. To opt in, open **Settings - Player - Streaming on this device - Play torrent versions**.

## What changes

- The patch points Desktop's startup page at a modified copy of its script. It keeps the original.
- A Windows task checks local files every minute while you're signed in. It reapplies compatible patches offline. Reopen Desktop after updates. Unsupported builds stay unchanged.
- **CREATE** sends new settings and separate generated passwords to `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud`. AIOStreams receives the metadata link. Both hosts see your IP.
- Windows encrypts the login backup for your user under `%LOCALAPPDATA%\AIOStreams Desktop Starter\profile.dat`. Choose **P - V** to view it or **P - F** to forget it. Deleting the backup leaves the online accounts intact.

## Verify or build

Compare `Get-FileHash .\DesktopFilters-v0.2.1.exe` in PowerShell with the release checksum. To build from source, run `build.cmd`. Run `build.cmd test` and `Tests.exe` for local tests.

Tested on files from Desktop 0.33.0 and a 0.32.2 nightly. Fresh accounts passed API login, catalog, search, sorting and subtitle checks. Interactive sign-in and playback remain untested.

[Report a bug](https://github.com/goxy701/aiostreams-desktop-filters/issues) with your Windows and Desktop versions. Leave out credentials, profile links and logs.
