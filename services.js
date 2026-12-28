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

async function localCatalog(path, query, signal) {
  if (path==='/Genres') return {Items:[],TotalRecordCount:0};
  const {view,provider}=localViews.get(query.ParentId);
  const movie=view.CollectionType==='movies';
  const [year,minimum,order]=Array.isArray(query.Genres)?query.Genres:[];
  const sort=({'Top rated':'IMDB_SCORE',Newest:'RELEASE_YEAR','A-Z':'ALPHABETICAL'})[order] || 'POPULAR';
  const offset=query.StartIndex || 0;
  // The provider returns an empty page when offset + limit reaches 2,000.
  const count=Math.min(query.Limit || 60,100,1999-offset);
  const url='http://127.0.0.1:47691/aiocatalog/'+[view.CollectionType,provider,year||0,minimum||0,sort,offset,count].join('/');
  const response=await fetch(url,{credentials:'omit',referrerPolicy:'no-referrer',redirect:'error',signal});
  if (!response.ok) throw Error('Catalog unavailable ('+response.status+')');
  const page=await response.json();
  const Items=page.edges.map(edge=>localTitle(edge.node.content,movie)).filter(Boolean);
  // Rows without a usable external ID still occupy a position on the server.
  const next=offset+page.edges.length;
  const more=page.pageInfo.hasNextPage && page.edges.length>0 && next<page.totalCount;
  return {Items,StartIndex:offset,TotalRecordCount:page.totalCount,
    aioNext:more && next<1999?next:null, aioLimited:more && next>=1999};
}
