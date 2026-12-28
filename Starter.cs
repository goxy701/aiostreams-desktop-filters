using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string,object>;

static class Starter {
    const string Metadata = "https://aiometadata.stremio.ru";
    const string Streams = "https://aiostreams-nightly.fortheweak.cloud";
    static readonly string Store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                              "AIOStreams Desktop Starter","profile.dat");
    public static bool Exists { get { return File.Exists(Store); } }
    static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer { MaxJsonLength = 8388608 };
    static string Password() {
        byte[] bytes = new byte[24];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes).Replace('/','_').Replace('+','-');
    }
    static Json Load() {
        if (!Exists) return new Json();
        byte[] raw = ProtectedData.Unprotect(File.ReadAllBytes(Store),null,DataProtectionScope.CurrentUser);
        return Serializer.Deserialize<Json>(Encoding.UTF8.GetString(raw));
    }
    static void Save(Json data) {
        Directory.CreateDirectory(Path.GetDirectoryName(Store));
        byte[] bytes = Encoding.UTF8.GetBytes(Serializer.Serialize(data));
        Catalog.Write(Store,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser),()=>{});
    }
    internal static Json Request(string url, object payload) {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.AllowAutoRedirect = false;
        req.Timeout = req.ReadWriteTimeout = 30000;
        req.UserAgent = "AIOStreamsDesktopFilters/0.2";
        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        try {
            if (payload!=null) {
                byte[] bytes = Encoding.UTF8.GetBytes(Serializer.Serialize(payload));
                req.Method = "POST";
                req.ContentType = "application/json";
                req.ContentLength = bytes.Length;
                using (var stream = req.GetRequestStream()) stream.Write(bytes,0,bytes.Length);
            }
            using (var response=(HttpWebResponse)req.GetResponse())
            using (var reader=new StreamReader(response.GetResponseStream())) {
                Catalog.Require((int)response.StatusCode/100==2,"Unexpected server redirect.");
                return Serializer.Deserialize<Json>(reader.ReadToEnd());
            }
        } catch (WebException e) {
            var response = e.Response as HttpWebResponse;
            string code = response==null ? e.Status.ToString() : ((int)response.StatusCode).ToString();
            if (response!=null) response.Close();
            throw new InvalidOperationException(req.RequestUri.Host+" returned "+code+". Check connectivity and server availability.");
        }
    }
    internal static void Preflight(Func<string,object,Json> send) {
        var status=(Json)send(Streams+"/api/v1/status",null)["data"];
        var settings=(Json)status["settings"];
        Catalog.Require(!Convert.ToBoolean(settings["protected"]) && Convert.ToBoolean(((Json)settings["jellyfin"])["enabled"]),
                        "This AIOStreams instance does not currently support quick setup.");
        var ids=new HashSet<string>();
        foreach (Json p in (IEnumerable)settings["presets"]) ids.Add((string)p["ID"]);
        Catalog.Require(ids.IsSupersetOf(new[]{"torrentio","custom","opensubtitles"}),"The server no longer offers all three add-ons.");
        var metadata=send(Metadata+"/api/config",null);
        Catalog.Require(Convert.ToBoolean(metadata["hasBuiltInTmdb"]) && Convert.ToBoolean(metadata["hasBuiltInTvdb"]),
                        "AIOMetadata is missing its built-in provider keys.");
    }
    static string Id(object result) { return Guid.Parse((string)result).ToString(); }
    internal static void Create(Json profile, Func<string,object,Json> send, Action<Json> save) {
        if (profile.ContainsKey("streamsId")) return;
        var starter=Serializer.Deserialize<Json>(Catalog.Resource("starter.json"));
        var config=(Json)starter["streams"];
        if (!profile.ContainsKey("metadataId")) {
            string password=Password();
            var response=send(Metadata+"/api/config/save",new {config=starter["metadata"], password});
            profile["metadataId"]=Id(response["userUUID"]);
            profile["metadataPassword"]=password;
            save(profile);
        }
        string manifest = Metadata+"/stremio/"+Id(profile["metadataId"])+"/manifest.json";
        var meta=send(manifest,null);
        Catalog.Require(((ICollection)meta["catalogs"]).Count>=53,"Metadata catalogs are not ready. Retry B later.");
        foreach (Json p in (IEnumerable)config["presets"])
            if ((string)p["instanceId"]=="discovery-metadata") ((Json)p["options"])["manifestUrl"]=manifest;
        string secret=Password();
        var data=(Json)send(Streams+"/api/v1/user",new {config,password=secret})["data"];
        profile["streamsId"]=Id(data["uuid"]);
        profile["streamsPassword"]=secret;
        profile["token"]=(string)data["encryptedPassword"];
        save(profile);
    }
    internal static string DesktopLink(Json profile) {
        string server = Streams+"/jellyfin/"+Id(profile["streamsId"])+"/"+Uri.EscapeDataString((string)profile["token"]);
        return "aiostreams://server?url="+Uri.EscapeDataString(server);
    }
    static void Connect(Json profile) {
        string link = DesktopLink(profile);
        string app = Path.Combine(Filters.Desktop,"aiostreams-desktop.exe");
        Process.Start(new ProcessStartInfo(app,"\""+link+"\""){UseShellExecute=false});
    }
    public static void Start() {
        var profile=Load();
        if (!profile.ContainsKey("streamsId")) {
            Console.WriteLine("\nOptional Movies & TV setup. No existing profile will be edited.");
            Console.WriteLine("Creates separate settings on "+Metadata+" and "+Streams+".");
            Console.WriteLine("The hosts receive your IP and their own generated login and configuration.");
            Console.WriteLine("Includes Torrentio P2P, AIOMetadata and OpenSubtitles. P2P shares your IP and uploads to peers during playback.");
            Console.WriteLine("Logins are saved encrypted for this Windows user. Keep a backup using P.");
            Console.WriteLine("Type CREATE to continue online, or press Enter to keep only the local filters.");
            if (Console.ReadLine().Trim()!="CREATE") return;
            try {
                Console.WriteLine("Checking providers and setting up catalogs...");
                Preflight(Request);
                Create(profile,Request,Save);
            } catch (InvalidOperationException) { throw; }
            catch { throw new InvalidOperationException("Could not finish online setup. Check P for saved progress. The local filters are installed."); }
        }
        Console.WriteLine("Profile ready. Select your profile in Desktop and enter the AIOStreams password.");
        Console.WriteLine("For P2P listings only if you agree to sharing your IP and uploading to peers:");
        Console.WriteLine("Settings > Player > Streaming on this device > Play torrent versions.");
        Console.WriteLine("Press V then Enter to show your private Desktop login here, or Enter to skip. You can also use P later.");
        if (Console.ReadLine().Trim().ToUpperInvariant()=="V") {
            Console.WriteLine("Private - do not share. Username: "+profile["streamsId"]);
            Console.WriteLine("Password: "+profile["streamsPassword"]);
        }
        Console.WriteLine("Press O then Enter to open this profile in Desktop, or Enter to finish.");
        if (Console.ReadLine().Trim().ToUpperInvariant()=="O") Connect(profile);
    }
    public static void Manage() {
        Catalog.Require(Exists,"No saved starter profile.");
        var p=Load();
        Console.WriteLine("V  View private sign-in details on this screen\nO  Open Desktop\nF  Forget local credentials\nEnter to cancel");
        switch (Console.ReadLine().Trim().ToUpperInvariant()) {
            case "V":
                Console.WriteLine("Private. Do not share or screenshot.");
                Console.WriteLine(Metadata+" | "+p["metadataId"]+" | "+p["metadataPassword"]);
                if (p.ContainsKey("streamsId")) Console.WriteLine(Streams+" | "+p["streamsId"]+" | "+p["streamsPassword"]);
                break;
            case "O":
                if (p.ContainsKey("streamsId")) Connect(p); else Console.WriteLine("Select B to finish setup.");
                break;
            case "F":
                Console.WriteLine("Back up your logins first. This does not delete the hosted profiles. Type FORGET to erase this local backup.");
                if (Console.ReadLine()=="FORGET") File.Delete(Store);
                break;
        }
    }
}
