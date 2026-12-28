// Inserted into the Desktop library module, alongside its native controls.
function aioSelect(items, year, minimum, order) {
  const date = item => Number(item.ProductionYear || item.PremiereDate?.slice(0,4)) || 0;
  const rating = item => {
    const imdb = item.aiostreams?.ratings?.find(r => r.source?.toLowerCase() === 'imdb');
    return imdb ? imdb.value * 10 / (imdb.scale || 10) : Number(item.CommunityRating) || 0;
  };
  const seen = new Set();
  const result = items.filter(item => {
    if (item.Id && seen.has(item.Id)) return false;
    seen.add(item.Id);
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

function useAioFilters(query, raw, enabled) {
  const [year, changeYear] = F.useState('');
  const [minimum, changeMinimum] = F.useState('');
  const [order, changeOrder] = F.useState('');
  const [limit, setLimit] = F.useState(300);
  const active = enabled && !!(year || minimum || order);
  const items = active ? aioSelect(raw, year, minimum, order) : raw;
  const more = active && query.hasNextPage;
  const loading = more && raw.length < limit && !query.isError;
  F.useEffect(() => {
    if (loading && !query.isFetching) query.fetchNextPage({cancelRefetch:false});
  }, [loading, query.isFetching, query.fetchNextPage, raw.length]);

  function picker(name, label, values, value, change, suffix = '') {
    const options = [{value:'',label}, ...values.map(v => ({value:String(v),label:v+suffix}))];
    return D.jsx(fh,{name,label,bare:true,sections:[{options}],value,onChange:change},name);
  }
  const latest = new Date().getFullYear()+1;
  const controls = enabled && D.jsxs('div',{
    className:'flex flex-wrap items-center gap-2',
    children:[
      picker('year','Any year',Array.from({length:latest-1899},(_,i)=>latest-i),year,changeYear),
      picker('rating','Any rating',[9,8,7,6,5],minimum,changeMinimum,'+'),
      picker('catalog-order','Catalog order',['Top rated','Newest','Oldest','A-Z','Z-A'],order,changeOrder),
      active && D.jsx('span',{className:'text-[--muted]',children:
        items.length+' matches / '+raw.length+' loaded'+(more?' (partial)':'')}),
      more && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        setLimit(loading ? 0 : raw.length+1000);
        if (query.isError) query.fetchNextPage({cancelRefetch:false});
      },children:query.isError?'Retry page':loading?'Pause':'Load more'}),
      active && D.jsx(fR,{size:'xs',intent:'gray-basic',onClick:()=>{
        changeYear(''); changeMinimum(''); changeOrder(''); setLimit(300);
      },children:'Reset'})
    ]
  });
  return {items, controls, active, loading};
}
