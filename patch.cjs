const {createHash} = require('node:crypto');
const {Script} = require('node:vm');
const assert = require('node:assert/strict');

const hash = text => createHash('sha256').update(text).digest('hex');

function unique(text, pattern, label) {
  const matches = [...text.matchAll(pattern)];
  assert(matches.length === 1, 'Unsupported Desktop layout: '+label);
  return matches[0];
}

// Only these two small components are fingerprinted. Preserve strings, field
// names and binding relationships while ignoring bundler symbol renaming.
function component(source, start, expected) {
  const tail = source.slice(start.index, start.index+12000);
  const body = tail.slice(0,tail.search(/}(?=function [\w$]+\(|let [\w$]+=)/)+1);
  assert(body.length > 0, 'Cannot isolate catalog component');
  const names = new Map();
  const shape = body.replace(/"(?:\\.|[^"\\])*"|[a-zA-Z_$][\w$]*/g,(word,offset)=>{
    if (word.startsWith('"') || word.length>3 || body[offset-1]==='.' ||
        body[offset+word.length]===':' && /[,{]/.test(body[offset-1])) return word;
    if (!names.has(word)) names.set(word,names.size);
    return '#'+names.get(word);
  });
  const fingerprint = hash(shape);
  assert(fingerprint===expected,'Unsupported catalog structure: '+fingerprint);
  return body;
}

function build(source, filters) {
  assert(!source.includes('useAioFilters'), 'Expected an unmodified application bundle');
  const discover = component(source, unique(source,/function ([\w$]+)\(e\)\{let t,\{viewId:a,genre:n,kind:i\}/g,'Discover'),'00fa325272ab8160f018669a67814c88908d79cd16dbee99370fd2f67313dfe7');
  const collection = component(source, unique(source,/function ([\w$]+)\(e\)\{let\{parentId:t,types:a,genre:n\}=e,\{client:i\}/g,'collections'),'278858e9a988e6a3fda4fb8b1111c0e1edd858556f4c69d150e52332245b571c');
  const react = unique(discover,/=([\w$]+)\.useMemo\(/g,'React')[1];
  const jsx = unique(discover,/return\(0,([\w$]+)\.jsx\)\(/g,'JSX')[1];
  const picker = unique(source,/function ([\w$]+)\(e\)\{let\{name:t,label:a,bare:n=!1,sections:i,value:s,onChange:r,className:l\}=e,\[o,d\]=([\w$]+)\.useState/g,'picker');
  const button = unique(source,/([\w$]+)=([\w$]+)\.forwardRef\(\(e,t\)=>\{let\{children:a,size:n,className:i,rounded:s=!1,contentWidth:r=!1,intent:l,leftIcon:o,rightIcon:d/g,'button');
  assert(picker[2]===react && button[2]===react && collection.includes('(0,'+jsx+'.jsxs)'), 'Inconsistent UI bindings');
  assert(button.index < source.indexOf(discover),'Unsupported UI initialization order');

  function patch(body, query, items, enabled) {
    function replace(before,after) {
      assert(body.split(before).length===2, 'Unexpected catalog code: '+before);
      body = body.replace(before,()=>after);
    }
    const raw = query+'.data?.pages.flatMap(e=>e.Items??[])??[]';
    replace(items+'='+raw,'extra=useAioFilters('+query+','+raw+','+enabled+'),'+items+'=extra.items');
    replace('(()=>{'+query+'.hasNextPage','(()=>{!extra.active&&'+query+'.hasNextPage');
    replace('"800px",[','"800px",[extra.active,');
    const grid = '(0,'+jsx+'.jsx)("div",{"data-nav-start":!0';
    replace('children:['+grid,'children:[extra.controls,'+grid);
    replace('!'+query+'.isLoading&&!'+items+'.length','!extra.loading&&!'+query+'.isLoading&&!'+items+'.length');
    if (query === 'S') {
      replace('C=u||!S.hasNextPage','C=extra.active?void 0:u||!S.hasNextPage');
      replace('S.isError?', 'S.isError&&!S.data?');
    }
    return body;
  }
  const bindings = [react,jsx,picker[1],button[1]].join(',');
  const hook = 'const useAioFilters=((F,D,fh,fR)=>{\n'+filters+
    '\nreturn useAioFilters;\n})('+bindings+');\n';
  const code = source.replace(discover,()=>hook+patch(discover,'S','I','!u'))
    .replace(collection,()=>patch(collection,'s','r','true'));
  new Script(code);
  return code;
}
module.exports = {build,hash};
