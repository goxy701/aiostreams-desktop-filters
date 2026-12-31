"""Linux equivalent of Starter.cs and the setup wizard: Movies & TV profile,
saved logins, streaming providers, P2P playback setting and filter controls."""
import base64
import copy
import html
import json
import os
import re
import sqlite3
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
import zipfile
from pathlib import Path

from linux_patch import ROOT, WEB, apply as apply_filters

OUT = ROOT.parent
DESKTOP = OUT / 'Desktop'
LAUNCHER = OUT / 'AIOStreams'
METADATA = 'https://aiometadata.stremio.ru'
STREAMS = 'https://aiostreams-nightly.fortheweak.cloud'
STORE_DIR = Path.home() / '.local/share/AIOStreams Desktop Starter'
STORE = STORE_DIR / 'profile.json'
APP_DATA = Path.home() / '.local/share/AIOStreams Desktop'
DISABLED = ROOT / 'filters-disabled'
USER_AGENT = 'AIOStreamsDesktopFilters/0.3'


def esc(value):
    return html.escape(str(value), quote=False)


def request(url, payload=None, timeout=30):
    headers = {'User-Agent': USER_AGENT, 'Accept': 'application/json'}
    data = None
    if payload is not None:
        data = json.dumps(payload).encode()
        headers['Content-Type'] = 'application/json'
    req = urllib.request.Request(url, data=data, headers=headers)
    host = urllib.parse.urlparse(url).hostname
    try:
        with urllib.request.urlopen(req, timeout=timeout) as response:
            if not 200 <= response.status < 300:
                raise ValueError(f'{host} returned {response.status}.')
            return json.loads(response.read(8 * 1024 * 1024))
    except urllib.error.HTTPError as error:
        raise ValueError(f'{host} returned {error.code}. Check connectivity and server availability.') from None
    except (urllib.error.URLError, TimeoutError, OSError):
        raise ValueError(f'Could not reach {host}. Check your internet connection and try again.') from None


def password():
    raw = base64.b64encode(os.urandom(24)).decode()
    return raw.replace('/', '_').replace('+', '-')


def parse_server(url):
    if not url:
        return None
    match = re.match(r'^(https://[^/]+)/jellyfin/([0-9a-fA-F-]{36})/([^/?#]+)/?$', str(url).strip())
    if not match:
        return None
    base, ident, token = match.groups()
    ident = str(uuid.UUID(ident))
    token = urllib.parse.unquote(token)
    quoted = urllib.parse.quote(token, safe='')
    return {
        'base': base, 'streamsId': ident, 'token': token,
        'serverUrl': f'{base}/jellyfin/{ident}/{quoted}',
        'manifestUrl': f'{base}/stremio/{ident}/{quoted}/manifest.json',
    }


def load_store():
    try:
        data = json.loads(STORE.read_text())
        return data if isinstance(data, dict) else {}
    except (OSError, ValueError):
        return {}


def save_store(profile):
    STORE_DIR.mkdir(parents=True, exist_ok=True)
    try:
        os.chmod(STORE_DIR, 0o700)
    except OSError:
        pass
    tmp = STORE.with_suffix('.tmp-' + str(os.getpid()))
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    try:
        with os.fdopen(fd, 'w') as handle:
            json.dump(profile, handle, indent=1)
        os.replace(tmp, STORE)
    finally:
        if tmp.exists():
            tmp.unlink()
    os.chmod(STORE, 0o600)


def forget_store():
    try:
        STORE.unlink()
    except FileNotFoundError:
        pass


def storage_db():
    base = APP_DATA / 'WebKit/data/storage'
    if not base.exists():
        return None
    hits = sorted(base.glob('*/*/LocalStorage/localstorage.sqlite3'))
    return hits[0] if hits else None


def read_key(db, key):
    if not db:
        return None
    try:
        with sqlite3.connect(f'file:{db}?mode=ro', uri=True, timeout=3) as conn:
            row = conn.execute('select value from ItemTable where key=?', (key,)).fetchone()
    except sqlite3.Error:
        return None
    if not row:
        return None
    value = row[0]
    if isinstance(value, bytes):
        value = value.decode('utf-16-le', 'replace')
    try:
        return json.loads(value)
    except (ValueError, TypeError):
        return value


