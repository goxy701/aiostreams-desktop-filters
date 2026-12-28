using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Json = System.Collections.Generic.Dictionary<string,object>;

class Tests {
    static void Check(bool ok) { if(!ok) throw new Exception("Test failed"); }
    static void Reject(Action f) {
        try { f(); } catch(InvalidOperationException) { return; }
        throw new Exception("Expected refusal");
    }
    // Measure the XAML tree in memory. No window, account access or installation.
    static void Layout() {
        foreach(bool online in new[]{false,true})
        foreach(string name in new[]{"Choose","Review","Complete","Manage","Remove"}) {
            var w=new Wizard(null,online);
            var root=w.Root;
            Action page;
            switch(name) {
                case "Choose": page=w.Choose;break;
                case "Review": page=w.Review;break;
                case "Complete": page=w.Complete;break;
                case "Manage": page=w.Manage;break;
                default: page=w.ConfirmRemove;break;
            }
            if (online && name=="Review" && Starter.Exists) continue;
            page();
            var size=new Size(746,535);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var heading=(TextBlock)root.FindName("Heading");
            var next=(Button)root.FindName("Next");
            var main=(StackPanel)root.FindName("Body");
            var scroll=(ScrollViewer)root.FindName("Scroll");
            Console.WriteLine("{0}: height {1:F0}, overflow {2:F0}, primary {3}",heading.Text,main.ActualHeight,scroll.ScrollableHeight,next.Content);
            Check(heading.ActualHeight>0 && next.ActualWidth>=100);
            if(name=="Review") Check(next.IsEnabled!=online);
            if(name=="Remove") Check(!next.IsDefault);
            Check(scroll.ScrollableWidth==0 && scroll.ScrollableHeight<1);
            size=new Size(640,420);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            Check(scroll.ScrollableWidth==0 && next.ActualHeight>=38);
        }
    }
    [STAThread]
    static void Main(string[] args) {
        Layout();
        var web=Path.Combine(Path.GetTempPath(),"filters-"+Guid.NewGuid());
        var js=Path.Combine(web,"static","js");
        Directory.CreateDirectory(js);
        try {
            string original=Directory.GetFiles(Path.Combine(Filters.Desktop,"web","static","js"),"index.*.js")
                .Single(f=>!f.Contains(".filters-"));
            var src=File.ReadAllText(original);
            string stock="<script defer src=\"static/js/index.test.js\"></script>";
            string html=Path.Combine(web,"index.html");
            string bundle=Path.Combine(js,"index.test.js");
            File.WriteAllText(html,stock);
            File.WriteAllText(bundle,src);
            Func<string,string> apply=mode=>Catalog.Apply(web,mode,()=>true);
            Reject(()=>Catalog.Apply(web,"install",()=>false));
            Check(File.ReadAllText(html)==stock);
            Console.WriteLine(apply("install"));
            string patched=Directory.GetFiles(js,"*.filters-*.js").Single();
            Check(File.ReadAllText(patched).Contains("useAioFilters"));
            apply("check");
            File.WriteAllText(patched,"damaged");
            Reject(()=>apply("check"));
            apply("install");
            File.Delete(patched);
            apply("install");
            apply("check");
            apply("remove");
            Check(File.ReadAllText(html)==stock && File.ReadAllText(bundle)==src);
            string renamed=Regex.Replace(src,@"\b(CW|CG|Tr|fh|fR|u2|yf)\b","Q$1");
            File.WriteAllText(bundle,renamed);
            apply("install");
            Check(File.ReadAllText(Directory.GetFiles(js,"*.filters-*.js").Single()).Contains("})(F,D,Qfh,QfR)"));
            apply("remove");
            File.WriteAllText(bundle,src.Replace("800px\",[I.length","900px\",[I.length"));
            Reject(()=>apply("install"));
            File.WriteAllText(bundle,src+"{");
            Reject(()=>apply("install"));
            Check(File.ReadAllText(html)==stock);
            File.WriteAllText(html,stock.Replace("defer","integrity=\"x\""));
            Reject(()=>apply("install"));
            Console.WriteLine("Local install, rollback, damaged files, renamed symbols and incompatible updates passed.");
        } finally { Directory.Delete(web,true); }

        var p=new Json();
        string id=Guid.NewGuid().ToString();
        int writes=0, saves=0;
        Func<string,object,Json> mock=(url,body)=>{
            if(body==null) {
                Check(url.EndsWith("/stremio/"+id+"/manifest.json"));
                return new Json{{"catalogs",new int[20]}};
            }
            ++writes;
            string json=new JavaScriptSerializer().Serialize(body);
            if(url.EndsWith("/api/config/save")) {
                Check(json.Contains("hbo-max") && !json.Contains("manifestUrl") && json.Contains("\"series\":\"tmdb.search\""));
                return new Json{{"userUUID",id}};
            }
            Check(url.EndsWith("/api/v1/user") && !json.Contains("__NEW_") && json.Contains(id) &&
                json.Contains("torrentio") && json.Contains("opensubtitles") && json.Contains("2160p"));
            if(writes==2) throw new InvalidOperationException("test outage");
            return new Json{{"data",new Json{{"uuid",Guid.NewGuid().ToString()},{"encryptedPassword","test"}}}};
        };
        Action<Json> save=state=>saves++;
        Reject(()=>Starter.Create(p,mock,save));
        Check(saves==1 && p.ContainsKey("metadataId"));
        Starter.Create(p,mock,save);
        Starter.Create(p,mock,save);
        Check(writes==3 && saves==2 && (string)p["metadataPassword"]!=(string)p["streamsPassword"]);
        Check(Uri.UnescapeDataString(Starter.DesktopLink(p)).EndsWith("/jellyfin/"+p["streamsId"]+"/test"));
        byte[] test=Encoding.UTF8.GetBytes("test");
        var enc=ProtectedData.Protect(test,null,DataProtectionScope.CurrentUser);
        Check(ProtectedData.Unprotect(enc,null,DataProtectionScope.CurrentUser).SequenceEqual(test));
        Console.WriteLine("Mock setup, partial retry, duplicate prevention and Windows data protection passed.");
        if (args.Contains("preflight")) {
            Starter.Preflight((url,payload)=>{Check(payload==null); return Starter.Request(url,null);});
            Console.WriteLine("Read-only host checks passed.");
        }
        if (args.Length>1) {
            string dir=Path.Combine(Path.GetTempPath(),"desktop-test-"+Guid.NewGuid());
            try {
                Reject(()=>DesktopDownload.Extract("starter.json",dir));
                DesktopDownload.Extract(args[1],dir);
                Reject(()=>DesktopDownload.Extract(args[1],dir));
                string stable=Path.Combine(dir,"current","web");
                string patched=Catalog.Apply(stable,"install",()=>true);
                Check(patched.Contains("filters-238da4a8ab86"));
                Catalog.Apply(stable,"remove",()=>true);
                Console.WriteLine("Verified portable extraction, digest rejection, no overwrite, stable build patch and rollback.");
            } finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
        }
    }
}
