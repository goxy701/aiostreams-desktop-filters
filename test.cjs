const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');

// Run the actual installed components with text-only substitutes for Desktop's hooks.
const web = process.argv[2] || path.join(process.env.LOCALAPPDATA,'Programs','AIOStreams Desktop','current','web');
const relative = fs.readFileSync(path.join(web,'index.html'),'utf8').match(/static\/js\/index\.[\w.-]+\.filters-\w+\.js/)?.[0];
assert(relative,'Install the patch before running grid tests');
const stock = fs.readFileSync(path.join(web,relative.replace(/\.filters-\w+\.js$/,'.js')),'utf8');
const hash = text => require('node:crypto').createHash('sha256').update(text).digest('hex');
const nightly = hash(stock) === "f7b3402fda90bdda2495dd624deb76d3733b3c735b7e0b697ae07240055cb065";
assert(nightly || ["4c15b0a5a7e06fcea2709b7c1c02e302787535bb819e6333b8904c297d894b83",
  '71095d6633868e70a7e648ad48c49726e389f98658d707dcc2e79e3f22fc96a1',
  'f3700b602c1399396fba06530f52823dbadc33aa2ae50417a4ee8b7bf068384a'].includes(hash(stock)),
  'The mock grid tests require a reference Desktop build.');
const code = fs.readFileSync(path.join(web,relative),'utf8');
assert(relative.endsWith('.filters-'+hash(code).slice(0,12)+'.js'));
new vm.Script(code);
const services = fs.readFileSync(path.join(__dirname,'services.js'),'utf8').replaceAll('\r\n','\n')
  .replace('/*providers*/[]',fs.readFileSync(path.join(__dirname,'providers.json'),'utf8').replaceAll('\r\n','\n').trim());
assert(code.startsWith('(()=>{'+services));
const get = code.match(/get\(e,t,a\)\{if\(\(e==='\/Items'.*?\}\)\}/)[0];
const urls = [];
const local = vm.runInNewContext(services+';({localProviders,aioGenres,aioCountries,localViews,aioUnique,localTitle,client:{'+get+',request:()=>42}})',{
  fetch:async(url,opts)=>{
    urls.push(url);
    assert.equal(opts.credentials,'omit');
    assert.equal(opts.headers,undefined);
    return {ok:true,json:async()=>({totalCount:500,pageInfo:{hasNextPage:true},edges:[
      {node:{content:{externalIds:{tmdbId:"123"},title:'Example',originalReleaseYear:2024,scoring:{imdbScore:8},genres:[{shortName:'cmy'}]}}},
      {node:{content:{externalIds:{},title:'No IDs'}}}
    ]})};
  }
});
assert.equal(local.client.get('/Items',{ParentId:'original'}),42);
local.client.get('/Items',{ParentId:'local-movies-all',userId:'private',Genres:['2024','7','Top rated'],StartIndex:20,Limit:60}).then(page=>{
  assert.equal(page.Items[0].Id,'a1120100000000007bffffffff000000');
  assert.equal(page.aioNext,22);
  assert.equal(urls[0],'http://127.0.0.1:47691/aiocatalog/movies/all/2024/7/IMDB_SCORE/20/60');
});
local.client.get('/Items',{ParentId:'local-movies-all',Genres:['2020s','7','',{genre:'act',service:'15'}]}).then(page=>{
  assert.equal(page.Items.length,0);
  assert.equal(page.aioNext,2);
  assert(urls[1].endsWith('/movies/15/0/7/POPULAR/0/60?genre=act&decade=2020'));
});
const selector = code.match(/Items:(catalogServices\(e\.Items.*?\.has\(e\.CollectionType\)\)\))/)[1];
const set = selector.match(/([\w$]+)\.has/)[1];
const select = Items => vm.runInNewContext(services+';'+selector,{e:{Items},[set]:new Set(['movies','tvshows'])});
const pairs = ['Netflix','HBO Max','Disney Plus','Prime Video','Apple TV+'].flatMap(name =>
  ['movies','tvshows'].map(type=>({Id:name+type,Name:name+(type==='movies'?' Movies':' TV'),CollectionType:type})));
