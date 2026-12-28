const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const vm = require('node:vm');
const assert = require('node:assert/strict');

const root = path.join(process.env.LOCALAPPDATA,'Programs','AIOStreams Desktop','current','web');
const html = path.join(root,'index.html');
const original = 'static/js/index.9d4b4b5d52.js';
const read = f => fs.readFileSync(f,'utf8');
const hash = s => crypto.createHash('sha256').update(s).digest('hex');
const index = read(html);
const current = index.match(/static\/js\/index\.9d4b4b5d52(?:\.filters-[a-f0-9]+)?\.js/)?.[0];
assert(current, 'Unsupported Desktop build. Nothing changed.');
const source = read(path.join(root,original));
assert.equal(hash(source),'71095d6633868e70a7e648ad48c49726e389f98658d707dcc2e79e3f22fc96a1');

function patch(code, start, end, query, items, enabled) {
  const from = code.indexOf(start);
  const to = code.indexOf(end,from);
  assert(from >= 0 && to > from);
  let body = code.slice(from,to);
  function replace(before,after) {
    assert.equal(body.split(before).length,2,before);
    body = body.replace(before,()=>after);
  }
  const raw = query+'.data?.pages.flatMap(e=>e.Items??[])??[]';
  replace(items+'='+raw,'extra=useAioFilters('+query+','+raw+','+enabled+'),'+items+'=extra.items');
  replace('yf(()=>{'+query+'.hasNextPage','yf(()=>{!extra.active&&'+query+'.hasNextPage');
  replace('"800px",[','"800px",[extra.active,');
  replace('children:[(0,D.jsx)("div",{"data-nav-start":!0','children:[extra.controls,(0,D.jsx)("div",{"data-nav-start":!0');
  replace('!'+query+'.isLoading&&!'+items+'.length','!extra.loading&&!'+query+'.isLoading&&!'+items+'.length');
  if (query === 'S') {
    replace('C=u||!S.hasNextPage','C=extra.active?void 0:u||!S.hasNextPage');
    replace('S.isError?', 'S.isError&&!S.data?');
  }
  return code.slice(0,from)+body+code.slice(to);
}

const discover = 'function CG(e){let t,{viewId';
const filters = read(path.join(__dirname,'filters.js'));
let code = patch(source,discover,'function CX(e)','S','I','!u');
code = patch(code,'function Tr(e){let{parentId','let Tl=[','s','r','true');
code = code.replace(discover,()=>filters+'\n'+discover);
new vm.Script(code);
const custom = original.replace('.js','.filters-'+hash(code).slice(0,12)+'.js');
const mode = process.argv[2] || 'install';
assert(['install','check','remove'].includes(mode));
const target = mode === 'remove' ? original : custom;
if (mode === 'check') assert.equal(current,custom);
if (mode === 'install' && !fs.existsSync(path.join(root,custom))) {
  fs.writeFileSync(path.join(root,custom),code,{flag:'wx'});
}
if (target === custom) assert.equal(hash(read(path.join(root,custom))),hash(code));
if (current !== target) {
  const temp = html+'.filters.tmp';
  fs.writeFileSync(temp,index.replace(current,target),{flag:'wx'});
  fs.renameSync(temp,html);
}
assert(read(html).includes('src="'+target+'"'));
if (current !== target && current !== original) fs.unlinkSync(path.join(root,current));
console.log('Verified Desktop startup script:',target);
