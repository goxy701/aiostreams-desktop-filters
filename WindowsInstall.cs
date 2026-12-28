using Microsoft.Win32;
using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

static class WindowsInstall {
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AIOStreamsDesktopFilters";
    const string Name = "AIOStreams Desktop Filters";
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Name+".lnk");

    public static void Register(string exe) {
        using (var key = Registry.CurrentUser.CreateSubKey(Key)) {
            Catalog.Require((string)key.GetValue("DisplayIcon",exe)==exe,"Another installation owns this Windows entry.");
            key.SetValue("DisplayName",Name);
            key.SetValue("DisplayVersion",Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
            key.SetValue("DisplayIcon",exe);
            key.SetValue("InstallLocation",Path.GetDirectoryName(exe));
            key.SetValue("UninstallString","\""+exe+"\" uninstall");
            key.SetValue("ModifyPath","\""+exe+"\"");
            key.SetValue("NoRepair",1,RegistryValueKind.DWord);
        }
        if (!File.Exists(Shortcut)) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link=shell.CreateShortcut(Shortcut);
            link.TargetPath=exe;
            link.WorkingDirectory=Path.GetDirectoryName(exe);
            link.Save();
        }
    }

    public static void StarterLinks(string exe,string mode) {
        string dir=Path.GetDirectoryName(exe);
        string app=Path.Combine(Filters.Desktop,"aiostreams-desktop.exe");
        string launcher=Path.Combine(Path.GetDirectoryName(Filters.Desktop),"AIOStreams.exe");
        foreach (var folder in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.Programs}) {
            string backup=Path.Combine(dir,folder+".lnk.dat");
            if (mode!="enable" && !File.Exists(backup)) continue;
            string path=Path.Combine(Environment.GetFolderPath(folder),"AIOStreams Desktop.lnk");
            if (!File.Exists(path)) {
                if (mode=="restore") File.Delete(backup);
                continue;
            }
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link=shell.CreateShortcut(path);
            string target=link.TargetPath;
            bool ours=String.Equals(target,exe,StringComparison.OrdinalIgnoreCase) && link.Arguments=="open-starter";
            if (mode=="restore") {
                if (ours) Catalog.Write(path,ProtectedData.Unprotect(File.ReadAllBytes(backup),null,DataProtectionScope.CurrentUser),()=>{});
                File.Delete(backup);
                continue;
            }
            if (ours || !(String.Equals(target,app,StringComparison.OrdinalIgnoreCase) ||
                          String.Equals(target,launcher,StringComparison.OrdinalIgnoreCase))) continue;
            if (!File.Exists(backup))
                Catalog.Write(backup,ProtectedData.Protect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser),()=>{});
            string temp=Path.Combine(dir,Guid.NewGuid()+".lnk");
            try {
                dynamic fresh=shell.CreateShortcut(temp);
                fresh.TargetPath=exe;
                fresh.Arguments="open-starter";
                fresh.WorkingDirectory=dir;
                fresh.IconLocation=app+",0";
                fresh.Save();
                Catalog.Write(path,File.ReadAllBytes(temp),()=>{});
            } finally { File.Delete(temp); }
        }
    }

    public static void Unregister(string exe) {
        using (var key=Registry.CurrentUser.OpenSubKey(Key)) {
            if (key==null || (string)key.GetValue("DisplayIcon")!=exe) return;
        }
        if (File.Exists(Shortcut)) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic link=shell.CreateShortcut(Shortcut);
            if (String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase)) File.Delete(Shortcut);
        }
        Registry.CurrentUser.DeleteSubKey(Key,false);
    }
}
