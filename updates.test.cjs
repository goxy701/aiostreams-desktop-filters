const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {root,apply,atomic} = require('./install.cjs');
const tmp = fs.mkdtempSync(path.join(require('node:os').tmpdir(),'aio-filters-'));
const file = name => path.join(tmp,name);
const html = file('index.html');
const read = name => fs.readFileSync(name,'utf8');
const current = () => file(read(html).match(/src="([^"]+)"/)[1]);
const original = fs.readdirSync(path.join(root,'static/js')).find(n=>/^index\.[\w-]+\.js$/.test(n));
const source = read(path.join(root,'static/js',original));
function upgrade(name, bundle) {
  const relative = 'static/js/index.'+name+'.js';
  fs.writeFileSync(file(relative),bundle);
  fs.writeFileSync(html,'<script defer src="'+relative+'"></script>\n<!-- unrelated markup -->');
}
try {
  fs.mkdirSync(file('static/js'),{recursive:true});
  upgrade('first',source);
  const stock = read(html);
  assert.throws(()=>apply(tmp,'install',()=>false),/disabled/);
  assert.equal(read(html),stock);
  fs.writeFileSync(html,stock.replace('defer','integrity="protected"'));
  assert.throws(()=>apply(tmp),/Unsupported startup/);
  fs.writeFileSync(html,stock);
  apply(tmp);
  const installed = read(html);
  const patched = read(current());
  assert(patched.includes('useAioFilters'));
  assert.equal(read(file('static/js/index.first.js')),source);
  apply(tmp);
  assert.equal(read(html),installed);
  fs.unlinkSync(current());
  assert.throws(()=>apply(tmp,'check'),/Repair needed/);
  apply(tmp);
  assert.equal(read(current()),patched);
  fs.writeFileSync(current(),'truncated');
  apply(tmp);
  assert.equal(read(current()),patched);
  apply(tmp,'remove');
  assert.equal(read(html),stock);

  const renamed = source.replaceAll(/\bCG\b/g,'QJ8').replaceAll(/\bTr\b/g,'QW9')
    .replaceAll(/\bfh\b/g,'QP8').replaceAll(/\bfR\b/g,'QP7')
    .replaceAll(/\byf\b/g,'QY8').replaceAll(/\bu2\b/g,'Qz7');
  upgrade('second',renamed);
  apply(tmp);
  assert(read(current()).includes('})(F,D,QP8,QP7)'));
  apply(tmp,'check');
  upgrade('third',source.replace('viewId:a,genre:n,kind:i','viewId:a,other:n,kind:i'));
  const changed = read(html);
  assert.throws(()=>apply(tmp),/Unsupported/);
  assert.equal(read(html),changed);
  upgrade('fourth',source.replace('800px",[I.length','900px",[I.length'));
  assert.throws(()=>apply(tmp),/Unsupported/);
  upgrade('broken',source+'{');
  assert.throws(()=>apply(tmp),SyntaxError);
  const before = read(html);
  assert.throws(()=>atomic(html,'test',()=>{throw Error('update in progress')}),/in progress/);
  assert.equal(read(html),before);
  assert(!fs.readdirSync(tmp).some(n=>n.endsWith('.tmp')));
  console.log('Install, reinstall, missing/damaged files, rollback, renamed bundles, incompatible builds and interrupted writes passed.');
} finally {
  fs.rmSync(tmp,{recursive:true,force:true});
}
