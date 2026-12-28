using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

[assembly: AssemblyTitle("AIOStreams Desktop Filters (unofficial)")]
[assembly: AssemblyVersion("0.3.4.0")]

class Filters {
    static readonly string Programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
    public static readonly string Desktop = Path.Combine(Programs,"AIOStreams Desktop","current");
    static readonly string Web = Path.Combine(Desktop,"web");
    static readonly string Home = Path.Combine(Programs,"AIOStreams Desktop Filters");
    static string Local(string name) { return Path.Combine(Home,name); }
    static readonly string Exe = Local("DesktopFilters.exe");
    static readonly string Self = Assembly.GetExecutingAssembly().Location;
    static readonly string Marker = Local("managed-by-aio-filters");
    static readonly string Pending = Local("pending");
    static readonly string Enabled = Local("enabled");
    static readonly string Status = Local("status.txt");
    static readonly string TaskName = "AIOStreams Desktop Filters - "+Environment.UserName;
    internal static bool Installed { get { return File.Exists(Marker); } }
    internal static bool RunningInstalled { get { return Self.Equals(Exe,StringComparison.OrdinalIgnoreCase); } }
    internal static bool HasDesktop { get { return File.Exists(Path.Combine(Web,"index.html")); } }
    internal static string InstallPath { get { return Home; } }
    internal static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

    static void Schedule(string mode) {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
        service.Connect();
        dynamic root = service.GetFolder("\\");
        dynamic existing = null;
        try { existing = root.GetTask(TaskName); }
        catch (COMException e) { if ((e.ErrorCode & 65535)!=2) throw; }
        catch (FileNotFoundException) {}
        if (existing!=null) {
            dynamic old = existing.Definition.Actions[1];
            bool legacy = old.Arguments=="//B //NoLogo \""+Local("task.js")+"\" run";
            Catalog.Require(legacy || (old.Path==Exe && (old.Arguments=="repair" || old.Arguments=="watch")),"A different scheduled task uses this name.");
            if ((mode=="pause" || mode=="remove") && old.Arguments=="watch") {
                existing.Stop(0);
                for (int i=0;i<100 && existing.State==4;i++) Thread.Sleep(25);
            }
            if (mode=="remove") root.DeleteTask(TaskName,0);
            if (mode=="check") {
                Catalog.Require(existing.Enabled && !legacy && old.Arguments=="watch" && existing.State==4,"Run setup to enable automatic repair.");
                Console.WriteLine("Update watcher running | next backup check {0}",(DateTime)existing.NextRunTime);
            }
        } else if (mode=="check") throw new InvalidOperationException("Automatic repair is off.");
        if (mode!="install") return;
        string user = WindowsIdentity.GetCurrent().Name;
        dynamic task = service.NewTask(0);
        task.RegistrationInfo.Description = "Restore Desktop filters and serve public JustWatch catalog pages to Desktop on loopback.";
        task.Principal.UserId = user;
        task.Principal.LogonType = 3;
        task.Principal.RunLevel = 0;
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.MultipleInstances = 2;
        task.Settings.ExecutionTimeLimit = "PT0S";
        task.Settings.AllowDemandStart = true;
        task.Settings.StartWhenAvailable = true;
        dynamic login = task.Triggers.Create(9);
        login.UserId = user;
        dynamic timer = task.Triggers.Create(1);
        timer.StartBoundary = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
        timer.Repetition.Interval = "PT1M";
        dynamic action = task.Actions.Create(0);
        action.Path = Exe;
        action.Arguments = "watch";
        action.WorkingDirectory = Home;
        dynamic saved = root.RegisterTaskDefinition(TaskName,task,6,user,null,3);
        saved.Run(null);
        for (int i=0; i<100 && File.Exists(Pending); i++) Thread.Sleep(100);
        Catalog.Require(!File.Exists(Pending),"Task verification failed. Check Task Scheduler and status.txt.");
    }

