# AIOStreams Desktop Filters

Filter movies and shows by year and rating. Sort by title, rating or release year.

[Download v0.3.0 beta for Windows](https://github.com/goxy701/aiostreams-desktop-filters/releases/download/v0.3.0/DesktopFilters-Setup-v0.3.0.exe) - [Source and checksums](https://github.com/goxy701/aiostreams-desktop-filters/releases/tag/v0.3.0)

Unofficial, unsigned installer for Windows 10 and 11. No Node.js or admin rights needed.

## Install

Close Desktop and run the wizard. Choose **Filters only** to keep your profile. Select **Next**, review the changes and select **Install**.

A Windows task checks local files every minute to restore filters after compatible updates. Manage filters from the Start menu or uninstall through Windows Settings.

## Optional Movies & TV profile

With your consent, setup creates separate logins on `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud`. Both hosts see your IP. Windows encrypts the local login backup. Uninstalling keeps it.

The profile uses P2P only. Playback shares your IP and uploads to peers. To opt in, open **Settings - Player - Streaming on this device - Play torrent versions**.

Build with `build.cmd`. [Report a bug](https://github.com/goxy701/aiostreams-desktop-filters/issues) without credentials or profile links.
