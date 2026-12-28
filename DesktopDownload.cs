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

    internal static bool Supported(string destination) {
        return Environment.Is64BitOperatingSystem && !Directory.Exists(destination)
            && Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")=="AMD64";
    }

    internal static void Download(string destination, Action<string> progress) {
        Catalog.Require(Supported(destination),"Install Desktop in its default folder first.");
        string archive=Path.GetTempFileName();
        try {
            progress("Downloading AIOStreams Desktop 0.33.0 from GitHub");
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using (var client=new WebClient()) {
                client.Headers[HttpRequestHeader.UserAgent]="AIOStreamsDesktopFilters/0.3";
                client.DownloadFile(Url,archive);
            }
            progress("Checking the download and installing Desktop");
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
    }
}
