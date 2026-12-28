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
    static void TestSwap() {
        string root=Path.Combine(Path.GetTempPath(),"filters-watch-"+Guid.NewGuid());
        Directory.CreateDirectory(root);
        string current=Path.Combine(root,"current");
        string src=Directory.GetFiles(Path.Combine(Filters.Desktop,"web","static","js"),"index.*.js")
            .Single(f=>!f.Contains(".filters-"));
        using (var ready=new System.Threading.AutoResetEvent(false)) {
            int remaining=11;
            var thread=new System.Threading.Thread(()=>Filters.Watch(root,()=>remaining>0,()=>{
                if (remaining<=10) Catalog.Apply(Path.Combine(current,"web"),"install",()=>true);
                remaining--;
                ready.Set();
                return 0;
            })){IsBackground=true};
            try {
                thread.Start();
                Check(ready.WaitOne(2000));
                for(int i=0;i<10;i++) {
                    string stage=Path.Combine(root,"packages","staged");
                    string js=Path.Combine(stage,"web","static","js");
                    Directory.CreateDirectory(js);
                    File.Copy(src,Path.Combine(js,"index.swap.js"));
                    File.WriteAllText(Path.Combine(stage,"web","index.html"),"<script defer src=\"static/js/index.swap.js\"></script>");
                    if(Directory.Exists(current)) Directory.Move(current,Path.Combine(root,"old"+i));
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    Directory.Move(stage,current);
                    Check(ready.WaitOne(3000));
                    Console.WriteLine("Swap to repair: {0} ms",clock.ElapsedMilliseconds);
                    Catalog.Apply(Path.Combine(current,"web"),"check",()=>true);
                }
                Check(thread.Join(2000));
            } finally { Directory.Delete(root,true); }
        }
    }
    [STAThread]
    static void Main(string[] args) {
        Layout();
        TestSwap();
        string facets=CatalogFeed.Query("/aiocatalog/tvshows/all/0/7/POPULAR/20/60?genre=act&exclude=hrr&country=GB&age=TV-14&runtime=30-59&votes=1000&access=subscription&decade=2020");
        foreach(string field in new[]{"genres:","excludeGenres:","productionCountries:","ageCertifications:","runtime:{min:30,max:59}","imdbVotes:{min:1000}","monetizationTypes:[FLATRATE]","releaseYear:{min:2020,max:2029}"})
            Check(facets.Contains(field));
        foreach(string invalid in new[]{"genre=xyz","country=USA","age=TV-MA","runtime=abc","country=GB&country=US","decade=2020"})
            Check(CatalogFeed.Query("/aiocatalog/movies/all/2024/0/POPULAR/0/20?"+invalid)==null);
        string combined=CatalogFeed.Query("/aiocatalog/movies/all/2024/7/IMDB_SCORE/20/60");
        Check(combined.Contains("MOVIE") && combined.Contains("min:2024,max:2024") &&
              combined.Contains("imdbScore:{min:7}") && combined.Contains("IMDB_SCORE") &&
              combined.Contains("MjA="));
        var providers=new JavaScriptSerializer().Deserialize<string[][]>(Catalog.Resource("providers.json"));
        Check(providers.Length==25);
        foreach(var row in providers) {
            var one=CatalogFeed.Query("/aiocatalog/tvshows/"+row[1]+"/0/0/POPULAR/0/20");
            Check(one.Contains("SHOW"));
            foreach(string code in row[2].Split(',')) Check(combined.Contains(code) && one.Contains(code));
        }
        Check(CatalogFeed.Query("/aiocatalog/movies/all/0/0/POPULAR/1900/99")!=null);
        Check(CatalogFeed.Query("/aiocatalog/movies/all/0/0/POPULAR/1900/100")==null);
        Check(CatalogFeed.Query("/aiocatalog/movies/9999/0/0/POPULAR/0/20")==null);
        Console.WriteLine("All 25 providers, combined filters and paging boundaries passed.");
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
            string renamed=Regex.Replace(src,@"\b(CW|CG|Tr|fh|fR|u2|yf|CZ|Tu|fg|fC|u5|yb)\b","Q$1");
            File.WriteAllText(bundle,renamed);
            apply("install");
            Check(Regex.IsMatch(File.ReadAllText(Directory.GetFiles(js,"*.filters-*.js").Single()),@"}[)][(]F,D,Qf[hg],Qf[RC][)]"));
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
                return new Json{{"catalogs",new int[50]}};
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
                Check(patched.Contains(".filters-") && Catalog.Apply(stable,"check",()=>true)==patched);
                Catalog.Apply(stable,"remove",()=>true);
                Console.WriteLine("Verified portable extraction, digest rejection, no overwrite, stable build patch and rollback.");
            } finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
        }
    }
}
