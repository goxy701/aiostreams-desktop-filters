# AIOStreams Desktop Filters

Filter movies and shows by year or rating. Sort by title, rating or release year.

[Download v0.3.1 beta for Windows](https://github.com/goxy701/aiostreams-desktop-filters/releases/download/v0.3.1/DesktopFilters-Setup-v0.3.1.exe) - [Source and checksums](https://github.com/goxy701/aiostreams-desktop-filters/releases/tag/v0.3.1)

Unofficial, unsigned installer for Windows 10 and 11. No Node.js or admin rights needed.

Close Desktop and run the wizard. Choose **Filters only** to keep your setup. A Windows task watches for Desktop updates and restores filters as soon as the app folder changes. It checks again every minute.

## Local catalogs

Desktop fills missing services on the original Movies & TV preset using public AIOMetadata previews. Each added row shows up to 20 titles. Select a year for a fresh list. AIOMetadata and TMDB receive requests for titles and posters. No profile changes or login required.

## Optional Movies & TV profile

New profiles get movie and TV catalogs for 25 US streaming services. Existing profiles keep their catalogs.

Setup creates logins on `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud`. Both hosts see your IP. Windows encrypts the local login backup. Uninstalling keeps it.

Under **Saved profile**, set your Desktop and Start menu shortcuts to check filters before launch and open Movies & TV. You can restore the original shortcuts there.

Playback uses P2P, shares your IP and uploads to peers. To opt in, open **Settings - Player - Streaming on this device - Play torrent versions**.

Build with `build.cmd`. [Report a bug](https://github.com/goxy701/aiostreams-desktop-filters/issues) without credentials or profile links.
