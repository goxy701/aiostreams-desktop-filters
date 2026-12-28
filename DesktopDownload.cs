using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Diagnostics;

static class DesktopDownload {
    const string Url = "https://github.com/Viren070/AIOStreams/releases/download/desktop-v0.33.0/aiostreams-desktop-win-x64.zip";
    const string Digest = "C521363056E8878AF47D8608AF2DC59CA954F96D50C47215CFE3BB69D66A52D9";

    internal static void Extract(string archive, string destination) {
        Catalog.Require(!Directory.Exists(destination),"An existing folder was found. It will not be overwritten.");
        string stage=destination+"."+Guid.NewGuid()+".tmp";
        using (var input=File.OpenRead(archive))
        using (var sha=SHA256.Create()) {
            string hash=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
            Catalog.Require(hash==Digest,"Download verification failed. Nothing extracted.");
            input.Position=0;
            try {
                using (var zip=new ZipArchive(input,ZipArchiveMode.Read)) zip.ExtractToDirectory(stage);
                Catalog.Require(File.Exists(Path.Combine(stage,"AIOStreams.exe")) &&
                    File.Exists(Path.Combine(stage,"current","web","index.html")),"Incomplete Desktop download.");
                Directory.Move(stage,destination);
            } finally { if(Directory.Exists(stage)) Directory.Delete(stage,true); }
        }
    }

    public static bool Offer(string destination) {
        Console.WriteLine("Desktop was not found in the default per-user location.");
        Console.WriteLine("D   Open the official download page (also for Arm PCs)");
        bool supported=Environment.Is64BitOperatingSystem && !Directory.Exists(destination)
            && Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")=="AMD64";
        if (supported) {
            Console.WriteLine("A   Download the official Windows x64 portable app v0.33.0 from GitHub (31 MB)");
            Console.WriteLine("    Install in "+destination+" and add a Start menu shortcut.");
            Console.WriteLine("    If you already use Desktop in a different folder, quit to avoid a second copy.");
        }
        Console.Write("Choose A or D, or press Enter to quit: ");
        string answer=Console.ReadLine().Trim().ToUpperInvariant();
        if (answer=="D") Process.Start("https://aiostreams.org/download/");
        if (answer!="A" || !supported) return false;
        string archive=Path.GetTempFileName();
        try {
            Console.WriteLine("Downloading and verifying AIOStreams Desktop...");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using (var client=new WebClient()) {
                client.Headers[HttpRequestHeader.UserAgent]="AIOStreamsDesktopFilters/0.2";
                client.DownloadFile(Url,archive);
            }
            Extract(archive,destination);
        } finally { File.Delete(archive); }
        string launcher=Path.Combine(destination,"AIOStreams.exe");
        try {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"AIOStreams Desktop (portable).lnk");
            if (!File.Exists(link)) {
                dynamic shortcut=shell.CreateShortcut(link);
                shortcut.TargetPath=launcher;
                shortcut.WorkingDirectory=destination;
                shortcut.Save();
            }
        } catch { Console.WriteLine("Shortcut unavailable. Launch "+launcher); }
        Console.WriteLine("Desktop installed. Removing filters later keeps Desktop and its data.");
        return true;
    }
}