def app_server():
    value = read_key(storage_db(), 'aiostreams-web-server')
    return value.strip() if isinstance(value, str) else None


def app_profile_name():
    db = storage_db()
    if not db:
        return None
    try:
        with sqlite3.connect(f'file:{db}?mode=ro', uri=True, timeout=3) as conn:
            rows = conn.execute("select value from ItemTable where key like 'aiostreams-web-saved-user:%'").fetchall()
    except sqlite3.Error:
        return None
    for (value,) in rows:
        if isinstance(value, bytes):
            value = value.decode('utf-16-le', 'replace')
        try:
            name = json.loads(value).get('Name')
            if name:
                return name
        except (ValueError, TypeError, AttributeError):
            pass
    return None


def p2p_enabled():
    value = read_key(storage_db(), 'aiostreams-web-p2p')
    return True if value is None else bool(value)


def set_p2p(enabled):
    db = storage_db()
    if not db:
        return False
    conn = sqlite3.connect(db, timeout=5)
    try:
        conn.execute(
            'INSERT INTO ItemTable(key,value) VALUES(?,?) '
            'ON CONFLICT(key) DO UPDATE SET value=excluded.value',
            ('aiostreams-web-p2p', ('true' if enabled else 'false').encode('utf-16-le')),
        )
        conn.commit()
    finally:
        conn.close()
    return True


def same_server(left, right):
    one, two = parse_server(left), parse_server(right)
    return bool(one and two and one['streamsId'] == two['streamsId'] and one['token'] == two['token'])


def app_running():
    binary = str(DESKTOP / 'bin/aiostreams-desktop')
    for entry in Path('/proc').iterdir():
        if not entry.name.isdigit():
            continue
        try:
            cmdline = (entry / 'cmdline').read_bytes().replace(b'\0', b' ').decode('utf-8', 'replace')
        except OSError:
            continue
        if binary in cmdline:
            return True
    return False


def desktop_link(profile):
    ident, token = profile.get('streamsId'), profile.get('token')
    if not ident or not token:
        return None
    base = profile.get('base') or STREAMS
    server = profile.get('serverUrl') or f"{base}/jellyfin/{ident}/{urllib.parse.quote(token, safe='')}"
    return 'aiostreams://server?url=' + urllib.parse.quote(server, safe='')


def launch(*args):
    subprocess.Popen(
        [str(LAUNCHER), *args], cwd=str(OUT), stdin=subprocess.DEVNULL,
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True,
    )


def open_profile(profile, p2p=None):
    if p2p is not None:
        set_p2p(p2p)
    link = desktop_link(profile)
    if not link:
        launch()
        return False
    if app_running() and same_server(app_server(), profile.get('serverUrl')):
        launch()
        return False
    launch(link)
    return True


def filters_active():
    if DISABLED.exists():
        return False
    try:
        return '.filters-' in (WEB / 'index.html').read_text()
    except OSError:
        return False


def enable_filters():
    try:
        DISABLED.unlink()
    except FileNotFoundError:
        pass
    apply_filters()


def disable_filters():
    DISABLED.write_text('disabled\n')
    apply_filters(remove=True)


def find_setup_text():
    roots = [Path.home() / 'Downloads', Path.home() / 'Documents']
    for root in roots:
        if not root.exists():
            continue
        patterns = ['*.zip', 'AIOStreams Desktop setup.txt', '*/Documents/AIOStreams Desktop setup.txt',
                    '*/*/Documents/AIOStreams Desktop setup.txt']
        for pattern in patterns:
            for path in root.glob(pattern):
                try:
                    if path.suffix.lower() == '.zip':
                        with zipfile.ZipFile(path) as archive:
                            for name in archive.namelist():
                                if name.endswith('AIOStreams Desktop setup.txt'):
                                    return archive.read(name).decode('utf-8', 'replace')
                    else:
                        return path.read_text(errors='replace')
                except (OSError, zipfile.BadZipFile, KeyError):
                    continue
    return None


