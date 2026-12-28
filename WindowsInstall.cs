using Microsoft.Win32;
using System;
using System.IO;
using System.Reflection;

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
