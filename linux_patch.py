"""Apply the Catalog.cs transformations to the verified 0.33.0 Linux bundle."""
import hashlib
import os
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parent
WEB = ROOT.parent / 'Desktop/share/aiostreams-desktop/web'
STOCK = 'index.a3e1c80fa4.js'


def digest(data):
    return hashlib.sha256(data.encode()).hexdigest()


def grid(body, discover):
    def change(before, after):
        nonlocal body
        if body.count(before) != 1:
            raise ValueError('Unexpected grid binding ' + before)
        body = body.replace(before, after)

    q, items, enabled, parent = ('S','I','!u','a') if discover else ('s','r','true','t')
    change(','+q+'=', ",aioPrefs=F.useState(['','','']),"+q+'=')
    callback = ''
    if discover:
        change('{filter:p,types:d','{genre:localViews.has(a)?aioPrefs[0]:void 0,filter:p,types:d')
        change('t.Name===d?.Name', "(t.Name===d?.Name||localViews.get(a)?.provider==='all'&&localViews.get(t.Id)?.provider==='all')")
        button = '(0,D.jsx)(CD,{pick:"press",name:"filter"'
        change(button, '!localViews.has(a)&&'+button)
        callback = ",o.some(v=>v.Id==='local-movies-all')&&localViews.get(a)?.provider!=='all'?()=>M(b==='Movie'?'local-movies-all':'local-tvshows-all',b):null"
        change('C=u||!S.hasNextPage','C=extra.active||extra.local?void 0:u||!S.hasNextPage')
        change('S.isError?', 'S.isError&&!S.data&&!extra.local?')
    else:
        change('types:a,genre:n})','types:a,genre:localViews.has(t)?aioPrefs[0]:n})')
    raw = q+'.data?.pages.flatMap(e=>e.Items??[])??[]'
    change(items+'='+raw, f'extra=useAioFilters({q},{raw},{enabled},{parent},aioPrefs{callback}),{items}=extra.items')
    change('(()=>{'+q+'.hasNextPage','(()=>{!extra.manual&&!extra.failed&&'+q+'.hasNextPage')
    change('"800px",[','"800px",[extra.manual,extra.key,')
    start = '(0,D.jsx)("div",{"data-nav-start":!0'
    change('children:['+start,'children:[extra.controls,'+start)
    empty = '!'+q+'.isLoading&&!'+items+'.length'
    change(empty,'!extra.loading&&!extra.failed&&'+empty)
    return body


def build():
    src = (WEB/'static/js'/STOCK).read_text()
    if digest(src) != 'f3700b602c1399396fba06530f52823dbadc33aa2ae50417a4ee8b7bf068384a':
        raise ValueError('Requires the original Linux x64 Desktop 0.33.0 bundle')
    services = (ROOT/'services.js').read_text().replace('/*providers*/[]',(ROOT/'providers.json').read_text().strip())
    hook = 'const useAioFilters=((F,D,fh,fR)=>{\n'+(ROOT/'filters.js').read_text()+'\nreturn useAioFilters;\n})(F,D,fh,fR);\n'
    for name in ('CG','Tr'):
        start = src.index('function '+name+'(e){')
        end = start + re.search(r'}(?=function [\w$]+\(|let [\w$]+=)', src[start:start+12000]).end()
        src = src[:start]+(hook if name=='CG' else '')+grid(src[start:end], name=='CG')+src[end:]
    src = src.replace('get(e,t,a){return this.request("GET",e,{query:t,signal:a})}', """get(e,t,a){if((e==='/Items'||e==='/Genres')&&localViews.has(t?.ParentId))return localCatalog(e,t,a);return this.request("GET",e,{query:t,signal:a})}""")
    image = 'if(!t||!n)return null;let s="Backdrop"===a?'
    src = src.replace(image,"if(typeof n==='string'&&/^local-jw:[0-9]+$/.test(n))return 'https://images.justwatch.com/poster/'+n.slice(9)+'/s592';"+image)
    src = src.replace('getNextPageParam:(e,t)=>{let a=t.reduce','getNextPageParam:(e,t)=>{if(e.aioNext!==void 0)return e.aioNext??void 0;let a=t.reduce')
    src = src.replace('()=>c.data?.pages.flatMap(e=>e.Items??[])??[]','()=>aioUnique(c.data?.pages.flatMap(e=>e.Items??[])??[])')
    views = 'e.Items?.filter(e=>!e.CollectionType||uV.has(e.CollectionType))'
    src = src.replace('Items:'+views,'Items:catalogServices('+views+')')
    return src[:6]+services+'\n'+src[6:]


def write(path, data):
    if path.exists() and path.read_text() == data:
        return
    tmp = path.with_suffix('.tmp-'+str(os.getpid()))
    tmp.write_text(data)
    tmp.replace(path)


def apply(remove=False):
    index = WEB/'index.html'
    html = index.read_text()
    current, = re.findall(r'index\.a3e1c80fa4(?:\.filters-[0-9a-f]{12})?\.js',html)
    target = STOCK
    if not remove:
        data = build()
        target = STOCK[:-3]+'.filters-'+digest(data)[:12]+'.js'
        write(WEB/'static/js'/target,data)
    write(index,html.replace(current,target))


if __name__ == '__main__':
    apply('--remove' in sys.argv)
