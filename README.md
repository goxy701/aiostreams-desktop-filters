# AIOStreams Desktop Filters

[Download v0.3.4 beta for Windows](https://github.com/goxy701/aiostreams-desktop-filters/releases/download/v0.3.4/DesktopFilters-Setup-v0.3.4.exe) - [Source and checksums](https://github.com/goxy701/aiostreams-desktop-filters/releases/tag/v0.3.4)

Close Desktop, run the unsigned installer and choose **Filters only** to keep your profile. Windows 10 or 11. No Node.js required.

## Linux

Unofficial Linux port for x86_64 using the official AIOStreams Desktop 0.33.0 AppImage web bundle. Python 3 with PyGObject, GTK 4 and libadwaita provides the setup window (Fedora: `sudo dnf install python3-gobject gtk4 libadwaita`).

```sh
git clone https://github.com/goxy701/aiostreams-desktop-filters.git
cd aiostreams-desktop-filters
python3 linux_install.py
```

The installer downloads and verifies the official Desktop AppImage if it is not already unpacked next to the repository, adds **AIOStreams Desktop Filters** and **AIOStreams Setup** to the applications menu, and enables the Discover filters. Filters are reapplied on launch so compatible Desktop updates keep working.

**AIOStreams Setup** manages the optional Movies & TV profile: Torrentio, OpenSubtitles, AIOMetadata and 25 streaming-service catalogs. It shows sign-in details, creates a new online profile or imports the profile already signed in to Desktop, toggles **Play torrent versions**, and can repair or disable the filters. It reuses the same account APIs and generated logins as the Windows starter setup.

Linux logins are saved in `~/.local/share/AIOStreams Desktop Starter/profile.json`, readable only by your Linux user. P2P playback shares your IP and uploads to peers.

## Discover

On supported profiles, **All Movies** and **All TV Shows** combine 25 US services and remove duplicates by IMDb or TMDB ID. Filter by genre, service, year, decade or IMDb score. **More filters** adds exclusions, country, age rating, runtime, votes and access type.

Each search returns up to 1,999 results. Oldest and Z-A sort loaded titles only.

## Privacy

A Windows task restores filters after compatible updates. On Linux the launcher reapplies them each time Desktop starts. The helper listens locally at `127.0.0.1:47691`. JustWatch receives catalog and poster requests without account credentials.

Optional **Movies & TV** setup creates accounts on `aiometadata.stremio.ru` and `aiostreams-nightly.fortheweak.cloud`. Both see your IP. Windows encrypts saved logins and keeps them after uninstall; Linux stores them in a private user-only file. P2P playback shares your IP and uploads to peers.

Build with `build.cmd`. [Report bugs](https://github.com/goxy701/aiostreams-desktop-filters/issues) without credentials or profile links.