def parse_setup_text(text):
    fields = {}
    match = re.search(r'Server address\s+(https://\S+)', text)
    if match:
        fields['serverUrl'] = match.group(1)
    match = re.search(r'Stremio manifest\s+(https://\S+)', text)
    if match:
        fields['manifestUrl'] = match.group(1)
    match = re.search(r'Desktop password\s+(\S+)', text)
    if match:
        fields['password'] = match.group(1)
    match = re.search(r'Configuration ID\s+([0-9a-fA-F-]{36})', text)
    if match:
        fields['streamsId'] = str(uuid.UUID(match.group(1)))
    return fields


def import_profile():
    """Recover a profile already signed in on this PC (and its setup.txt if present)."""
    text = find_setup_text()
    fields = parse_setup_text(text) if text else {}
    info = parse_server(app_server() or fields.get('serverUrl'))
    if not info:
        return {}
    manifest = fields.get('manifestUrl') if fields.get('streamsId') == info['streamsId'] else None
    return {
        'name': app_profile_name() or 'AIOStreams | Movies & TV',
        'streamsId': info['streamsId'],
        'streamsPassword': fields.get('password') or '',
        'token': info['token'],
        'serverUrl': info['serverUrl'],
        'manifestUrl': manifest or info['manifestUrl'],
        'metadataId': None,
        'metadataPassword': None,
        'imported': True,
    }


def preflight():
    status = request(STREAMS + '/api/v1/status')
    settings = status.get('data', {}).get('settings', {})
    if settings.get('protected') or not (settings.get('jellyfin') or {}).get('enabled'):
        raise ValueError('This AIOStreams instance does not currently support quick setup.')
    ids = {preset.get('ID') for preset in settings.get('presets', [])}
    if not {'torrentio', 'custom', 'opensubtitles'} <= ids:
        raise ValueError('The server no longer offers all three add-ons (Torrentio, AIOMetadata and OpenSubtitles).')
    metadata = request(METADATA + '/api/config')
    if not (metadata.get('hasBuiltInTmdb') and metadata.get('hasBuiltInTvdb')):
        raise ValueError('AIOMetadata is missing its built-in provider keys.')


def create_profile(progress):
    preflight()
    starter = json.loads((ROOT / 'starter.json').read_text())
    config = copy.deepcopy(starter['streams'])
    progress('Creating AIOMetadata account')
    meta_password = password()
    response = request(METADATA + '/api/config/save',
                       {'config': starter['metadata'], 'password': meta_password})
    metadata_id = str(uuid.UUID(str(response['userUUID'])))
    manifest = f'{METADATA}/stremio/{metadata_id}/manifest.json'
    progress('Waiting for AIOMetadata catalogs')
    for attempt in range(12):
        meta = request(manifest)
        if len(meta.get('catalogs', [])) >= len(starter['metadata']['catalogs']):
            break
        if attempt < 11:
            time.sleep(3)
    else:
        raise ValueError('Metadata catalogs are not ready. Try again later.')
    for preset in config.get('presets', []):
        if preset.get('instanceId') == 'discovery-metadata':
            preset.setdefault('options', {})['manifestUrl'] = manifest
    secret = password()
    progress('Creating AIOStreams profile with Torrentio and OpenSubtitles')
    data = request(STREAMS + '/api/v1/user', {'config': config, 'password': secret})['data']
    streams_id = str(uuid.UUID(str(data['uuid'])))
    token = data['encryptedPassword']
    quoted = urllib.parse.quote(token, safe='')
    server = f'{STREAMS}/jellyfin/{streams_id}/{quoted}'
    return {
        'name': config.get('addonName') or 'AIOStreams | Movies & TV',
        'streamsId': streams_id,
        'streamsPassword': secret,
        'token': token,
        'base': STREAMS,
        'serverUrl': server,
        'manifestUrl': f'{STREAMS}/stremio/{streams_id}/{quoted}/manifest.json',
        'metadataId': metadata_id,
        'metadataPassword': meta_password,
        'createdAt': time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime()),
    }