const extras = ['Trending Movies','By Year','Drama','Action','By Language'].map(Name=>({Name,CollectionType:'movies'}));
const rows = select([...extras,...pairs,pairs[0]]);
assert.equal(rows.length,52);
assert.equal(rows.filter(i=>i.Id.startsWith('local-')).length,42);
assert.equal(rows[0].Name,'All Movies');
assert.equal(rows[1].Name,'All TV Shows');
for(const row of pairs) assert(rows.some(r=>r.Id===row.Id));
assert.equal(new Set(rows.map(i=>i.Id)).size,52);
assert.equal(rows.filter(i=>i.Name==='Disney+').length,2);
assert.equal(select(extras).length,extras.length);
assert.equal(select(pairs).length,52);
assert.equal(local.aioUnique([
  {Id:'1',Name:'Dune',Type:'Movie',ProviderIds:{Tmdb:'1',Imdb:'tt0000001'}},
  {Id:'2',Name:'Dune',Type:'Movie',ProviderIds:{Tmdb:'1'}},
  {Id:'3',Name:'Dune',Type:'Movie',ProviderIds:{Tmdb:'2'}},
  {Id:'4',Name:'Dune',Type:'Series',ProviderIds:{Tmdb:'1'}}
]).length,3);
const part = (a,b) => code.slice(code.indexOf(a),code.indexOf(b,code.indexOf(a)));
const items = [
  {Id:'1',Name:'Zulu',ProductionYear:2022,CommunityRating:7},
  {Id:'2',Name:'Alpha',ProductionYear:2023,aiostreams:{ratings:[{source:'imdb',value:85,scale:100}]}},
  {Id:'3',Name:'Beta'}, {Id:'1',Name:'Zulu'}
];
let calls = 0;
const query = {data:{pages:[{Items:items}]},hasNextPage:true,fetchNextPage:()=>calls++};
const jsx = (type,props)=>({type,...props});
const noop = ()=>{};
const state = [];
let cursor;
const F = {useState(initial){
  const i=cursor++;
  return [state[i]??initial,v=>state[i]=v];
},useEffect:fn=>fn(),useMemo:fn=>fn()};
const scope = {...local,F,D:{jsx,jsxs:jsx},pM:()=>({}),u2:()=>query,yf:noop,fh:'picker',fR:'button',
  CO:'grid',uK:()=>({data:{Items:[{Id:'test',Name:'Example'}]}}),u6:()=>({}),
  e6:()=>({stock:false}),Cq:[],CT:()=>[],CP:()=>[{}],CV:[],CW:[{kind:'Movie',label:'Movies'}],
  CK:()=> 'Movie',e4:()=>false,u4:noop,uX:noop,eo:{get:noop,set:noop},a1:1,
  ff:'page',fg:'header',CB:'picker',CD:'tabs',O:{R:{_:noop}},U:{x:noop}};
if (nightly) Object.assign(scope,{
  pA:scope.pM,uX:scope.uK,u9:scope.u6,CH:scope.Cq,CL:scope.CT,CO:scope.CP,CY:scope.CV,
  CG:scope.CW,CQ:scope.CK,u8:noop,u5:scope.u2,uZ:noop,yb:noop,z:scope.O,fv:'page',fb:'header',
  CU:'tabs',CV:'grid',fg:'picker',fC:'button'
});
vm.runInNewContext(nightly ?
  part('const useAioFilters=', 'function C0(e)')+part('function Tu(e){let{parentId','let Tc=[') :
  part('const useAioFilters=', 'function CX(e)')+
  part('function Tr(e){let{parentId','let Tl=['),scope);
