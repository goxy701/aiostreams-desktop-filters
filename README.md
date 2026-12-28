# AIOStreams Desktop Filters

Filter movies and shows by year or rating. Sort by title, rating or release year.

[Download v0.3.1 beta for Windows](https://github.com/goxy701/aiostreams-desktop-filters/releases/download/v0.3.1/DesktopFilters-Setup-v0.3.1.exe) - [Source and checksums](https://github.com/goxy701/aiostreams-desktop-filters/releases/tag/v0.3.1)

Unofficial, unsigned installer for Windows 10 and 11. No Node.js or admin rights needed.

Close Desktop and run the wizard. Choose **Filters only** to keep your setup. A Windows task watches for Desktop updates and restores filters as soon as the app folder changes. It checks again every minute.

## Local catalogs in the development build

In Discover, pick **All Movies** or **All TV Shows** to browse 25 US services together. Use **All services** to return from a provider. Matching IMDb or TMDB IDs appear once.

Choose a genre, service, year or decade and minimum IMDb score. **More filters** lets you exclude a genre or choose a production country, US age rating, runtime, minimum vote count and subscription or free access. These filters apply before paging on local rows. JustWatch returns up to 1,999 results per search. Narrow broad searches by year or rating. Oldest and Z-A sort loaded titles only.

The Windows helper listens on this PC at `127.0.0.1:47691`. It sends public catalog queries to JustWatch without account details. Posters load from JustWatch. Your original profile stays unchanged.

## Optional Movies & TV profile

New profiles get movie and TV catalogs for 25 US streaming services. Existing profiles keep their catalogs.

Setup creates logins on `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud`. Both hosts see your IP. Windows encrypts the local login backup. Uninstalling keeps it.

Under **Saved profile**, set your Desktop and Start menu shortcuts to check filters before launch and open Movies & TV. You can restore the original shortcuts there.

Playback uses P2P, shares your IP and uploads to peers. To opt in, open **Settings - Player - Streaming on this device - Play torrent versions**.

Build with `build.cmd`. [Report a bug](https://github.com/goxy701/aiostreams-desktop-filters/issues) without credentials or profile links.
