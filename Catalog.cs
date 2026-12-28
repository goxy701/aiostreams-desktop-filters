using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

static class Catalog {
    public static void Require(bool ok, string problem) {
        if (!ok) throw new InvalidOperationException(problem);
    }
    public static string Resource(string name) {
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
            return r.ReadToEnd().Replace("\r\n","\n");
    }
    static string Hash(string data) {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-","").ToLowerInvariant();
    }
    static Match Unique(string source, string pattern, string label) {
        var matches = Regex.Matches(source, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(3));
        Require(matches.Count == 1, "Unsupported Desktop layout: " + label);
        return matches[0];
    }
    // Ignore short bundler aliases, but preserve field names, strings and binding relationships.
    static string Component(string source, string start, string expected) {
        int index = Unique(source, start, "catalog").Index;
        string tail = source.Substring(index, Math.Min(12000, source.Length-index));
        var end = Regex.Match(tail, @"}(?=function [\w$]+\(|let [\w$]+=)");
        Require(end.Success, "Cannot isolate catalog component");
        string body = tail.Substring(0,end.Index+1);
        var aliases = new Dictionary<string,int>();
        string shape = Regex.Replace(body, @"""(?:\\.|[^""\\])*""|[a-zA-Z_$][a-zA-Z0-9_$]*", m => {
            string word = m.Value;
            if (word[0]=='"' || word.Length>3 || (body[m.Index-1]=='.' && !(m.Index>=3 && body.Substring(m.Index-3,3)=="...")) ||
                (body[m.Index+m.Length]==':' && ",{".Contains(body[m.Index-1].ToString()))) return word;
            if (!aliases.ContainsKey(word)) aliases.Add(word,aliases.Count);
            return "#"+aliases[word];
        });
        Require(Hash(shape)==expected, "Desktop changed its catalog layout. Wait for a compatible filter release.");
        return body;
    }
    static string Patch(string body, string q, string items, string enabled, string jsx, string react) {
        Action<string,string> replace = (before,after) => {
            int pos = body.IndexOf(before,StringComparison.Ordinal);
            Require(pos>=0 && pos==body.LastIndexOf(before,StringComparison.Ordinal),"Catalog code changed");
            body = body.Replace(before,after);
        };
        string raw = q+".data?.pages.flatMap(e=>e.Items??[])??[]";
        string parent=q=="S"?"a":"t";
        // Include the selection in Desktop's query key. Native libraries keep their own genre.
        replace(","+q+"=",",aioPrefs="+react+".useState(['','','']),"+q+"=");
        if(q=="S") {
            replace("{filter:p,types:d","{genre:localViews.has(a)?aioPrefs[0]:void 0,filter:p,types:d");
            replace("t.Name===d?.Name","(t.Name===d?.Name||localViews.get(a)?.provider==='all'&&localViews.get(t.Id)?.provider==='all')");
            var filter=Unique(body,@"\(0,[\w$]+\.jsx\)\([\w$]+,\{pick:""press"",name:""filter""","filter");
            replace(filter.Value,"!localViews.has(a)&&"+filter.Value);
        } else replace("types:a,genre:n})","types:a,genre:localViews.has(t)?aioPrefs[0]:n})");
        string all = q=="S" ? ",o.some(v=>v.Id==='local-movies-all')&&localViews.get(a)?.provider!=='all'?()=>M(b==='Movie'?'local-movies-all':'local-tvshows-all',b):null" : "";
        replace(items+"="+raw,"extra=useAioFilters("+q+","+raw+","+enabled+","+parent+",aioPrefs"+all+"),"+items+"=extra.items");
        replace("(()=>{"+q+".hasNextPage","(()=>{!extra.manual&&!extra.failed&&"+q+".hasNextPage");
        replace("\"800px\",[","\"800px\",[extra.manual,extra.key,");
        string grid = "(0,"+jsx+".jsx)(\"div\",{\"data-nav-start\":!0";
        replace("children:["+grid,"children:[extra.controls,"+grid);
        replace("!"+q+".isLoading&&!"+items+".length","!extra.loading&&!extra.failed&&!"+q+".isLoading&&!"+items+".length");
        if (q=="S") {
            replace("C=u||!S.hasNextPage","C=extra.active||extra.local?void 0:u||!S.hasNextPage");
            replace("S.isError?", "S.isError&&!S.data&&!extra.local?");
        }
        return body;
    }
    static string Build(string source) {
        Require(!source.Contains("useAioFilters") && source.StartsWith("(()=>{") && source.TrimEnd().EndsWith("})();"),
                "Incomplete or unrecognized Desktop script");
        string discover = Component(source,@"function ([\w$]+)\(e\)\{let t,\{viewId:a,genre:n,kind:i\}",
            "e4c183c0202c21f6b54f72f3d6f4aff9c8767bd31026b680d12db09a992e9c07");
        string collection = Component(source,@"function ([\w$]+)\(e\)\{let\{parentId:t,types:a,genre:n\}=e,\{client:i\}",
            "278858e9a988e6a3fda4fb8b1111c0e1edd858556f4c69d150e52332245b571c");
        string react = Unique(discover,@"=([\w$]+)\.useMemo\(","React").Groups[1].Value;
        string jsx = Unique(discover,@"return\(0,([\w$]+)\.jsx\)\(","JSX").Groups[1].Value;
        var picker = Unique(source,@"function ([\w$]+)\(e\)\{let\{name:t,label:a,bare:n=!1,sections:i,value:s,onChange:r,className:l\}=e,\[o,d\]=([\w$]+)\.useState","picker");
        const string signature=".forwardRef((e,t)=>{let{children:a,size:n,className:i,rounded:s=!1,contentWidth:r=!1,intent:l,leftIcon:o,rightIcon:d";
        int pos=source.IndexOf(signature,StringComparison.Ordinal);
        Require(pos>=32 && pos==source.LastIndexOf(signature,StringComparison.Ordinal),"Unsupported Desktop layout: button");
        var button = Unique(source.Substring(pos-32,32),@"(?<![\w$])([\w$]+)=([\w$]+)$","button");
        Require(pos < source.IndexOf(discover,StringComparison.Ordinal) && picker.Groups[2].Value==react &&
            button.Groups[2].Value==react && collection.Contains("(0,"+jsx+".jsxs)"),"UI bindings changed");
        string bindings = string.Join(",",react,jsx,picker.Groups[1].Value,button.Groups[1].Value);
        const string get="get(e,t,a){return this.request(\"GET\",e,{query:t,signal:a})}";
        const string image="if(!t||!n)return null;let s=\"Backdrop\"===a?";
        Require(source.Contains(get) && source.Contains(image),"Desktop catalog client changed");
        source=source.Replace(get,get.Replace("return this.request","if((e==='/Items'||e==='/Genres')&&localViews.has(t?.ParentId))return localCatalog(e,t,a);return this.request"))
                     .Replace(image,@"if(typeof n==='string'&&/^local-jw:[0-9]+$/.test(n))return 'https://images.justwatch.com/poster/'+n.slice(9)+'/s592';"+image);
        const string page="getNextPageParam:(e,t)=>{let a=t.reduce";
        const string home="()=>c.data?.pages.flatMap(e=>e.Items??[])??[]";
        Require(source.Contains(page) && source.Contains(home),"Desktop paging changed");
        source=source.Replace(page,"getNextPageParam:(e,t)=>{if(e.aioNext!==void 0)return e.aioNext??void 0;let a=t.reduce")
                     .Replace(home,"()=>aioUnique(c.data?.pages.flatMap(e=>e.Items??[])??[])");
        // The client and the grids may live in separate bundled modules.
        source = source.Insert("(()=>{".Length,Resource("services.js").Replace("/*providers*/[]",Resource("providers.json").Trim())+"\n");
        string hook = "const useAioFilters=((F,D,fh,fR)=>{\n"+Resource("filters.js")+
            "\nreturn useAioFilters;\n})("+bindings+");\n";
        // Home and Discover share this selector, including cached server responses.
        var views = Unique(source,@"Items:e\.Items\?\.filter\(e=>!e\.CollectionType\|\|[\w$]+\.has\(e\.CollectionType\)\)","library selector");
        source = source.Replace(views.Value,"Items:catalogServices("+views.Value.Substring(6)+")");
        return source.Replace(discover,hook+Patch(discover,"S","I","!u",jsx,react))
                     .Replace(collection,Patch(collection,"s","r","true",jsx,react));
    }
    public static void Write(string file, byte[] data, Action verify) {
        string temp = file+"."+Guid.NewGuid()+".tmp";
        try {
            File.WriteAllBytes(temp,data);
            Require(new FileInfo(temp).Length==data.Length,"Incomplete write");
            verify();
            if (File.Exists(file)) File.Replace(temp,file,null);
            else File.Move(temp,file);
        } finally { File.Delete(temp); }
    }
    public static string Apply(string web, string mode, Func<bool> enabled) {
        string html = Path.Combine(web,"index.html");
        string index = File.ReadAllText(html);
        var tag = Unique(index,@"<script\b[^>]*?\bsrc=[""']((?:\./)?static/js/index\.[a-zA-Z0-9_-]+(?:\.filters-[a-f0-9]{12})?\.js)[""'][^>]*>","startup script");
        Require(!Regex.IsMatch(tag.Value,@"\bintegrity\s*=",RegexOptions.IgnoreCase),"Desktop uses script integrity checks");
        string current = tag.Groups[1].Value;
        string original = Regex.Replace(current,@"\.filters-[a-f0-9]{12}\.js$",".js");
        string file = Path.Combine(web,original);
        string source = File.ReadAllText(file);
        Require(source.Length>10000,"Incomplete Desktop bundle");
        Action unchanged = () => Require(enabled() && index==File.ReadAllText(html) && source==File.ReadAllText(file),
                                          "Desktop changed during repair. Try again.");
        string target = original;
        if (mode!="remove") {
            string code = Build(source);
            target = original.Substring(0,original.Length-3)+".filters-"+Hash(code).Substring(0,12)+".js";
            string patched = Path.Combine(web,target);
            bool valid = File.Exists(patched) && File.ReadAllText(patched)==code;
            if (mode=="check") Require(valid && current==target,"Repair needed");
            if (!valid) Write(patched,Encoding.UTF8.GetBytes(code),unchanged);
        }
        if (current!=target) {
            string next = index.Replace(tag.Value,tag.Value.Replace(current,target));
            Write(html,Encoding.UTF8.GetBytes(next),unchanged);
            Require(File.ReadAllText(html)==next,"Startup verification failed");
            if (current!=original) File.Delete(Path.Combine(web,current));
        }
        return (target==original?"Original":"Active")+" | "+Path.GetFileName(target);
    }
}