vm.runInNewContext(part('function aioSelect(', 'function useAioFilters('),scope);
const ids = (order,year='',min='') => Array.from(scope.aioSelect(items,year,min,order),x=>x.Id).join('');
assert.equal(ids('', '2020s'),'12');
assert.equal(ids('Newest'),'213');
assert.equal(ids('Oldest'),'123');
assert.equal(ids('A-Z'),'231');
assert.equal(ids('Z-A'),'132');
assert.equal(ids('Top rated'),'213');
assert.equal(ids('',2023,8),'2');
assert.equal(ids('',2022,8),'');
for (const render of [()=>(nightly?scope.CZ:scope.CG)({viewId:'test'}).children.children[1],()=>(nightly?scope.Tu:scope.Tr)({parentId:'test'})]) {
  state.length=0;
  calls=0;
  const draw=()=>{cursor=0;return render().children};
  const [controls,grid]=draw();
  assert.deepEqual(Array.from(grid.children.items),items.slice(0,3));
  controls.children[3].onChange('8');
  const [filtered,result]=draw();
  assert.equal(result.children.items.length,1);
  assert.equal(calls,1);
  filtered.children[10].onClick();
  draw();
  assert.equal(calls,1);
  query.isError=true;
  const retry = draw()[0].children[10];
  assert.equal(retry.children,'Retry page');
  retry.onClick();
  assert.equal(calls,2);
  query.isError=false;
  query.isFetching=true;
  draw();
  assert.equal(calls,2);
  query.isFetching=false;
  filtered.children[6].onClick();
  assert.deepEqual(Array.from(draw()[1].children.items),items.slice(0,3));
}
for(const parent of ['local-movies-all','local-tvshows-all']) {
  state.length=0;
  let options;
  const useItems=(id,opts)=>{options=opts;return {...query,data:{pages:[{Items:items,TotalRecordCount:930}]}}};
  scope.u5=scope.u2=useItems;
  scope.uX=scope.uK=()=>({data:{Items:rows}});
  const draw=()=>{cursor=0;return (nightly?scope.CZ:scope.CG)({viewId:parent}).children.children[1].children};
  draw()[0].children[2].onChange('2023');
  draw()[0].children[3].onChange('8');
  draw()[0].children[4].onChange('Top rated');
  const [controls,grid]=draw();
  assert.deepEqual(Array.from(options.genre),['2023','8','Top rated']);
  assert.equal(grid.children.items.length,1);
  assert.equal(controls.children[10].children,'Load more');
  controls.children[0].onChange('act');
  draw()[0].children[1].onChange('15');
  draw()[0].children[5].onClick();
  const more=()=>draw()[0].children[8].children;
  more()[0].onChange('hrr');
  more()[1].onChange('GB');
  more()[2].onChange(parent.includes('movies')?'PG-13':'TV-14');
  more()[3].onChange('30-59');
  more()[4].onChange('1000');
  more()[5].onChange('subscription');
  draw();
  assert.equal(options.genre[3].genre,'act');
  assert.equal(options.genre[3].service,'15');
  assert.equal(options.genre[3].exclude,'hrr');
  assert.equal(options.genre[3].access,'subscription');
  assert.equal(Object.keys(options.genre[3]).length,8);
  draw()[0].children[6].onClick();
  assert.equal(draw()[1].children.items.length,3);
}
let destination;
scope.fm=scope.fd="";
scope.pR=scope.p_=id=>{destination=id};
scope.pp=scope.pc=id=>id;
scope.CQ=scope.CK=item=>item?.CollectionType==='tvshows'?'Series':'Movie';
scope.CG=nightly?[{kind:'Movie'},{kind:'Series'}]:scope.CG;
scope.CW=nightly?scope.CW:[{kind:'Movie'},{kind:'Series'}];
for (const type of ['movies','tvshows']) {
  state.length=0;
  cursor=0;
  const result=(nightly?scope.CZ:scope.CG)({viewId:'local-'+type+'-15'});
  const button=result.children.children[1].children[0].children[7];
  assert.equal(button.children,'All services');
  button.onClick();
  assert.equal(destination,'local-'+type+'-all');
}
console.log('Both grids, All navigation, deduplication, filters, paging, pause and reset passed.');
