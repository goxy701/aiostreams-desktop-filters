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
if (code.includes('function catalogServices(')) {
  const services = fs.readFileSync(path.join(__dirname,'services.js'),'utf8').replaceAll('\r\n','\n');
  assert(code.startsWith('(()=>{'+services));
  const get = code.match(/get\(e,t,a\)\{if\(\(e==='\/Items'.*?\}\)\}/)[0];
  const calls = [];
  const client = vm.runInNewContext(services+';({'+get+',request:()=>42})',{
    URLSearchParams,fetch:(url,opts)=>{
      calls.push(url);
      assert.equal(opts.credentials,'omit');
      assert.equal(opts.headers,undefined);
      return Promise.resolve({ok:true,json:()=>({results:[{id:123,title:'Example',release_date:'2024-01-01'}]})});
    }
  });
  assert.equal(client.get('/Items',{ParentId:'original'}),42);
  client.get('/Items',{ParentId:'local-movies-15',userId:'private'}).then(page=>{
    assert.equal(page.Items[0].Id,'a1120100000000007bffffffff000000');
    assert(!calls[0].includes('private'));
  });
  const selector = code.match(/Items:(catalogServices\(e\.Items.*?\.has\(e\.CollectionType\)\)\))/)[1];
  const set = selector.match(/([\w$]+)\.has/)[1];
  const select = Items => vm.runInNewContext(services+';'+selector,
    {e:{Items},[set]:new Set(['movies','tvshows'])});
  const pairs = ['Netflix','HBO Max','Disney Plus','Prime Video','Apple TV+'].flatMap(name =>
    ['movies','tvshows'].map(type=>({Id:name+type,Name:name+(type==='movies'?' Movies':' TV'),CollectionType:type})));
  const extras = ['Trending Movies','By Year','Drama','Action','By Language'].map(Name=>({Name,CollectionType:'movies'}));
  const rows = select([...extras,...pairs,pairs[0]]);
  assert.equal(rows.length,50);
  assert.equal(rows.filter(i=>i.Id.startsWith('local-')).length,40);
  assert.equal(new Set(rows.map(i=>i.Name)).size,25);
  for(const row of pairs) assert(rows.some(r=>r.Id===row.Id));
  assert.equal(new Set(rows.map(i=>i.Id)).size,50);
  assert.equal(rows.filter(i=>i.Name==='Disney+').length,2);
  assert.equal(select(extras).length,extras.length);
}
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
const scope = {localViews:new Map(),F,D:{jsx,jsxs:jsx},pM:()=>({}),u2:()=>query,yf:noop,fh:'picker',fR:'button',
  CO:'grid',uK:()=>({data:{Items:[{Id:'test',Name:'Example'}]}}),u6:()=>({}),
  e6:()=>({stock:false}),Cq:[],CT:()=>[],CP:()=>[{}],CV:[],CW:[{kind:'Movie',label:'Movies'}],
  CK:()=> 'Movie',e4:()=>false,u4:noop,uX:noop,eo:{get:noop,set:noop},a1:1,
  ff:'page',fg:'header',CD:'tabs',O:{R:{_:noop}},U:{x:noop}};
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
  assert.deepEqual(Array.from(grid.children.items),items);
  controls.children[1].onChange('8');
  const [filtered,result]=draw();
  assert.equal(result.children.items.length,1);
  assert.equal(calls,1);
  filtered.children[4].onClick();
  draw();
  assert.equal(calls,1);
  query.isError=true;
  const retry = draw()[0].children[4];
  assert.equal(retry.children,'Retry page');
  retry.onClick();
  assert.equal(calls,2);
  query.isError=false;
  query.isFetching=true;
  draw();
  assert.equal(calls,2);
  query.isFetching=false;
  filtered.children[5].onClick();
  assert.deepEqual(Array.from(draw()[1].children.items),items);
}
console.log('Both grids, sorting, filtering, paging, pause and reset passed.');
