// Local rows use public provider data. Never forward the Desktop client's headers.
const localProviders = [
  ["Netflix","8","flatrate"],
  ["HBO Max","1899","flatrate"],
  ["Prime Video","9|119","flatrate"],
  ["Disney+","337","flatrate"],
  ["Apple TV+","350","flatrate"],
  ["Hulu","15","flatrate"],
  ["Paramount+","2303|2616","flatrate"],
  ["Peacock","386","flatrate"],
  ["Starz","43","flatrate"],
  ["MGM+","34","flatrate"],
  ["Crunchyroll","283","flatrate"],
  ["AMC+","526","flatrate"],
  ["Discovery+","520","flatrate"],
  ["Tubi","73","ads|free"],
  ["Pluto TV","300","ads|free"],
  ["The Roku Channel","207","ads|free"],
  ["Plex","538","ads|free"],
  ["BritBox","151","flatrate"],
  ["Shudder","99","flatrate"],
  ["Fubo","257","flatrate"],
  ["Rakuten Viki","344","flatrate"],
  ["HIDIVE","430","flatrate"],
  ["Curiosity Stream","190","flatrate"],
  ["Kanopy","191","flatrate"],
  ["ViX","457","ads|free"]
];
const localViews = new Map();
for (const [Name, provider, mode] of localProviders) {
  for (const CollectionType of ['movies','tvshows']) {
    const Id = 'local-' + CollectionType + '-' + provider.replace(/\|/g,'-');
    const view = {Id, Name, CollectionType, Type:'CollectionFolder', IsFolder:true};
    localViews.set(Id, {view, provider, mode});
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
  if (pairs.size < 10 || !items.some(i=>i.Name==='By Year') || !items.some(i=>i.Name==='Trending Movies')) return items;
  return Array.from(localViews, ([id,{view}])=>pairs.get(id) || view);
}

// AIOStreams packed TMDB identifiers: kind, provider, type, numeric ID, no season/episode.
function localTitle(row, movie) {
  const Id = (movie?'a11201':'a12202') + row.id.toString(16).padStart(12,'0') + 'ffffffff000000';
  return {Id, Name:row.title, Type:movie?'Movie':'Series', IsFolder:!movie,
    ProductionYear:Number(row.release_date?.slice(0,4)) || undefined,
    CommunityRating:row.vote_average || undefined, ProviderIds:{Tmdb:String(row.id)},
    ImageTags:row.poster_path ? {Primary:'local-poster:'+row.poster_path} : {}};
}

async function localCatalog(path, query, signal, year) {
  const {view,provider,mode}=localViews.get(query.ParentId);
  if (path==='/Genres') return {Items:[],TotalRecordCount:0};
  const movie=view.CollectionType==='movies';
  const params=new URLSearchParams({type:movie?'movie':'tv',watch_region:'US',
    with_watch_providers:provider,with_watch_monetization_types:mode,sort_by:'popularity.desc'});
  if (year) params.set(movie?'primary_release_year':'first_air_date_year',year);
  const response=await fetch('https://aiometadata.stremio.ru/api/tmdb/discover/preview?'+params,
    {credentials:'omit',referrerPolicy:'no-referrer',redirect:'error',signal});
  if (!response.ok) throw Error('Catalog unavailable ('+response.status+')');
  const {results}=await response.json();
  const all=results.filter(r=>Number.isSafeInteger(r.id) && r.id>0 && r.title).map(r=>localTitle(r,movie));
  const offset=query.StartIndex || 0;
  return {Items:all.slice(offset,offset+(query.Limit || 20)),StartIndex:offset,TotalRecordCount:all.length};
}
