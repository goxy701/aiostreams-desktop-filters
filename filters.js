// Inserted into the Desktop library module, alongside its native controls.
function aioSelect(items, year, minimum, order) {
  const date = item => Number(item.ProductionYear || item.PremiereDate?.slice(0,4)) || 0;
  const rating = item => {
    const imdb = item.aiostreams?.ratings?.find(r => r.source?.toLowerCase() === 'imdb');
    return imdb ? imdb.value * 10 / (imdb.scale || 10) : Number(item.CommunityRating) || 0;
  };
  const result = aioUnique(items).filter(item => {
    return (!year || date(item) === +year) && rating(item) >= +minimum;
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
  const [[year, minimum, order], update] = prefs;
  const [limit, setLimit] = F.useState(300);
  const local = localViews.has(parent);
  const active = enabled && !!(year || minimum || order);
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
  const latest = new Date().getFullYear()+1;
  const status = failed ? 'Could not load titles' : query.isLoading ? 'Loading…' :
    local ? items.length+' shown'+(last?.aioLimited?' · Page limit reached. Narrow by year or rating.':
      query.hasNextPage?' · '+last.TotalRecordCount.toLocaleString()+' results'+(last.TotalRecordCount>1999?' · first 1,999 available':''):'') :
    items.length+' matches / '+raw.length+' loaded'+(query.hasNextPage?' (partial)':'');
  const controls = enabled && D.jsxs('div',{
    className:'flex flex-wrap items-center gap-2',
    children:[
      picker('year','Any year',Array.from({length:latest-1887},(_,i)=>latest-i),0),
      picker('rating',local?'IMDb rating':'Any rating',[9,8,7,6,5],1,'+'),
      picker('catalog-order','Catalog order',['Top rated','Newest','Oldest','A-Z','Z-A'],2),
      (local || active || failed) && D.jsx('span',{className:'text-[--muted]',children:status}),
      (failed || (manual || local) && query.hasNextPage) && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        if (failed && !query.data) return query.refetch();
        if (manual) setLimit(loading ? 0 : raw.length+1000);
        if ((local || failed) && !query.isFetching) query.fetchNextPage({cancelRefetch:false});
      },children:failed?'Retry page':loading?'Pause':query.isFetchingNextPage?'Loading…':'Load more'}),
      active && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        update(['','','']); setLimit(300);
      },children:'Reset'}),
      showAll && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:showAll,children:'All services'})
    ]
  });
  return {items, controls, active, manual, local, failed, loading, key:prefs[0].join('|')};
}
