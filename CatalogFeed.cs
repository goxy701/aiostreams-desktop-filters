using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Json = System.Collections.Generic.Dictionary<string,object>;

// The Desktop webview cannot call the catalog provider directly. Only expose
// public catalog reads, with no incoming credentials, URLs or arbitrary queries.
static class CatalogFeed {
    internal const string Prefix = "http://127.0.0.1:47691/aiocatalog/";
    const string Origin = "http://aiostreams.localhost";
    static readonly Dictionary<string,string[]> Packages = LoadPackages();
    static Dictionary<string,string[]> LoadPackages() {
        var rows=new JavaScriptSerializer().Deserialize<string[][]>(Catalog.Resource("providers.json"));
        var map=rows.ToDictionary(r=>r[1],r=>r[2].Split(','));
        map.Add("all",map.Values.SelectMany(x=>x).Distinct().ToArray());
        return map;
    }

    internal static string Query(string path) {
        var parts=path.Split('?');
        if (parts.Length>2) return null;
        var m=Regex.Match(parts[0],@"^/aiocatalog/(movies|tvshows)/(all|[0-9-]{1,12})/(0|18[0-9]{2}|19[0-9]{2}|20[0-9]{2})/([0-9])/(POPULAR|IMDB_SCORE|RELEASE_YEAR|ALPHABETICAL)/([0-9]{1,4})/([0-9]{1,3})$");
        string[] packages;
        if (!m.Success || !Packages.TryGetValue(m.Groups[2].Value,out packages)) return null;
        int offset=int.Parse(m.Groups[6].Value), count=int.Parse(m.Groups[7].Value);
        if (count<1 || count>100 || offset+count>1999) return null;
        string type=m.Groups[1].Value=="movies"?"MOVIE":"SHOW";
        string year=m.Groups[3].Value, rating=m.Groups[4].Value;
        string access="FLATRATE,ADS,FREE", extra="";
        var used=new HashSet<string>();
        if(parts.Length==2) foreach(string pair in parts[1].Split('&')) {
            string[] kv=pair.Split('=');
            if(kv.Length!=2 || !used.Add(kv[0])) return null;
            string value=kv[1];
            switch(kv[0]) {
                case "genre":
                case "exclude":
                    if(!Regex.IsMatch(value,@"^(act|ani|cmy|crm|doc|drm|fml|fnt|hst|hrr|msc|trl|rly|rma|scf|spt|war|wsn|eur)$")) return null;
                    extra+=(kv[0]=="genre"?",genres:":",excludeGenres:")+"[\""+value+"\"]";
                    break;
                case "country":
                    if(!Regex.IsMatch(value,@"^[A-Z]{2}$")) return null;
                    extra+=",productionCountries:[\""+value+"\"]";
                    break;
                case "age":
                    if(!Regex.IsMatch(value,type=="MOVIE"?"^(G|PG|PG-13|R|NC-17)$":"^TV-(Y|Y7|G|PG|14|MA)$")) return null;
                    extra+=",ageCertifications:[\""+value+"\"]";
                    break;
                case "runtime":
                    if(!Regex.IsMatch(value,@"^[0-9]{1,3}-[0-9]{1,3}$")) return null;
                    var range=value.Split('-');
                    extra+=",runtime:{min:"+int.Parse(range[0])+",max:"+int.Parse(range[1])+"}";
                    break;
                case "votes":
                    if(!Regex.IsMatch(value,@"^[1-9][0-9]{1,5}$")) return null;
                    extra+=",imdbVotes:{min:"+value+"}";
                    break;
                case "decade":
                    if(year!="0" || !Regex.IsMatch(value,@"^(18|19|20)[0-9]0$")) return null;
                    extra+=",releaseYear:{min:"+value+",max:"+(int.Parse(value)+9)+"}";
                    break;
                case "access":
                    if(value=="free") access="ADS,FREE";
                    else if(value=="subscription") access="FLATRATE";
                    else return null;
                    break;
                default:return null;
            }
        }
        string cursor=Convert.ToBase64String(Encoding.ASCII.GetBytes(offset.ToString()));
        return "{popularTitles(country:US,first:"+count+(offset==0?"":",after:\""+cursor+"\"")+
            ",sortBy:"+m.Groups[5].Value+",filter:{packages:[\""+String.Join("\",\"",packages)+"\"],"+
            "objectTypes:["+type+"],monetizationTypes:["+access+"]"+extra+
            (year=="0"?"":",releaseYear:{min:"+year+",max:"+year+"}")+
            (rating=="0"?"":",imdbScore:{min:"+rating+"}")+
            "}){totalCount pageInfo{hasNextPage} edges{node{id content(country:US,language:\"en\")"+
            "{title originalReleaseYear posterUrl genres{shortName} runtime productionCountries ageCertification scoring{imdbScore imdbVotes} externalIds{tmdbId imdbId}}}}}}";
    }

    static void Reply(HttpListenerContext ctx) {
        var request=ctx.Request;
        using (var response=ctx.Response) {
            response.StatusCode=403;
            if (!IPAddress.IsLoopback(request.RemoteEndPoint.Address) || request.Headers["Origin"]!=Origin ||
                request.UserHostName!="127.0.0.1:47691") return;
            response.Headers["Access-Control-Allow-Origin"]=Origin;
            response.Headers["Cache-Control"]="no-store";
            if (request.HttpMethod=="OPTIONS") {
                response.Headers["Access-Control-Allow-Methods"]="GET";
                response.StatusCode=204;
                return;
            }
            if(request.HttpMethod!="GET" || request.HasEntityBody) return;
            var query=Query(request.RawUrl);
            if (query==null) {response.StatusCode=400;return;}
            response.StatusCode=502;
            byte[] bytes;
            try {
                var result=Starter.Request("https://apis.justwatch.com/graphql",new {query});
                if (result.ContainsKey("errors")) return;
                var page=((Json)result["data"])["popularTitles"];
                bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(page));
            } catch (Exception) { return; }
            response.StatusCode=200;
            response.ContentType="application/json; charset=utf-8";
            response.ContentLength64=bytes.Length;
            response.OutputStream.Write(bytes,0,bytes.Length);
        }
    }

    internal static HttpListener Start() {
        // Task Scheduler may report Stopped before Windows releases the old listener.
        HttpListener server;
        for (int attempt=0;;attempt++) {
            server=new HttpListener();
            server.Prefixes.Add(Prefix);
            try { server.Start(); break; }
            catch (HttpListenerException ex) {
                server.Close();
                if (attempt==24 || ex.ErrorCode==5) throw;
                Thread.Sleep(200);
            }
        }
        // Keep upstream concurrency small even when the Home rows mount together.
        for (int i=0;i<3;i++) {
            new Thread(()=>{
                while(server.IsListening) {
                    try { Reply(server.GetContext()); }
                    catch (ObjectDisposedException) { return; }
                    catch (HttpListenerException) { if (!server.IsListening) return; }
                    catch (IOException) { /* Desktop cancelled a page. */ }
                }
            }) {IsBackground=true}.Start();
        }
        return server;
    }
}
