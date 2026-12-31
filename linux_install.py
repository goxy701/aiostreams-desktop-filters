"""Install the unofficial Linux port of AIOStreams Desktop Filters.

Unpacks the official AIOStreams Desktop 0.33.0 Linux AppImage next to this
repository, adds application menu launchers and enables the Discover filters.
No account state is created or changed.
"""
import hashlib
import os
import platform
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path

from linux_patch import ROOT, apply

OUT = ROOT.parent
DESKTOP = OUT / 'Desktop'
APPS = Path.home() / '.local/share/applications'
URL = ('https://github.com/Viren070/AIOStreams/releases/download/desktop-v0.33.0/'
       'aiostreams-desktop-linux-x64.AppImage')
DIGEST = '151607926dd7da590461f922fdd4cf3100f1d60125b6efc67298cfdb3b9a13e5'
USER_AGENT = 'AIOStreamsDesktopFilters/0.3'


def ensure_link(link, target):
    if link.is_symlink():
        if link.resolve() == (link.parent / target).resolve():
            return
        link.unlink()
    elif link.exists():
        raise SystemExit(f'Unexpected existing file or folder: {link}')
    link.symlink_to(target)


def download_desktop():
    if (DESKTOP / 'bin/aiostreams-desktop').exists() and (DESKTOP / 'share/aiostreams-desktop/web/index.html').exists():
        return
    if DESKTOP.exists():
        raise SystemExit(f'{DESKTOP} is incomplete. Move it away and run the installer again.')
    if platform.machine() not in ('x86_64', 'AMD64'):
        raise SystemExit('The Linux installer currently supports x86_64 only.')
    print('Downloading AIOStreams Desktop 0.33.0 from GitHub…')
    with tempfile.TemporaryDirectory(prefix='aiostreams-desktop-') as name:
        temp = Path(name)
        image = temp / 'Desktop.AppImage'
        request = urllib.request.Request(URL, headers={'User-Agent': USER_AGENT})
        digest = hashlib.sha256()
        with urllib.request.urlopen(request, timeout=120) as response, open(image, 'wb') as target:
            while True:
                chunk = response.read(1024 * 1024)
                if not chunk:
                    break
                digest.update(chunk)
                target.write(chunk)
        if digest.hexdigest() != DIGEST:
            raise SystemExit('Download verification failed. Nothing was installed.')
        image.chmod(0o755)
        print('Extracting AIOStreams Desktop…')
        result = subprocess.run([str(image), '--appimage-extract'], cwd=temp,
                                stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
        extracted = temp / 'squashfs-root'
        if result.returncode != 0 or not (extracted / 'bin/aiostreams-desktop').exists():
            raise SystemExit('Desktop extraction failed: ' + (result.stderr.strip() or 'incomplete archive'))
        shutil.move(str(extracted), str(DESKTOP))


def ensure_desktop_links():
    ensure_link(DESKTOP / 'bin/web', Path('../share/aiostreams-desktop/web'))
    ensure_link(DESKTOP / 'bin/libmpv.so.2', Path('../lib/aiostreams-desktop/libmpv.so.2'))


def write_script(path, body):
    temp = path.with_suffix('.tmp-' + str(os.getpid()))
    temp.write_text(body)
    temp.chmod(0o755)
    temp.replace(path)


def exec_quote(value):
    return '"' + str(value).replace('\\', '\\\\').replace('"', '\\"').replace('`', '\\`').replace('$', '\\$') + '"'


def install_launchers():
    repo = ROOT.name
    write_script(OUT / 'AIOStreams', f'''#!/bin/sh
set -eu
cd "$(dirname "$(readlink -f "$0")")"
exec /usr/bin/python3 -B "{repo}/linux_app.py" "$@"
''')
    write_script(OUT / 'AIOStreams-Setup', f'''#!/bin/sh
set -eu
cd "$(dirname "$(readlink -f "$0")")"
exec /usr/bin/python3 -B "{repo}/linux_setup.py" "$@"
''')
    APPS.mkdir(parents=True, exist_ok=True)
    icon = DESKTOP / 'icon.png'
    entries = {
        'io.github.viren070.aiostreams.desktop': f'''[Desktop Entry]
Type=Application
Name=AIOStreams Desktop Filters
Comment=Browse AIOStreams with Discover filters
Exec={exec_quote(OUT / 'AIOStreams')} %u
Icon={icon}
Terminal=false
Categories=AudioVideo;Player;
StartupWMClass=io.github.viren070.aiostreams
MimeType=x-scheme-handler/aiostreams;
Keywords=Movies;TV;AIOStreams;Discover;
''',
        'io.github.viren070.aiostreams.setup.desktop': f'''[Desktop Entry]
Type=Application
Name=AIOStreams Setup
Comment=Movies & TV profile, sign-in details, streaming providers and filters
Exec={exec_quote(OUT / 'AIOStreams-Setup')}
Icon={icon}
Terminal=false
Categories=AudioVideo;Player;
StartupWMClass=io.github.viren070.aiostreams.setup
Keywords=Movies;TV;AIOStreams;Torrentio;Discover;Filters;
''',
    }
    for name, text in entries.items():
        (APPS / name).write_text(text)
    for command in (['update-desktop-database', str(APPS)],
                    ['xdg-mime', 'default', 'io.github.viren070.aiostreams.desktop', 'x-scheme-handler/aiostreams']):
        try:
            subprocess.run(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=20)
        except (OSError, subprocess.SubprocessError):
            pass


def check_setup_dependencies():
    try:
        import gi
        gi.require_version('Gtk', '4.0')
        gi.require_version('Adw', '1')
        from gi.repository import Adw, Gtk  # noqa: F401
        return
    except Exception:
        pass
    print('Note: the AIOStreams Setup window needs PyGObject, GTK 4 and libadwaita.')
    print('      On Fedora: sudo dnf install python3-gobject gtk4 libadwaita')


def main():
    download_desktop()
    ensure_desktop_links()
    install_launchers()
    disabled = ROOT / 'filters-disabled'
    if disabled.exists():
        disabled.unlink()
    apply()
    check_setup_dependencies()
    print('Done. Open "AIOStreams Desktop Filters" or "AIOStreams Setup" from the applications menu.')
    print('Workspace:', OUT)


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError) as error:
        sys.exit(f'Install failed: {error}')
