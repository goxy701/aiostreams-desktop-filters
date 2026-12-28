using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

[assembly: AssemblyTitle("AIOStreams Desktop Filters (unofficial)")]
[assembly: AssemblyVersion("0.2.0.0")]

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
    [DllImport("kernel32.dll")] static extern bool AllocConsole();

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
            Catalog.Require(legacy || (old.Path==Exe && old.Arguments=="repair"),"A different scheduled task uses this name.");
            if (mode=="remove") root.DeleteTask(TaskName,0);
            if (mode=="check") {
                Catalog.Require(existing.Enabled && !legacy,"Install version 0.2 to enable automatic repair.");
                Console.WriteLine("Windows task | last result {0} | next {1}",(int)existing.LastTaskResult,(DateTime)existing.NextRunTime);
            }
        } else if (mode=="check") throw new InvalidOperationException("Automatic repair is off.");
        if (mode!="install") return;
        string user = WindowsIdentity.GetCurrent().Name;
        dynamic task = service.NewTask(0);
        task.RegistrationInfo.Description = "Check the local AIOStreams Desktop catalog patch. No network access.";
        task.Principal.UserId = user;
        task.Principal.LogonType = 3;
        task.Principal.RunLevel = 0;
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.MultipleInstances = 2;
        task.Settings.ExecutionTimeLimit = "PT1M";
        dynamic timer = task.Triggers.Create(1);
        timer.StartBoundary = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
        timer.Repetition.Interval = "PT1M";
        dynamic action = task.Actions.Create(0);
        action.Path = Exe;
        action.Arguments = "repair";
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
    static void Install() {
        Catalog.Require(!Directory.Exists(Home) || File.Exists(Marker) || Directory.GetFileSystemEntries(Home).Length==0,
                        "The helper folder already contains unmanaged files.");
        string message = Catalog.Apply(Web,"install",()=>true);
        Console.WriteLine(message);
        Directory.CreateDirectory(Home);
        File.WriteAllText(Marker,"AIOStreams Desktop Filters");
        File.Delete(Enabled);
        try {
            if (!Self.Equals(Exe,StringComparison.OrdinalIgnoreCase))
                Catalog.Write(Exe,File.ReadAllBytes(Self),()=>{});
            File.WriteAllText(Pending,"Waiting for Windows");
            File.WriteAllText(Enabled,"Automatic repair enabled");
            Schedule("install");
        } catch {
            File.Delete(Enabled);
            Console.WriteLine("Local patch installed. Automatic repair is off. Try Install again or Remove.");
            throw;
        }
        CleanupLegacy();
        Console.WriteLine("Verified automatic repair. Fully reopen Desktop to load the filters.");
    }
    static void Remove() {
        if (!File.Exists(Marker)) { Console.WriteLine("No managed install found."); return; }
        File.Delete(Enabled);
        Schedule("remove");
        string html = Path.Combine(Web,"index.html");
        if (File.Exists(html) && File.ReadAllText(html).Contains(".filters-"))
            Console.WriteLine(Catalog.Apply(Web,"remove",()=>true));
        CleanupLegacy();
        File.Delete(Pending);
        File.Delete(Status);
        if (!Self.Equals(Exe,StringComparison.OrdinalIgnoreCase)) {
            File.Delete(Exe);
            File.Delete(Marker);
        }
        Console.WriteLine("Filters and automatic repair removed. Reopen Desktop. Any online profiles are unchanged.");
    }
    static int Run(string command) {
        if (command=="repair") {
            if (!File.Exists(Enabled)) return 0;
            try {
                Report(Catalog.Apply(Web,"install",()=>File.Exists(Enabled)));
                File.Delete(Pending);
                return 0;
            } catch (Exception ex) { Report("Skipped | "+ex.Message); return 1; }
        }
        if (command=="remove") { Remove(); return 0; }
        if (command=="status") {
            if (File.Exists(Status)) Console.WriteLine(File.ReadAllText(Status));
            Schedule("check");
            Catalog.Require(File.Exists(Enabled),"Automatic repair is off.");
            Console.WriteLine(Catalog.Apply(Web,"check",()=>true));
            return 0;
        }
        Catalog.Require(command=="install","Expected install, status or remove.");
        Install();
        return 0;
    }
    static int Main(string[] args) {
        bool menu = args.Length==0;
        try {
            if (!menu) return Run(args[0]);
            AllocConsole();
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()){AutoFlush=true});
            Console.SetIn(new StreamReader(Console.OpenStandardInput()));
            Console.WriteLine("AIOStreams Desktop Filters   0.2.0   |   Unofficial Windows preview\n");
            if (!File.Exists(Path.Combine(Web,"index.html"))) {
                if (File.Exists(Marker) || Starter.Exists) {
                    Console.WriteLine("R  Remove previous repair task | P  Manage saved profile | Enter  Continue");
                    string option=Console.ReadLine().Trim().ToUpperInvariant();
                    if (option=="R") return Run("remove");
                    if (option=="P") { Starter.Manage(); return 0; }
                }
                if (!DesktopDownload.Offer(Path.GetDirectoryName(Desktop))) return 0;
            }
            Console.WriteLine("Enter   Install or update filters only (offline, keeps your existing profile)");
            Console.WriteLine("B       Beginner setup: filters + a separate Movies & TV profile online");
            Console.WriteLine("S       Check status\nR       Remove filters and scheduled task\nQ       Quit");
            if (Starter.Exists) Console.WriteLine("P       Manage the starter profile on this PC");
            Console.WriteLine("\nInstallation adds a per-user task to check local files once a minute.");
            Console.Write("Choose an option, then press Enter: ");
            string answer = Console.ReadLine().Trim().ToUpperInvariant();
            switch (answer) {
                case "": case "I": Install(); break;
                case "B": Install(); Starter.Start(); break;
                case "P": Starter.Manage(); break;
                case "S": return Run("status");
                case "R": Remove(); break;
                default: return 0;
            }
            return 0;
        } catch (Exception ex) {
            if (menu || args[0]!="repair") Console.WriteLine("Setup could not finish: "+ex.Message);
            return 1;
        } finally {
            if (menu) { Console.WriteLine("\nPress Enter to close."); Console.ReadLine(); }
        }
    }
}