    static void Report(string message) {
        if (!File.Exists(Status) || !File.ReadAllText(Status).EndsWith(" | "+message))
            File.WriteAllText(Status,DateTime.UtcNow.ToString("u")+" | "+message);
    }
    static void CleanupLegacy() {
        string runtime = Local("runtime.txt");
        if (!File.Exists(runtime) || !File.Exists(Local("task.js"))) return;
        if (File.ReadAllText(runtime).Trim()==Local("node.exe")) File.Delete(Local("node.exe"));
        foreach (string file in new[]{"runtime.txt","setup.cjs","install.cjs","filters.js","patch.cjs","task.js","README.md","Filters.cmd"})
            File.Delete(Local(file));
    }
    internal static void Install(Action<string> progress) {
        progress("Checking Desktop and applying catalog filters");
        Catalog.Require(!Directory.Exists(Home) || File.Exists(Marker) || Directory.GetFileSystemEntries(Home).Length==0,
                        "The helper folder already contains unmanaged files.");
        string message = Catalog.Apply(Web,"install",()=>true);
        Console.WriteLine(message);
        Directory.CreateDirectory(Home);
        File.WriteAllText(Marker,"AIOStreams Desktop Filters");
        progress("Installing automatic repair");
        try {
            Schedule("pause");
            if (!RunningInstalled)
                Catalog.Write(Exe,File.ReadAllBytes(Self),()=>{});
            File.WriteAllText(Pending,"Waiting for Windows");
            File.WriteAllText(Enabled,"Automatic repair enabled");
            progress("Verifying the Windows task");
            Schedule("install");
        } catch (Exception e) {
            File.Delete(Enabled);
            throw new InvalidOperationException("Filters installed, but automatic repair is off. "+e.Message,e);
        }
        progress("Adding the Start menu shortcut");
        WindowsInstall.Register(Exe);
        CleanupLegacy();
        Console.WriteLine("Verified automatic repair. Fully reopen Desktop to load the filters.");
    }
    internal static bool Routed { get { return File.Exists(Local("Programs.lnk.dat")) || File.Exists(Local("DesktopDirectory.lnk.dat")); } }
    internal static void RouteLinks() {
        Catalog.Require(Installed && File.Exists(Exe),"Install filters first.");
        Starter.DesktopLink(Starter.Load());
        WindowsInstall.StarterLinks(Exe,"enable");
        Catalog.Require(Routed,"No standard Desktop or Start menu shortcuts found.");
    }
    internal static void RestoreLinks() { WindowsInstall.StarterLinks(Exe,"restore"); }
    internal static void Remove() {
        if (!File.Exists(Marker)) { Console.WriteLine("No managed install found."); return; }
        File.Delete(Enabled);
        Schedule("remove");
        string html = Path.Combine(Web,"index.html");
        if (File.Exists(html) && File.ReadAllText(html).Contains(".filters-"))
            Console.WriteLine(Catalog.Apply(Web,"remove",()=>true));
        CleanupLegacy();
        File.Delete(Pending);
        File.Delete(Status);
        RestoreLinks();
        WindowsInstall.Unregister(Exe);
        if (RunningInstalled) {
            // Windows keeps a running executable locked until the wizard exits.
            Environment.CurrentDirectory=Path.GetTempPath();
            File.Move(Exe,Path.Combine(Path.GetTempPath(),"DesktopFilters-"+Guid.NewGuid()+".tmp"));
        } else File.Delete(Exe);
        File.Delete(Marker);
        try {
            if (Directory.GetFileSystemEntries(Home).Length==0) Directory.Delete(Home);
        } catch (IOException) { /* A shell can still have the empty folder open. */ }
        Console.WriteLine("Filters and automatic repair removed. Reopen Desktop. Any online profiles are unchanged.");
    }
    internal static string Check() {
        Schedule("check");
        Catalog.Require(File.Exists(Enabled),"Automatic repair is off.");
        return Catalog.Apply(Web,"check",()=>true);
    }

