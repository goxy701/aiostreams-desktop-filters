const fs = require('node:fs');
const path = require('node:path');
const {execFileSync} = require('node:child_process');
const {apply,root,atomic} = require('./install.cjs');
const home = path.join(process.env.LOCALAPPDATA,'Programs','AIOStreams Desktop Filters');
const local = name => path.join(home,name);
const files = ['setup.cjs','install.cjs','filters.js','patch.cjs','task.js','README.md','Filters.cmd'];
const task = command => execFileSync(path.join(process.env.SystemRoot,'System32','cscript.exe'),
  ['//NoLogo',local('task.js'),command],{stdio:'inherit',windowsHide:true});
const status = local('status.txt');
const enabled = local('enabled');
const pending = local('pending');
const marker = local('managed-by-aio-filters');

function report(message) {
  if (!fs.existsSync(status) || !fs.readFileSync(status,'utf8').endsWith(' | '+message)) {
    atomic(status,new Date().toISOString()+' | '+message,()=>{});
  }
}

function main(command) {
  if (command==='repair') {
    if (!fs.existsSync(enabled)) return;
    try {
      report(apply(root,'install',()=>fs.existsSync(enabled)));
      fs.rmSync(pending,{force:true});
    } catch (e) {
      report('Repair skipped | '+e.message);
      process.exitCode=1;
    }
    return;
  }
  if (command==='status') {
    if (fs.existsSync(status)) console.log(fs.readFileSync(status,'utf8'));
    if (!fs.existsSync(enabled)) throw new Error('Automatic repair is off.');
    task('status');
    console.log(apply(root,'check'));
    return;
  }
  if (command==='remove') {
    if (!fs.existsSync(marker)) {
      console.log('No managed installation found.');
      return;
    }
    fs.rmSync(enabled,{force:true});
    if (fs.existsSync(local('task.js'))) task('remove');
    const html = path.join(root,'index.html');
    if (fs.existsSync(html) && fs.readFileSync(html,'utf8').includes('.filters-'))
      console.log(apply(root,'remove'));
    for (const name of [...files,'status.txt','pending','runtime.txt']) {
      fs.rmSync(local(name),{force:true});
    }
    if (process.execPath.toLowerCase()!==local('node.exe').toLowerCase())
      fs.rmSync(local('node.exe'),{force:true});
    fs.rmSync(marker);
    console.log('Automatic repair is off. Reopen Desktop to use the original catalog.');
    return;
  }
  if (command!=='install') throw new Error('Choose install, status or remove.');
  if (Number(process.versions.node.split('.')[0])<22) throw new Error('Use Node.js 22 or newer.');
  if (fs.existsSync(home) && !fs.existsSync(marker) && fs.readdirSync(home).length)
    throw new Error('Install folder already contains unmanaged files. Choose a clean installation.');
  const message = apply(root);
  console.log(message);
  fs.mkdirSync(home,{recursive:true});
  fs.writeFileSync(marker,'AIOStreams Desktop Filters');
  fs.rmSync(enabled,{force:true});
  for (const name of files) {
    const src = path.join(__dirname,name);
    if (src!==local(name)) atomic(local(name),fs.readFileSync(src,'utf8'),()=>{});
  }
  // A versioned WindowsApps runtime may vanish on an unrelated app update.
  let runtime = process.execPath;
  if (/\\WindowsApps\\/i.test(runtime)) {
    runtime = local('node.exe');
    fs.copyFileSync(process.execPath,runtime);
  }
  execFileSync(runtime,['--version'],{windowsHide:true});
  fs.writeFileSync(local('runtime.txt'),'\uFEFF'+runtime+'\r\n','utf16le');
  fs.writeFileSync(pending,'Awaiting Task Scheduler verification');
  fs.writeFileSync(enabled,'Automatic repair enabled');
  try {
    task('install');
  } catch (e) {
    fs.rmSync(enabled,{force:true});
    console.error('The patch is installed but automatic repair is off. See README.md.');
    throw e;
  }
  console.log('Automatic repair enabled. Fully reopen Desktop to load changes.');
}

try { main(process.argv[2]); }
catch(e) { console.error(e.message); process.exitCode=1; }
