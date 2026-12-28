// The installer inserts the same provider list the local helper accepts.
const localProviders = /*providers*/[];
const localViews = new Map();
for (const [name, provider] of [['All','all'], ...localProviders]) {
  for (const CollectionType of ['movies','tvshows']) {
    const Id = 'local-' + CollectionType + '-' + provider;
    const Name = provider === 'all' ? (CollectionType==='movies'?'All Movies':'All TV Shows') : name;
    const view = {Id, Name, CollectionType, Type:'CollectionFolder', IsFolder:true};
    localViews.set(Id, {view, provider});
  }
}

function catalogServices(items) {
  if (!items) return items;
  const pairs = new Map();
  for (const item of items) {
    const name = (item.Name || '').replace(/ (Movies|TV|Shows|Series)$/i, '').replace(/^Disney Plus$/i, 'Disney+');
    for (const [id, {view}] of localViews) {
      if (view.CollectionType === item.CollectionType && view.Name.toLowerCase() === name.toLowerCase() && !pairs.has(id))
        pairs.set(id, {...item, Name:view.Name});
    }
  }
  const original = items.some(i=>i.Name==='By Year') && items.some(i=>i.Name==='Trending Movies');
  if (pairs.size < 10 || (!original && pairs.size !== items.length)) return items;
  return Array.from(localViews, ([id,{view}])=>pairs.get(id) || view);
}

function aioUnique(items) {
  const seen=new Set();
  return items.filter(item=>{
    const keys=[item.Id, item.ProviderIds?.Imdb, item.ProviderIds?.Tmdb]
      .map((id,i)=>id && (item.Type||'')+':'+i+':'+id).filter(Boolean);
    const duplicate=keys.some(k=>seen.has(k));
    for (const key of keys) seen.add(key);
    return !duplicate;
  });
}

// AIOStreams packed IDs use a different kind byte for movies and series.
// Prefer IMDb so the same film on several services keeps a single history entry.
function localTitle(row, movie) {
  const imdb=row.externalIds?.imdbId, tmdb=row.externalIds?.tmdbId;
  const useImdb=/^tt[0-9]{7,10}$/.test(imdb);
  const numeric=Number(useImdb?imdb.slice(2):tmdb);
  if (!row.title || !Number.isSafeInteger(numeric) || numeric<=0 || numeric>=2**48) return null;
  const kind = movie ? (useImdb?'a11101':'a11201') : (useImdb?'a12102':'a12202');
  const Id=kind+numeric.toString(16).padStart(12,'0')+'ffffffff000000';
  const poster=/^\/poster\/(\d+)\//.exec(row.posterUrl);
  return {Id, Name:row.title, Type:movie?'Movie':'Series', IsFolder:!movie,
    ProductionYear:row.originalReleaseYear || undefined, CommunityRating:row.scoring?.imdbScore || undefined,
    ProviderIds:{Imdb:imdb || undefined,Tmdb:tmdb || undefined},
    ImageTags:poster ? {Primary:'local-jw:'+poster[1]} : {}};
}

const aioGenres = {
  act:'Action & Adventure',ani:'Animation',cmy:'Comedy',crm:'Crime',doc:'Documentary',drm:'Drama',
  fnt:'Fantasy',hst:'History',hrr:'Horror',fml:'Kids & Family',eur:'Made in Europe',msc:'Music & Musical',
  trl:'Mystery & Thriller',rly:'Reality TV',rma:'Romance',scf:'Science Fiction',spt:'Sport',war:'War & Military',wsn:'Western'
};
const aioCountries = (() => {
  const regions=new Intl.DisplayNames(['en'],{type:'region'});
  const codes='US GB CA AU JP KR IN FR DE ES IT BR MX CN HK TW TH TR DK NO SE FI NL IE NZ ZA AR AT BD BE BG CH CL CO CZ EG GR HR HU ID IL IR IS MY NG PH PK PL PT RO RS RU SG UA VN AE AF AL AM AZ BA BO BT BY CD CI CM CR CU CY DO DZ EC EE ET GE GH KE KH KZ LB LK LT LU LV MA MK MN MT NP PE PR PS SA SK SI SN TN UY VE'.split(' ');
  return Object.fromEntries(codes.map(c=>[c,regions.of(c)]).sort((a,b)=>a[1].localeCompare(b[1])));
})();

async function localCatalog(path, query, signal) {
  if (path==='/Genres') return {Items:[],TotalRecordCount:0};
  const {view,provider}=localViews.get(query.ParentId);
  const movie=view.CollectionType==='movies';
  const [year,minimum,order,facets={}]=Array.isArray(query.Genres)?query.Genres:[];
  const sort=({'Top rated':'IMDB_SCORE',Newest:'RELEASE_YEAR','A-Z':'ALPHABETICAL'})[order] || 'POPULAR';
  const offset=query.StartIndex || 0;
  // The provider returns an empty page when offset + limit reaches 2,000.
  const count=Math.min(query.Limit || 60,100,1999-offset);
  const service=provider==='all' && facets.service || provider;
  const params=[];
  for (const key of ['genre','exclude','country','age','runtime','votes','access']) {
    if (!facets[key]) continue;
    if (key==='age' && movie===facets.age.startsWith('TV-')) continue;
    params.push(key+'='+encodeURIComponent(facets[key]));
  }
  const decade=String(year).endsWith('s');
  if (decade) params.push('decade='+year.slice(0,-1));
  const url='http://127.0.0.1:47691/aiocatalog/'+[view.CollectionType,service,decade?0:year||0,minimum||0,sort,offset,count].join('/')+
    (params.length?'?'+params.join('&'):'');
  const response=await fetch(url,{credentials:'omit',referrerPolicy:'no-referrer',redirect:'error',signal});
  if (!response.ok) throw Error('Catalog unavailable ('+response.status+')');
  const page=await response.json();
  // The search index sometimes disagrees with a title's own categories.
  // Count every edge for pagination, but display only verified matches.
  const range=facets.runtime?.split('-').map(Number);
  const Items=page.edges.map(edge=>edge.node.content).filter(row=>{
    if (facets.genre && !row.genres?.some(g=>g.shortName===facets.genre)) return false;
    if (facets.exclude && row.genres?.some(g=>g.shortName===facets.exclude)) return false;
    if (facets.country && !row.productionCountries?.includes(facets.country)) return false;
    if (facets.age && movie!==facets.age.startsWith('TV-') && row.ageCertification!==facets.age) return false;
    if (range && !(row.runtime>=range[0] && row.runtime<=range[1])) return false;
    if (facets.votes && !(row.scoring?.imdbVotes>=+facets.votes)) return false;
    if (minimum && !(row.scoring?.imdbScore>=+minimum)) return false;
    if (year && (decade ? Math.floor(row.originalReleaseYear/10)*10!==parseInt(year,10) : row.originalReleaseYear!==+year)) return false;
    return true;
  }).map(row=>localTitle(row,movie)).filter(Boolean);
  // Rows without a usable external ID still occupy a position on the server.
  const next=offset+page.edges.length;
  const more=page.pageInfo.hasNextPage && page.edges.length>0 && next<page.totalCount;
  return {Items,StartIndex:offset,TotalRecordCount:page.totalCount,
    aioNext:more && next<1999?next:null, aioLimited:more && next>=1999};
}
