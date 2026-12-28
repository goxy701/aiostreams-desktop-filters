// Inserted into the Desktop library module, alongside its native controls.
function aioSelect(items, year, minimum, order) {
  const date = item => Number(item.ProductionYear || item.PremiereDate?.slice(0,4)) || 0;
  const rating = item => {
    const imdb = item.aiostreams?.ratings?.find(r => r.source?.toLowerCase() === 'imdb');
    return imdb ? imdb.value * 10 / (imdb.scale || 10) : Number(item.CommunityRating) || 0;
  };
  const decade = String(year).endsWith("s") && Number(year.slice(0,-1));
  const result = aioUnique(items).filter(item => {
    return (!year || (decade ? Math.floor(date(item)/10)*10 === decade : date(item) === +year)) && rating(item) >= +minimum;
  });
  if (order === 'Top rated') result.sort((a,b) => rating(b) - rating(a));
  if (order === 'Newest' || order === 'Oldest') {
    const direction = order === 'Newest' ? -1 : 1;
    result.sort((a,b) => date(a) && date(b) ? direction * (date(a)-date(b)) : date(b)-date(a));
  }
  if (order === 'A-Z' || order === 'Z-A') {
    const direction = order === 'A-Z' ? 1 : -1;
    result.sort((a,b) => direction * (a.Name || '').localeCompare(b.Name || ''));
  }
  return result;
}

function useAioFilters(query, raw, enabled, parent, prefs, showAll) {
  const [[year, minimum, order, filters={}], update] = prefs;
  const [expanded, expand] = F.useState(false);
  const [limit, setLimit] = F.useState(300);
  const local = localViews.has(parent);
  const view = localViews.get(parent);
  const all = view?.provider==='all';
  const movie = view?.view.CollectionType==='movies';
  const facets = {...filters};
  if (!all) delete facets.service;
  if (facets.age && movie===facets.age.startsWith('TV-')) delete facets.age;
  const advanced = Object.keys(facets).filter(k=>k!=='genre' && k!=='service').length;
  const active = enabled && !!(year || minimum || order || local && Object.keys(facets).length);
  const manual = active && !local;
  const items = aioSelect(raw, year, minimum, order);
  const last = query.data?.pages.at(-1);
  const failed = query.isError;
  const loading = manual && query.hasNextPage && raw.length < limit && !failed;
  F.useEffect(() => {
    if (loading && !query.isFetching) query.fetchNextPage({cancelRefetch:false});
  }, [loading, query.isFetching, query.fetchNextPage, raw.length]);

  function picker(name, label, values, index, suffix = '') {
    const options = [{value:'',label}, ...values.map(v => ({
      value:String(v), label:v+suffix+(local && (v==='Oldest'||v==='Z-A')?' (loaded)':'')
    }))];
    return D.jsx(fh,{name,label,bare:true,sections:[{options}],value:prefs[0][index],
      onChange:value=>{const next=prefs[0].slice(); next[index]=value; update(next);setLimit(300);}},name);
  }
  function facet(key,label,choices,prefix='') {
    const options=[{value:'',label},...(Array.isArray(choices)?choices:Object.entries(choices)).map(([value,text])=>({value,label:prefix+text}))];
    return D.jsx(fh,{name:'aio-'+key,label,bare:true,sections:[{options}],value:facets[key]||'',
      onChange:value=>{
        const next={...facets};
        if (value) next[key]=value; else delete next[key];
        if (key==='genre' && next.exclude===value) delete next.exclude;
        update([year,minimum,order,next]);
      }},key);
  }
  const latest = new Date().getFullYear()+1;
  const years=Array.from({length:latest-1887},(_,i)=>latest-i);
  if (local) for(let d=1890;d<=latest;d+=10) years.unshift(d+'s');
  const status = failed ? 'Could not load titles' : query.isLoading ? 'Loading…' :
    local ? items.length+' shown'+(last?.aioLimited?' · Page limit reached. Narrow by year or rating.':
      query.hasNextPage?' · '+last.TotalRecordCount.toLocaleString()+' indexed'+(last.TotalRecordCount>1999?' · first 1,999 available':''):'') :
    items.length+' matches / '+raw.length+' loaded'+(query.hasNextPage?' (partial)':'');
  const controls = enabled && D.jsxs('div',{
    className:'flex flex-wrap items-center gap-2',
    children:[
      local && facet('genre','All genres',aioGenres),
      all && facet('service','All services',localProviders.map(([name,id])=>[id,name])),
      picker('year',local?'Year or decade':'Any year',years,0),
      picker('rating',local?'IMDb rating':'Any rating',[9,8,7,6,5],1,'+'),
      picker('catalog-order','Catalog order',['Top rated','Newest','Oldest','A-Z','Z-A'],2),
      local && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>expand(!expanded),
        children:(expanded?'Fewer filters':'More filters')+(advanced?' ('+advanced+')':'')}),
      active && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        update(['','','']); setLimit(300);
      },children:'Reset'}),
      showAll && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:showAll,children:'All services'}),
      local && expanded && D.jsxs('div',{className:'flex w-full flex-wrap items-center gap-2',children:[
        facet('exclude','Exclude genre',Object.fromEntries(Object.entries(aioGenres).filter(([code])=>code!==facets.genre)),'No '),
        facet('country','Production country',aioCountries),
        facet('age','US age rating',Object.fromEntries((movie?['G','PG','PG-13','R','NC-17']:['TV-Y','TV-Y7','TV-G','TV-PG','TV-14','TV-MA']).map(v=>[v,v]))),
        facet('runtime',movie?'Runtime':'Episode length',{'1-29':'Under 30 min','30-59':'30-59 min','60-89':'60-89 min','90-119':'90-119 min','120-149':'120-149 min','150-999':'150+ min'}),
        facet('votes','IMDb votes',{100:'100+ votes',1000:'1,000+ votes',5000:'5,000+ votes',10000:'10,000+ votes',50000:'50,000+ votes',100000:'100,000+ votes'}),
        facet('access','Access',{subscription:'Subscription',free:'Free or ad-supported'})
      ]}),
      (local || active || failed) && D.jsx('span',{className:'text-[--muted]',children:status}),
      (failed || (manual || local) && query.hasNextPage) && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        if (failed && !query.data) return query.refetch();
        if (manual) setLimit(loading ? 0 : raw.length+1000);
        if ((local || failed) && !query.isFetching) query.fetchNextPage({cancelRefetch:false});
      },children:failed?'Retry page':loading?'Pause':query.isFetchingNextPage?'Loading…':'Load more'}),

    ]
  });
  return {items, controls, active, manual, local, failed, loading, key:JSON.stringify(prefs[0])};
}