    // Velopack moves a complete directory into place before starting Desktop.
    // Watch its parent so no handle inside current prevents the swap.
    internal static void Watch(string root,Func<bool> enabled,Func<int> repair) {
        using (var changed=new AutoResetEvent(false))
        using (var watcher=new FileSystemWatcher(root,"current")) {
            watcher.NotifyFilter=NotifyFilters.DirectoryName;
            watcher.Created+=(s,e)=>changed.Set();
            watcher.Renamed+=(s,e)=>{ if (String.Equals(e.Name,"current",StringComparison.OrdinalIgnoreCase)) changed.Set(); };
            watcher.Error+=(s,e)=>changed.Set();
            watcher.EnableRaisingEvents=true;
            while (enabled()) {
                // A scanner may briefly hold the new startup file.
                for (int i=0;repair()!=0 && i<5 && enabled();i++) Thread.Sleep(15*(i+1));
                if (enabled()) changed.WaitOne(60000);
            }
        }
    }

    static int Run(string command) {
        if (command=="watch") {
            if (!File.Exists(Enabled)) return 0;
            try {
                using (var feed=CatalogFeed.Start())
                    Watch(Path.GetDirectoryName(Desktop),()=>File.Exists(Enabled),()=>Run("repair"));
            } catch (System.Net.HttpListenerException error) {
                Report("Local catalog listener unavailable | Windows error "+error.ErrorCode);
                return 1;
            }
            return 0;
        }
        if (command=="restore-links") { RestoreLinks(); return 0; }
        if (command=="route-starter") {
            Catalog.Require(Installed && RunningInstalled,"Run this from the installed helper.");
            RouteLinks();
            return 0;
        }
        if (command=="open-starter") {
            try { Run("repair"); } catch (IOException) { /* Desktop can still open. */ }
            try {
                var profile=Starter.Load();
                if (profile.ContainsKey("streamsId")) { Starter.Connect(profile); return 0; }
            } catch (Exception) {
                System.Windows.MessageBox.Show("Could not open Movies & TV. Check Saved profile in Desktop Filters.");
            }
            System.Diagnostics.Process.Start(Path.Combine(Desktop,"aiostreams-desktop.exe"));
            return 0;
        }
        if (command=="repair") {
            if (!File.Exists(Enabled)) return 0;
            try {
                Report(Catalog.Apply(Web,"install",()=>File.Exists(Enabled)));
                WindowsInstall.StarterLinks(Exe,"repair");
                File.Delete(Pending);
                return 0;
            } catch (Exception ex) { Report("Skipped | "+ex.Message); return 1; }
        }
        if (command=="remove") { Remove(); return 0; }
        if (command=="status") {
            if (File.Exists(Status)) Console.WriteLine(File.ReadAllText(Status));
            Console.WriteLine(Check());
            return 0;
        }
        Catalog.Require(command=="install","Expected install, status or remove.");
        Install(Console.WriteLine);
        return 0;
    }
    [STAThread]
    static int Main(string[] args) {
        bool gui=args.Length==0 || args[0]=="uninstall";
        try {
            if (!gui) return Run(args[0]);
            using (var mutex=new Mutex(false,@"Local\AIOStreamsDesktopFiltersSetup")) {
                if (!mutex.WaitOne(0)) {
                    System.Windows.MessageBox.Show("Setup is already open.","AIOStreams Desktop Filters");
                    return 1;
                }
                try { return Wizard.Show(args.Length>0); }
                finally { mutex.ReleaseMutex(); }
            }
        } catch (Exception ex) {
            if (gui) System.Windows.MessageBox.Show(ex.Message,"AIOStreams Desktop Filters");
            else if (args[0]!="repair") Console.WriteLine("Setup could not finish: "+ex.Message);
            return 1;
        }
    }
}