class SetupWindow:
    def __init__(self, app):
        import gi
        gi.require_version('Gtk', '4.0')
        gi.require_version('Adw', '1')
        from gi.repository import Adw, Gtk, GLib
        self.Adw, self.Gtk, self.GLib = Adw, Gtk, GLib
        self.app = app
        self.profile = load_store()
        if not self.profile:
            imported = import_profile()
            if imported:
                try:
                    save_store(imported)
                    self.profile = imported
                except OSError:
                    self.profile = imported
        self.busy = False
        self.status_text = ''
        self.status_label = None
        self.window = Adw.ApplicationWindow(application=app)
        self.window.set_title('AIOStreams Setup')
        self.window.set_default_size(680, 780)
        self.toast = Adw.ToastOverlay()
        self.window.set_content(self.toast)
        toolbar = Adw.ToolbarView()
        self.toast.set_child(toolbar)
        header = Adw.HeaderBar()
        header.set_title_widget(Adw.WindowTitle(title='AIOStreams Setup',
                                                subtitle='Filters, streaming providers and profile'))
        toolbar.add_top_bar(header)
        self.page = Adw.PreferencesPage()
        toolbar.set_content(self.page)
        self.groups = []
        self.refresh()
        self.window.present()

    def note(self, text):
        self.toast.add_toast(self.Adw.Toast(title=text, timeout=5))

    def alert(self, heading, body):
        dialog = self.Adw.MessageDialog(transient_for=self.window, heading=heading, body=body)
        dialog.add_response('close', 'Close')
        dialog.set_default_response('close')
        dialog.set_close_response('close')
        dialog.connect('response', lambda d, *_: d.destroy())
        dialog.present()

    def clear(self):
        for group in self.groups:
            self.page.remove(group)
        self.groups = []

    def group(self, title, description=None):
        group = self.Adw.PreferencesGroup(title=esc(title))
        if description:
            group.set_description(esc(description))
        self.page.add(group)
        self.groups.append(group)
        return group

    def row(self, group, title, subtitle=None, buttons=()):
        row = self.Adw.ActionRow()
        row.set_title(esc(title))
        if subtitle:
            row.set_subtitle(esc(subtitle))
        if hasattr(row, 'set_subtitle_lines'):
            row.set_subtitle_lines(0)
        for label, callback, style in buttons:
            button = self.Gtk.Button(label=label)
            button.set_valign(self.Gtk.Align.CENTER)
            if style == 'suggested':
                button.add_css_class('suggested-action')
            else:
                button.add_css_class('flat')
            button.connect('clicked', lambda _b, fn=callback: fn())
            row.add_suffix(button)
        group.add(row)
        return row

    def refresh(self):
        Adw, Gtk = self.Adw, self.Gtk
        self.clear()
        self.status_label = None
        if self.busy:
            group = self.group('Working')
            row = self.row(group, self.status_text or 'Please wait…')
            spinner = Gtk.Spinner()
            spinner.start()
            spinner.set_valign(Gtk.Align.CENTER)
            row.add_suffix(spinner)
            self.status_label = row

        profile = self.profile or {}
        has_profile = bool(profile.get('streamsId'))
        signed_in = has_profile and same_server(app_server(), profile.get('serverUrl'))

        group = self.group('Movies & TV profile',
                           'Torrentio, OpenSubtitles, AIOMetadata and 25 streaming-service catalogs.')
        if has_profile:
            status = 'Signed in on this PC' if signed_in else 'Saved on this PC — open it to sign in'
            self.row(group, profile.get('name') or 'AIOStreams | Movies & TV',
                     f"Configuration ID {profile['streamsId']}\n{status}",
                     [('Open profile', self.open_profile_clicked, 'suggested')])
            self.row(group, 'Sign-in details',
                     'Username, password, server address and Stremio manifest link.',
                     [('View', self.show_details, 'flat')])
            self.row(group, 'New profile',
                     'Create separate online accounts on AIOMetadata and AIOStreams. Existing accounts stay online.',
                     [('Create', self.create_clicked, 'flat')])
            self.row(group, 'Saved logins',
                     'Delete the login backup on this PC only. Online accounts are unchanged.',
                     [('Forget', self.forget_clicked, 'flat')])
            if not signed_in and app_server():
                self.row(group, 'Use the profile signed in to AIOStreams Desktop',
                         'Replace the saved backup with the server this app is currently signed in to.',
                         [('Import', self.import_clicked, 'flat')])
        else:
            self.row(group, 'No Movies & TV profile saved',
                     'Add Torrentio, OpenSubtitles and 25 streaming-service catalogs using a separate online profile.',
                     [('Create profile', self.create_clicked, 'suggested')])
            if app_server():
                self.row(group, 'Profile already signed in to AIOStreams Desktop',
                         'Import its server address and saved setup details into this setup window.',
                         [('Import', self.import_clicked, 'flat')])

        group = self.group('Discover filters',
                           'All Movies and All TV Shows combine 25 US streaming services and remove duplicate titles.')
        if filters_active():
            self.row(group, 'Filters are active',
                     'Applied automatically every time AIOStreams starts.',
                     [('Repair', self.repair_clicked, 'flat'), ('Disable', self.disable_clicked, 'flat')])
        else:
            self.row(group, 'Filters are off',
                     'Original AIOStreams catalogs are shown.',
                     [('Enable filters', self.enable_clicked, 'suggested')])

        group = self.group('Playback', 'Restart AIOStreams after changing this switch if the app is already open.')
        switch = Adw.SwitchRow()
        switch.set_title('Play torrent versions (P2P)')
        switch.set_subtitle('Required for Torrentio results. Shares your IP address and uploads to peers.')
        switch.set_active(p2p_enabled())
        switch.connect('notify::active', self.p2p_toggled)
        group.add(switch)
        self.p2p_switch = switch

        group = self.group('Quick actions', 'Passwords and access links are stored in a private file readable only by your Linux user.')
        self.row(group, 'Open AIOStreams Desktop',
                 'Launch the app with your saved profile and filters.',
                 [('Open', self.open_app_clicked, 'suggested')])

    def update_status(self, text):
        self.status_text = text
        if self.status_label is not None:
            self.status_label.set_title(esc(text))

    def start_busy(self, text):
        self.busy = True
        self.status_text = text
        self.refresh()

    def finish_busy(self):
        self.busy = False
        self.refresh()

    # ---- actions ----
    def p2p_toggled(self, switch, _pspec):
        if self.busy:
            return
        active = switch.get_active()
        if not set_p2p(active):
            self.note('Open AIOStreams once so this PC can save the setting.')
            return
        if app_running():
            self.note('Restart AIOStreams to apply the torrent playback setting.')
        else:
            self.note('Torrent playback saved.' if active else 'Torrent playback turned off.')

    def open_app_clicked(self):
        launch()
        self.note('Opening AIOStreams Desktop…')

    def open_profile_clicked(self):
        profile = self.profile
        if not profile.get('streamsId'):
            return
        try:
            pending = open_profile(profile, p2p=p2p_enabled())
        except OSError as error:
            self.alert('Could not open AIOStreams', str(error))
            return
        if pending and app_running():
            self.note('Choose Continue in AIOStreams to add this profile, or close AIOStreams first.')
        elif pending:
            self.note('Opening AIOStreams Desktop with this profile…')
        else:
            self.note('AIOStreams Desktop is already signed in to this profile.')

    def show_details(self):
        DetailsWindow(self.app, self.window, self.profile, self.open_profile_clicked)

    def import_clicked(self):
        profile = import_profile()
        if not profile.get('streamsId'):
            self.alert('No saved profile found',
                       'Sign in to a profile in AIOStreams Desktop first, or create a new Movies & TV profile.')
            return
        try:
            save_store(profile)
        except OSError as error:
            self.alert('Could not save logins', str(error))
            return
        self.profile = profile
        self.refresh()
        self.note('Profile imported from AIOStreams Desktop.')
        DetailsWindow(self.app, self.window, self.profile, self.open_profile_clicked)

    def forget_clicked(self):
        dialog = self.Adw.MessageDialog(
            transient_for=self.window, heading='Forget saved logins?',
            body='This deletes the local login backup on this PC only. Your online accounts stay active, '
                 'and the app\'s current sign-in is unchanged. Back up any passwords you need first.')
        dialog.add_response('cancel', 'Cancel')
        dialog.add_response('forget', 'Forget')
        dialog.set_response_appearance('forget', self.Adw.ResponseAppearance.DESTRUCTIVE)
        dialog.set_default_response('cancel')
        dialog.set_close_response('cancel')

        def done(d, response):
            d.destroy()
            if response != 'forget':
                return
            forget_store()
            self.profile = {}
            self.refresh()
            self.note('Saved logins deleted on this PC.')

        dialog.connect('response', done)
        dialog.present()

    def create_clicked(self):
        has_old = bool(self.profile.get('streamsId'))
        body = ('This creates separate accounts on aiometadata.stremio.ru and aiostreams-nightly.fortheweak.cloud. '
                'Both services see your IP address. Torrentio and OpenSubtitles are added to the new profile, '
                'and its generated passwords are saved on this PC in a private file. P2P playback shares your IP '
                'address and uploads to peers.')
        if has_old:
            body += ' Your existing saved profile stays online; this PC will switch to the new one.'
        dialog = self.Adw.MessageDialog(transient_for=self.window,
                                        heading='Create a Movies & TV profile?', body=body)
        dialog.add_response('cancel', 'Cancel')
        dialog.add_response('create', 'Create')
        dialog.set_response_appearance('create', self.Adw.ResponseAppearance.SUGGESTED)
        dialog.set_default_response('cancel')
        dialog.set_close_response('cancel')

        def done(d, response):
            d.destroy()
            if response == 'create':
                self.create_worker()

        dialog.connect('response', done)
        dialog.present()

    def create_worker(self):
        self.start_busy('Checking online services…')

        def progress(message):
            self.GLib.idle_add(self.update_status, message)

        def work():
            try:
                profile = create_profile(progress)
            except Exception as error:
                self.GLib.idle_add(self.create_done, None, str(error))
            else:
                self.GLib.idle_add(self.create_done, profile, None)

        threading.Thread(target=work, daemon=True).start()

    def create_done(self, profile, error):
        if error is not None:
            self.finish_busy()
            self.alert('Setup did not finish', error + ' Check your internet connection and try again.')
            return False
        try:
            save_store(profile)
        except OSError as exc:
            self.finish_busy()
            self.alert('Could not save logins', str(exc))
            return False
        self.profile = profile
        if p2p_enabled():
            set_p2p(True)
        self.finish_busy()
        self.note('Movies & TV profile created.')
        DetailsWindow(self.app, self.window, self.profile, self.open_profile_clicked)
        return False

    def repair_clicked(self):
        try:
            enable_filters()
        except Exception as error:
            self.alert('Could not repair filters', str(error))
            return
        self.refresh()
        self.note('Filters repaired. Reopen AIOStreams to reload them.')

    def disable_clicked(self):
        try:
            disable_filters()
        except Exception as error:
            self.alert('Could not disable filters', str(error))
            return
        self.refresh()
        self.note('Filters disabled. Reopen AIOStreams for the original catalogs.')

    def enable_clicked(self):
        try:
            enable_filters()
        except Exception as error:
            self.alert('Could not enable filters', str(error))
            return
        self.refresh()
        self.note('Filters enabled. Reopen AIOStreams to load them.')


