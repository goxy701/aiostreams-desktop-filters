// Windows Script Host. Run with cscript for setup, wscript for scheduled checks.
var files = new ActiveXObject("Scripting.FileSystemObject");
var shell = new ActiveXObject("WScript.Shell");
var folder = files.GetParentFolderName(WScript.ScriptFullName);
var command = WScript.Arguments(0);
function quote(value) { return '"' + value + '"'; }

if (command === "run") {
  var runtime = files.OpenTextFile(folder + "\\runtime.txt", 1, false, -1);
  var node = runtime.ReadLine();
  runtime.Close();
  WScript.Quit(shell.Run(quote(node) + " " + quote(folder + "\\setup.cjs") + " repair", 0, true));
}

var service = new ActiveXObject("Schedule.Service");
service.Connect();
var root = service.GetFolder("\\");
var network = new ActiveXObject("WScript.Network");
var user = network.UserDomain + "\\" + network.UserName;
var name = "AIOStreams Desktop Filters - " + network.UserName;
var args = "//B //NoLogo " + quote(folder + "\\task.js") + " run";
var existing = null;
try { existing = root.GetTask(name); }
catch (e) { if ((e.number & 65535) !== 2) throw e; }
if (existing && existing.Definition.Actions.Item(1).Arguments !== args)
  throw new Error("Task name already in use by another program");

if (command === "remove") {
  if (existing) {
    root.DeleteTask(name, 0);
    WScript.Echo("Removed " + name);
  }
} else if (command === "status") {
  if (!existing || !existing.Enabled) throw new Error("Automatic repair is disabled");
  WScript.Echo(name + " | last result " + existing.LastTaskResult + " | next " + existing.NextRunTime);
} else if (command === "install") {
  var task = service.NewTask(0);
  task.RegistrationInfo.Description = "Check local AIOStreams Desktop catalog filters after updates. No downloads.";
  task.Principal.UserId = user;
  task.Principal.LogonType = 3; // Interactive token, no stored password.
  task.Principal.RunLevel = 0;
  task.Settings.DisallowStartIfOnBatteries = false;
  task.Settings.StopIfGoingOnBatteries = false;
  task.Settings.MultipleInstances = 2;
  task.Settings.ExecutionTimeLimit = "PT1M";
  var timer = task.Triggers.Create(1);
  var now = new Date();
  function pad(n) { return n < 10 ? "0"+n : String(n); }
  timer.StartBoundary = now.getFullYear()+"-"+pad(now.getMonth()+1)+"-"+pad(now.getDate())+"T"+
    pad(now.getHours())+":"+pad(now.getMinutes())+":00";
  timer.Repetition.Interval = "PT1M";
  var action = task.Actions.Create(0);
  action.Path = shell.ExpandEnvironmentStrings("%SystemRoot%\\System32\\wscript.exe");
  action.WorkingDirectory = folder;
  action.Arguments = args;
  var registered = root.RegisterTaskDefinition(name,task,6,user,null,3);
  registered.Run(null);
  for (var i=0; i<100; i++) {
    WScript.Sleep(100);
    if (!files.FileExists(folder+"\\pending")) break;
  }
  if (files.FileExists(folder+"\\pending"))
    throw new Error("Windows could not verify automatic repair. Check Task Scheduler.");
  WScript.Echo("Verified " + name);
} else throw new Error("Unknown action");
