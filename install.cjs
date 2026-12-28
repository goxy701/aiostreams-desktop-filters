const fs = require('node:fs');
const path = require('node:path');
const {randomUUID} = require('node:crypto');
const assert = require('node:assert/strict');
const {build,hash} = require('./patch.cjs');
const root = path.join(process.env.LOCALAPPDATA,'Programs','AIOStreams Desktop','current','web');
const read = file => fs.readFileSync(file,'utf8');

function atomic(file, text, validate) {
  const tmp = file+'.'+randomUUID()+'.tmp';
  try {
    fs.writeFileSync(tmp,text,{flag:'wx'});
    assert(read(tmp)===text,'Incomplete write');
    validate();
    fs.renameSync(tmp,file);
  } finally {
    fs.rmSync(tmp,{force:true});
  }
}

function apply(web, mode='install', enabled=()=>true) {
  assert(['install','check','remove'].includes(mode),'Unknown action');
  const html = path.join(web,'index.html');
  const index = read(html);
  const matches = [...index.matchAll(/<script\b[^>]*?\bsrc=["']((?:\.\/)?static\/js\/index\.([a-zA-Z0-9_-]+)(?:\.filters-[a-f0-9]{12})?\.js)["'][^>]*>/g)];
  assert(matches.length===1 && !/\bintegrity\s*=/i.test(matches[0][0]),'Unsupported startup page');
  const [tag,current,version] = matches[0];
  const original = current.replace(/\.filters-[a-f0-9]{12}\.js$/,'.js');
  const file = relative => path.join(web,relative);
  const source = read(file(original));
  assert(source.length>10000,'Incomplete Desktop bundle');
  function unchanged() {
    assert(enabled(),'Automatic repair disabled');
    assert(read(html)===index && read(file(original))===source, 'Desktop changed while checking. Retry later.');
  }
  let target = original;
  if (mode!=='remove') {
    const filters = read(path.join(__dirname,'filters.js')).replaceAll('\r\n','\n');
    const code = build(source,filters);
    target = original.replace(/\.js$/,'.filters-'+hash(code).slice(0,12)+'.js');
    const valid = fs.existsSync(file(target)) && read(file(target))===code;
    if (mode==='check') assert(valid && current===target,'Repair needed');
    if (!valid) atomic(file(target),code,unchanged);
  }
  if (current!==target) {
    const next = index.replace(tag,()=>tag.replace(current,target));
    atomic(html,next,unchanged);
    assert(read(html)===next,'Startup verification failed');
    if (current!==original) fs.rmSync(file(current),{force:true});
  }
  return (target===original?'Original':'Active')+' | bundle '+version+' | '+path.basename(target);
}

if (require.main===module) {
  try { console.log(apply(root,process.argv[2])); }
  catch (error) { console.error(error.message); process.exitCode=1; }
}
module.exports={apply,root,atomic};