class DetailsWindow:
    def __init__(self, app, parent, profile, open_callback):
        import gi
        gi.require_version('Gtk', '4.0')
        gi.require_version('Adw', '1')
        from gi.repository import Adw, Gtk, Gdk
        self.Adw, self.Gtk, self.Gdk = Adw, Gtk, Gdk
        self.window = Adw.Window(application=app, transient_for=parent, modal=True,
                                 title='Sign-in details', default_width=640, default_height=680)
        toolbar = Adw.ToolbarView()
        header = Adw.HeaderBar()
        header.set_title_widget(Adw.WindowTitle(title='Sign-in details', subtitle='Keep these details private'))
        toolbar.add_top_bar(header)
        self.overlay = Adw.ToastOverlay()
        page = Adw.PreferencesPage()
        self.overlay.set_child(page)
        toolbar.set_content(self.overlay)
        self.window.set_content(toolbar)

        def group(title, description=None):
            g = Adw.PreferencesGroup(title=esc(title))
            if description:
                g.set_description(esc(description))
            page.add(g)
            return g

        def value_row(g, title, value, secret=False):
            row = Adw.ActionRow()
            row.set_title(esc(title))
            if hasattr(row, 'set_subtitle_lines'):
                row.set_subtitle_lines(0)
            if not value:
                row.set_subtitle('Not saved on this PC')
                g.add(row)
                return row
            hidden = '•' * 16
            row.set_subtitle(esc(hidden if secret else value))
            if secret:
                shown = [False]
                toggle = Gtk.Button(label='Show')
                toggle.add_css_class('flat')
                toggle.set_valign(Gtk.Align.CENTER)

                def flip(button):
                    shown[0] = not shown[0]
                    button.set_label('Hide' if shown[0] else 'Show')
                    row.set_subtitle(esc(value if shown[0] else hidden))

                toggle.connect('clicked', flip)
                row.add_suffix(toggle)
            copy = Gtk.Button(label='Copy')
            copy.add_css_class('flat')
            copy.set_valign(Gtk.Align.CENTER)

            def do_copy(_button):
                display = Gdk.Display.get_default()
                if display:
                    display.get_clipboard().set(value)
                    self.overlay.add_toast(Adw.Toast(title=f'Copied {title.lower()}'))

            copy.connect('clicked', do_copy)
            row.add_suffix(copy)
            g.add(row)
            return row

        name = profile.get('name') or 'AIOStreams | Movies & TV'
        stream_group = group('AIOStreams', name + ' — use these details to sign in on another device.')
        value_row(stream_group, 'Username (Configuration ID)', profile.get('streamsId'))
        value_row(stream_group, 'Password', profile.get('streamsPassword'), True)
        value_row(stream_group, 'Server address', profile.get('serverUrl'), True)
        value_row(stream_group, 'Stremio manifest', profile.get('manifestUrl'), True)

        meta_group = group('AIOMetadata',
                           'The catalog service used by the Movies & TV profile.')
        if profile.get('metadataId'):
            value_row(meta_group, 'Username', profile.get('metadataId'))
            value_row(meta_group, 'Password', profile.get('metadataPassword'), True)
        else:
            row = Adw.ActionRow()
            row.set_title('AIOMetadata login not saved')
            row.set_subtitle(esc('The Windows backup did not include it. It is not needed to stream in AIOStreams Desktop.'))
            if hasattr(row, 'set_subtitle_lines'):
                row.set_subtitle_lines(0)
            meta_group.add(row)

        actions = group('Actions')
        open_row = Adw.ActionRow()
        open_row.set_title('Open this profile')
        open_row.set_subtitle(esc('Sign in and open AIOStreams Desktop with these details.'))
        open_button = Gtk.Button(label='Open')
        open_button.add_css_class('suggested-action')
        open_button.set_valign(Gtk.Align.CENTER)

        def do_open(_button):
            open_callback()
            self.window.close()

        open_button.connect('clicked', do_open)
        open_row.add_suffix(open_button)
        actions.add(open_row)
        close_row = Adw.ActionRow()
        close_row.set_title('Done')
        close_row.set_subtitle(esc('Return to AIOStreams Setup.'))
        close_button = Gtk.Button(label='Close')
        close_button.add_css_class('flat')
        close_button.set_valign(Gtk.Align.CENTER)
        close_button.connect('clicked', lambda _b: self.window.close())
        close_row.add_suffix(close_button)
        actions.add(close_row)
        self.window.present()


def main():
    import gi
    gi.require_version('Gtk', '4.0')
    gi.require_version('Adw', '1')
    from gi.repository import Adw, Gio, GLib
    Adw.init()
    GLib.set_application_name('AIOStreams Setup')
    GLib.set_prgname('aiostreams-setup')
    app = Adw.Application(application_id='io.github.viren070.aiostreams.setup',
                          flags=Gio.ApplicationFlags.NON_UNIQUE)
    app.connect('activate', lambda application: SetupWindow(application))
    return app.run(sys.argv)


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (OSError, ValueError) as error:
        subprocess.run(['notify-send', 'AIOStreams Setup', str(error)])
        raise
