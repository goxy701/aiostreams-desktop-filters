"""Per-launch Linux equivalent of CatalogFeed.cs. No account state is read."""
import base64
import http.server
import json
import os
import re
import subprocess
import sys
import threading
import time
import urllib.request
from pathlib import Path

from linux_patch import ROOT, apply

DESKTOP = ROOT.parent / 'Desktop'
ORIGIN = 'aiostreams://localhost'
PACKAGES = {key: codes.split(',') for _,key,codes in json.loads((ROOT/'providers.json').read_text())}
PACKAGES['all'] = list(dict.fromkeys(code for codes in PACKAGES.values() for code in codes))
GENRES = 'act|ani|cmy|crm|doc|drm|fml|fnt|hst|hrr|msc|trl|rly|rma|scf|spt|war|wsn|eur'
FIELDS = {'genre':'genres','exclude':'excludeGenres','country':'productionCountries','age':'ageCertifications'}
SLOTS = threading.BoundedSemaphore(3)


def query(path):
    route, sep, params = path.partition('?')
    match = re.fullmatch(r'/aiocatalog/(movies|tvshows)/(all|[0-9-]{1,12})/(0|(?:18|19|20)[0-9]{2})/([0-9])/(POPULAR|IMDB_SCORE|RELEASE_YEAR|ALPHABETICAL)/([0-9]{1,4})/([0-9]{1,3})',route)
    if not match:
        raise ValueError()
    kind,key,year,rating,sort,offset,count = match.groups()
    if key not in PACKAGES or not 1 <= int(count) <= 100 or int(offset)+int(count)>1999:
        raise ValueError()
    movie = kind == 'movies'
    patterns = dict(genre=GENRES,exclude=GENRES,country='[A-Z]{2}',
                    age='G|PG|PG-13|R|NC-17' if movie else 'TV-(Y|Y7|G|PG|14|MA)',
                    runtime='[0-9]{1,3}-[0-9]{1,3}',votes='[1-9][0-9]{1,5}',
                    decade='(18|19|20)[0-9]0',access='free|subscription')
    args = {}
    for pair in params.split('&') if sep else []:
        name,value = pair.split('=')
        if name in args or name not in patterns or not re.fullmatch(patterns[name],value):
            raise ValueError()
        args[name] = value
    if year!='0' and 'decade' in args:
        raise ValueError()
    access = {'free':'ADS,FREE','subscription':'FLATRATE'}.get(args.get('access'),'FLATRATE,ADS,FREE')
    filters = ['packages:'+json.dumps(PACKAGES[key]), 'objectTypes:['+('MOVIE' if movie else 'SHOW')+']',
               'monetizationTypes:['+access+']']
    for name,field in FIELDS.items():
        if name in args:
            filters.append(field+':'+json.dumps([args[name]]))
    if 'runtime' in args:
        low,high = map(int,args['runtime'].split('-'))
        filters.append('runtime:{min:%d,max:%d}' % (low,high))
    if 'votes' in args:
        filters.append('imdbVotes:{min:'+args['votes']+'}')
    if year!='0' or 'decade' in args:
        low = int(args.get('decade',year))
        filters.append('releaseYear:{min:%d,max:%d}' % (low,low+(9 if 'decade' in args else 0)))
    if rating!='0':
        filters.append('imdbScore:{min:'+rating+'}')
    cursor = base64.b64encode(str(int(offset)).encode()).decode()
    after = ',after:"'+cursor+'"' if int(offset) else ''
    return ('{popularTitles(country:US,first:'+str(int(count))+after+',sortBy:'+sort+',filter:{'+','.join(filters)+
            '}){totalCount pageInfo{hasNextPage} edges{node{id content(country:US,language:"en")'
            '{title originalReleaseYear posterUrl genres{shortName} runtime productionCountries ageCertification scoring{imdbScore imdbVotes} externalIds{tmdbId imdbId}}}}}}')


def catalog(body):
    request = urllib.request.Request('https://apis.justwatch.com/graphql',json.dumps({'query':body}).encode(),
                                     {'Content-Type':'application/json','User-Agent':'AIOStreamsDesktopFilters/0.3'})
    with SLOTS, urllib.request.urlopen(request,timeout=30) as response:
        result = json.loads(response.read(8388608))
        if result.get('errors'):
            raise ValueError('Catalog error')
        return result['data']['popularTitles']


class Handler(http.server.BaseHTTPRequestHandler):
    timeout = 10

    def log_message(self,*args):
        pass

    def do_GET(self):
        if (self.headers.get('Origin')!=ORIGIN or self.headers.get('Host')!='127.0.0.1:47691'
                or self.headers.get('Transfer-Encoding') or self.headers.get('Content-Length','0')!='0'):
            self.send_error(403)
            return
        try:
            body = query(self.path)
        except ValueError:
            self.send_error(400)
            return
        try:
            data = json.dumps(catalog(body)).encode()
        except (OSError,ValueError,KeyError,TypeError):
            self.send_error(502)
            return
        self.send_response(200)
        self.send_header('Access-Control-Allow-Origin',ORIGIN)
        self.send_header('Cache-Control','no-store')
        self.send_header('Content-Type','application/json')
        self.send_header('Content-Length',str(len(data)))
        self.end_headers()
        self.wfile.write(data)


def desktop_running():
    binary = str(DESKTOP/'bin/aiostreams-desktop')
    for entry in Path('/proc').iterdir():
        if not entry.name.isdigit():
            continue
        try:
            cmdline = (entry/'cmdline').read_bytes().replace(b'\0',b' ').decode('utf-8','replace')
        except OSError:
            continue
        if binary in cmdline:
            return True
    return False


def main():
    if not (ROOT/'filters-disabled').exists():
        apply()
    env = dict(os.environ,LD_LIBRARY_PATH=str(DESKTOP/'lib/aiostreams-desktop'))
    server = None
    if not (ROOT/'filters-disabled').exists():
        try:
            server = http.server.ThreadingHTTPServer(('127.0.0.1',47691),Handler)
        except OSError:
            # Another launcher already serves catalogs for the running app.
            server = None
    if server:
        threading.Thread(target=server.serve_forever,daemon=True).start()
    started = time.monotonic()
    try:
        rc = subprocess.call([str(DESKTOP/'bin/aiostreams-desktop'),*sys.argv[1:]],env=env)
        # The binary forwarded our arguments to an already running window and
        # exited, so keep this helper alive for that app instance.
        if server and time.monotonic()-started < 5 and desktop_running():
            while desktop_running():
                time.sleep(2)
        return rc
    finally:
        if server:
            server.server_close()


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (OSError, ValueError) as error:
        subprocess.run(['notify-send','AIOStreams Filters',str(error)])
        raise
