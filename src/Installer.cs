using SharpCompress.Archives;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
namespace ModDeck;

public record Preview(string Key,string Name,List<DepotFile> Files,bool Code,string Error){
    public string Ticket {get;init;}="";
    public string Rule {get;init;}="";
    public string Readme {get;init;}="";
    public string[] Inputs {get;init;}=[];
    public string[] Skipped {get;init;}=[];
    public long InstalledBytes {get;init;}
    public string ConflictKey {get;init;}="";
    public string ConflictPath {get;init;}="";
    public List<string> Checks {get;init;}=[];
    public List<string> Review {get;init;}=[];
}
public partial class Installer(Storage storage)
{
    sealed class Collision(string path,Pack? owner,bool sameBatch):IOException(
        owner==null?"与外部文件或目录冲突，未覆盖："+path:
        $"与{(sameBatch?"本次选择的":owner.Enabled?"已启用的":"已停用的")}「{owner.Name}」冲突，保留原文件："+path){
        public string Key=>owner?.Key??"";
        public string Target=>path;
    }
    readonly Dictionary<string,Preview> previews=new();
    string previewRoot="",previewBuild="";
    static string Clean(string s){
        s=s.Replace('\\','/');
        if(s.Length>210||s.Split('/').Any(x=>x==""||x.EndsWith('.')||x.EndsWith(' ')||x.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            Regex.IsMatch(x,@"^(con|prn|nul|aux|com[0-9]|lpt[0-9])(\..*)?$",RegexOptions.IgnoreCase)))
            throw new Exception("拒绝不安全的文件路径。");
        return s;
    }
    public static string Safe(string root,string rel){
        var current=Path.GetFullPath(root);
        foreach(var component in Clean(rel).Split('/').Prepend("")){
            current=Path.Combine(current,component);
            if((File.Exists(current)||Directory.Exists(current)) && (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
                throw new Exception("拒绝通过链接或联接点写入。");
        }
        if(!current.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("越界路径。");
        return current;
    }
    static void CheckGame(Game game){
        GuardSaves(game.Root);
        if(!Directory.Exists(game.Root)||game.Rule.Folder=="")throw new Exception("当前游戏仅支持查看或工坊订阅。");
        if(game.Updating)throw new Exception("请等待 Steam 完成安装或更新后重新扫描。");
        if(game.Rule.ProcessName!=""&&Process.GetProcessesByName(game.Rule.ProcessName).Length>0)throw new Exception("请先退出游戏。");
    }
    static bool Match(string path,string pattern)=>Regex.IsMatch(path,pattern,RegexOptions.IgnoreCase);
    static string Ext(string path)=>Path.GetExtension(path).ToLowerInvariant();
    static string Leaf(string path)=>path.Split('/').Last();
    static string Relative(string path,string name){
        var m=Regex.Match(path,@"(?:^|/)"+Regex.Escape(name)+"/(.+)$",RegexOptions.IgnoreCase);
        return m.Success?m.Groups[1].Value:"";
    }
    static Dictionary<string,string> Routes(Game g,Pack pack,List<string> paths,bool framework){
        var mapped=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if(paths.Any(p=>Match(p,@"(^|/)(fomod|options?|optionals?|variants?|alternatives?|choose one|任选|可选|二选一)(/|$)|\.(exe|msi|cmd|bat|ps1|scr|lnk|reg)$")))
            throw new Exception("含安装器、可选分支或需单独运行的程序。请按作者说明选择一个成品版本，禁止合并安装。");
        var docs=paths.Where(p=>Match(p,@"(^|/)((readme|license|changelog|安装说明|使用说明|操作说明|说明|how to use|usage)[^/]*(\.txt|\.md|\.rtf)|readme|license|modinfo\.ini|screenshot\.(png|jpg)|desktop\.ini|thumbs\.db)$")||p.StartsWith("__MACOSX/")).ToList();
        paths=paths.Except(docs).ToList();
        if(paths.Count==0)throw new Exception("压缩包没有可安装的内容。");
        void Need(bool check,string message){if(!check)throw new Exception(message);}
        void Add(string src,string dest){
            GuardSaves(src);GuardSaves(dest);
            if(mapped.Values.Contains(dest,StringComparer.OrdinalIgnoreCase))throw new Exception("包内存在重名文件。");
            mapped.Add(src,Clean(dest));
        }
        var r=g.Rule;
        if(r.Method=="lua"){
            paths.RemoveAll(p=>Match(p,@"(^|/)(cover|preview|screenshot)(?:[ _-][^/]*)?\.(png|jpe?g|webp)$")&&Relative(p,"reframework")=="");
            if(pack.Mod==1)throw new Exception("Fluffy Mod Manager 是独立工具，请单独设置。");
            if(pack.Mod==8&&pack.Source=="Nexus Mods"||Storage.KnownDD2Framework(pack)||Storage.IndexedFramework(pack)){
                var dll=paths.SingleOrDefault(p=>Leaf(p).Equals("dinput8.dll",StringComparison.OrdinalIgnoreCase));
                Need(dll!=null,"未找到适配此版的框架文件，请手动核对。");
                Need(paths.All(p=>p==dll||Leaf(p).Equals("reframework_revision.txt",StringComparison.OrdinalIgnoreCase)),"框架包与已支持的结构不符，请按作者说明核对。");
                Add(dll!,"dinput8.dll");
                return mapped;
            }
            Need(!paths.Any(p=>Leaf(p).Equals("dinput8.dll",StringComparison.OrdinalIgnoreCase)),"检测到框架 DLL，但无法确认适用于龙之信条 2。请从本游戏 N 站 #8 的文件清单选择对应版本并关联压缩包。");
            Need(framework||Catalog.Ready(r,g.Root),"需要 REFramework，请先安装或与前置一起预览。");
            Need(paths.Any(p=>Ext(p)==".lua"),"仅支持 REFramework Lua 包，其他资源请按作者说明使用 Fluffy。");
            foreach(var p in paths){
                var rel=Relative(p,"reframework");
                if(rel==""&&Ext(p)==".lua"&&paths.Count==1&&!p.Contains('/'))rel="autorun/"+Leaf(p);
                if(rel==""&&Match(p,@"^autorun/"))rel=p;
                Need((Match(rel,@"^(autorun|data)/")&&Match(rel,@"\.(lua|json|txt|ini|png|jpg|ttf|otf|csv|dds|xml|dat|cfg)$"))||Match(rel,@"^fonts/[^/]+\.(ttf|otf)$"),"包内包含不支持的脚本目录或文件："+p);
                Add(p,"reframework/"+rel);
            }
            if(paths.Any(p=>Leaf(p) is "MouseWheelCameraDistance.lua" or "HideHelmetsOutofCombat.lua"))
                RequireHotkeys(pack);
        }else if(r.Method=="archive"||r.Method=="lang"&&paths.All(p=>Ext(p)==".lang")){
            foreach(var p in paths){
                Need(Ext(p)==(r.Method=="archive"?".archive":".lang"),"仅支持独立资源包。");
                Need(r.Method!="archive"||!Match(p,@"(^|/)(archives|mods)/"),"不支持 REDmod 格式。");
                Add(p,r.Folder+"/"+Leaf(p));
            }
        }else if(r.Method=="lang"||r.Method=="crml"&&paths.Any(p=>Relative(p,"crmods")!="")){
            bool dawn=r.Method=="lang";
            var folder=dawn?"DawnOfWar4/BepInEx/plugins":"crmods";
            Need(dawn?Directory.Exists(Path.Combine(g.Root,folder)):File.Exists(Path.Combine(g.Root,"winmm.dll"))&&!File.Exists(Path.Combine(g.Root,"xinput1_4.dll")),
                dawn?"需要先手动安装并运行一次本游戏的 BepInEx 6。":"请先核对 DLL Mod Loader，避免与 CRML 混用。");
            Need(paths.Any(p=>Ext(p)==".dll"),"未找到插件。");
            foreach(var p in paths){
                var rel=Relative(p,dawn?"plugins":"crmods");
                Need(rel!=""&&Match(rel,@"\.(dll|json|ini|cfg|png|txt|xml|pdb|js|toml)$")&&(dawn||rel.Count(c=>c=='/')<=1),"插件结构无法确认："+p);
                Add(p,folder+"/"+rel);
            }
        }else{
            Need(Catalog.Ready(r,g.Root),"请先安装前置 "+r.Loader);
            if(r.Method=="crml")Need(!File.Exists(Path.Combine(g.Root,"winmm.dll")),"疑似多个加载器，请先检查。");
            string manifest=r.Method=="pawn"?"manifest.xml":r.Method=="smapi"?"manifest.json":"mod.ini";
            var files=paths.Where(p=>Leaf(p).Equals(manifest,StringComparison.OrdinalIgnoreCase)).ToArray();
            Need(files.Length==1,"只接受含一份 "+manifest+" 的成品包。");
            var prefix=files[0][..^manifest.Length];
            var dir=prefix==""?Path.GetFileNameWithoutExtension(pack.Filename):Leaf(prefix.TrimEnd('/'));
            if(dir.Equals(r.Folder,StringComparison.OrdinalIgnoreCase))dir=Path.GetFileNameWithoutExtension(pack.Filename);
            if(r.Method=="crml")Need(paths.Any(p=>Ext(p)==".wasm"),"缺少 .wasm");
            if(r.Method=="pawn")Need(paths.Any(p=>Ext(p)==".dll"),"未发现已编译 DLL，请选择成品包。");
            foreach(var p in paths){
                Need(p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&!Match(p,@"\.(exe|cmd|ps1|bat|vbs|js|msi|url|lnk|csproj|cs|reg|scr|com|hta|sys|pif|jar)$")&&(r.Method!="crml"||Ext(p)!=".dll"),"无法安全部署："+p);
                Add(p,r.Folder+"/"+dir+"/"+p[prefix.Length..]);
            }
        }
        return mapped;
    }
    static void Validate(string src,string dest){
        if(new FileInfo(src).Length==0)throw new Exception("拒绝空文件："+dest);
        if(Ext(dest)==".dll"){
            using var stream=File.OpenRead(src);
            if(stream.ReadByte()!=77||stream.ReadByte()!=90)throw new Exception("DLL 格式异常。");
        }
        if(Leaf(dest).Equals("manifest.xml",StringComparison.OrdinalIgnoreCase)){
            using var xml=XmlReader.Create(src,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=1048576});
            XDocument.Load(xml);
        }
        if(Leaf(dest).Equals("manifest.json",StringComparison.OrdinalIgnoreCase)){
            using var doc=JsonDocument.Parse(File.ReadAllBytes(src),new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
            if(!doc.RootElement.TryGetProperty("UniqueID",out _))throw new Exception("不是 SMAPI 清单。");
        }
    }
    string Stage(Pack p,int i)=>Safe(storage.Folder(p),"stage/"+i);
    static string Describe(Game g,Pack p,string first)=>g.Rule.Method switch{
        "lua"=>p.Mod==8?"REFramework 主文件 · 仅 DD2 专用包":"REFramework · 自动加载脚本与附属资源",
        "archive"=>"传统 Archive 资源包",
        "lang"=>first.StartsWith("Lang/")?"新增语言文件 · 需在游戏内选择":"BepInEx 插件 · 保留插件子目录",
        "crml"=>first.StartsWith("crmods/")?"DLL Mod Loader 插件":"CRML · Wasm 包",
        "pawn"=>"本地成品包 · 在游戏中审批并启用",
        "smapi"=>"SMAPI 独立模组目录",
        _=>g.Rule.Label
    };
    static string ReadNote(Dictionary<string,IArchiveEntry> entries){
        var readme=entries.FirstOrDefault(e=>Match(Leaf(e.Key),@"^(readme|安装说明|使用说明|操作说明|说明|how to use|usage|controls)[^/]*\.(txt|md)$")&&e.Value.Size is >0 and <=131072);
        if(readme.Value==null)return "";
        using var stream=readme.Value.OpenEntryStream();
        using var reader=new StreamReader(stream,true);
        var text=new char[3500];
        var len=reader.ReadBlock(text,0,text.Length);
        return new string(text,0,len)+(len==text.Length?"…":"");
    }
    const string HotkeysFile="reframework/autorun/Hotkeys/Hotkeys.lua";
    static bool HasHotkeys(IEnumerable<DepotFile> files)=>files.Any(f=>f.Path.Equals(HotkeysFile,StringComparison.OrdinalIgnoreCase));
    internal static void RequireHotkeys(Pack p){
        if(p.Mod==30)return;
        p.UsesHotkeys=true;
        if(!p.Requires.Any(r=>r.Id==30&&!r.Optional))p.Requires.Add(new(30,"_ScriptCore · Hotkeys","required",false));
    }
    static bool ImportsHotkeys(string stage){
        // A bounded inspection of literal imports, without evaluating any Lua.
        using var reader=new StreamReader(stage,true);
        var buffer=new char[65536];
        int count=reader.ReadBlock(buffer,0,buffer.Length);
        return Regex.IsMatch(new string(buffer,0,count),"""(?m)^[ \t]*(?:local[ \t]+)?(?:[a-zA-Z_]\w*[ \t]*=[ \t]*)?require[ \t]*(?:\([ \t]*)?["']Hotkeys[./]Hotkeys["']""");
    }
    static bool ExternalHotkeys(Game g){
        var path=Safe(g.Root,HotkeysFile);
        return File.Exists(path)&&new FileInfo(path).Length>0;
    }
    static void CheckHotkeys(Game game,Pack p,bool provided){
        if(game.Id==Catalog.DD&&p.UsesHotkeys&&!provided&&!ExternalHotkeys(game))
            throw new InvalidOperationException("缺少 _ScriptCore 的 Hotkeys.lua。请将包含 Hotkeys 的前置与主模组一起安装。");
    }
    // Follow only mandatory links. A cycle must never silently pass a one-click preview.
    static void CheckCycle(Pack root,IReadOnlyCollection<Pack> active){
        if(root.Mod<=0||root.Requires.Count==0)return;
        var path=new HashSet<int>();
        var visited=new HashSet<int>();
        void Visit(Pack p){
            if(path.Contains(p.Mod))throw new InvalidOperationException("检测到循环依赖，请核对作者说明："+p.Name);
            if(!visited.Add(p.Mod))return;
            if(path.Count>=64)throw new InvalidOperationException("前置层级过深，请先核对作者说明。");
            path.Add(p.Mod);
            foreach(var dep in p.Requires.Where(r=>r.Id>0&&!r.Optional)){
                var other=active.FirstOrDefault(x=>x.Mod==dep.Id);
                if(other!=null)Visit(other);
            }
            path.Remove(p.Mod);
        }
        Visit(root);
    }
    void Dependencies(Game game,Pack p,IReadOnlyCollection<Pack> batch,List<string> checks,List<string> review){
        var active=storage.Data.Packs.Where(a=>a!=retiring&&a.Game==game.Id&&a.Enabled).Concat(batch).Distinct().ToList();
        CheckCycle(p,active);
        if(p.Mod>0&&active.Any(x=>x!=p&&x.Mod==p.Mod))throw new Exception("同一模组存在多个文件版本。请先核实作者的组合要求，不自动合并。");
        if(game.Id==Catalog.DD&&p.Mod is 150 or 1311&&active.Any(x=>x.Mod==(p.Mod==150?1311:150)))
            throw new Exception("作者标注 Clock 与 _NickCore 不兼容，请只启用其中一个。");
        foreach(var dep in p.Requires.Where(d=>!d.Optional)){
            var target=dep.Id==0?null:active.FirstOrDefault(x=>x.Mod==dep.Id&&x!=p);
            if(target!=null){
                if(target.Enabled&&(target.Root!=game.Root||target.Build!=game.Build||target.Files.Any(f=>{
                    var file=Safe(game.Root,f.Path);
                    return !File.Exists(file)||Storage.Digest(file)!=f.Hash;
                })))throw new Exception("前置文件或游戏版本已变化，请在已安装页检查 "+dep.Name);
                checks.Add(dep.Name+" · "+(target.Enabled?"已部署":"本次同时安装")+" "+target.Version);
                if(dep.Notes!=""&&!dep.Notes.Equals("required",StringComparison.OrdinalIgnoreCase))review.Add(dep.Name+" · "+dep.Notes);
            }else if(game.Id==Catalog.DD&&dep.Id==8&&Catalog.Ready(game.Rule,game.Root))checks.Add("检测到框架文件，请核实版本");
            else if(dep.Id>0&&storage.Data.Packs.Any(x=>x.Game==game.Id&&x.Mod==dep.Id&&x.Installed&&!x.Enabled))
                throw new Exception(dep.Name+" 已停用，请先启用该前置。");
            else if(game.Id==Catalog.DD&&p.UsesHotkeys&&dep.Id==30&&ExternalHotkeys(game))
                checks.Add("检测到 Hotkeys.lua，请核对外部前置版本");
            else review.Add("请确认已单独处理前置 "+dep.Name+" "+dep.Notes);
        }
    }
    Preview Inspect(Game g,Pack p,bool re,Dictionary<string,Pack> planned,List<Pack> batch,string branch,Repair? repair,CancellationToken cancel){
        if(p.Game!=g.Id||p.Installed||!p.Cached||Storage.Digest(storage.FileOf(p))!=p.Hash)throw new Exception("包状态或校验异常，请重新导入。");
        CheckGame(g);
        var path=storage.FileOf(p);
        var archive=Match(path,@"\.(7z|rar|zip)$");
        using var opened=archive?ArchiveFactory.OpenArchive(path):null;
        var entries=new Dictionary<string,IArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        long bytes=0;
        if(opened!=null){
            foreach(var entry in opened.Entries){
                cancel.ThrowIfCancellationRequested();
                if(entry.IsDirectory)continue;
                if(entry.IsEncrypted||!string.IsNullOrEmpty(entry.LinkTarget)||entry.Size<0||entry.Size>Storage.Limit||(bytes+=entry.Size)>Storage.Limit||entries.Count>=3000)throw new Exception("不接受加密、链接、超大或过多文件。");
                entries.Add(Clean(entry.Key??""),entry);
            }
        }
        var checks=new List<string>();var review=new List<string>();
        var paths=archive?entries.Keys.ToList():[Clean(p.Filename)];
        foreach(var input in paths)GuardSaves(input);
        var readme=ReadNote(entries);
        diagnosticInputs=paths.ToArray();diagnosticNotes=readme;
        if(p.Index.Count>0){
            if(p.Index.Count!=entries.Count||p.Index.Any(row=>!entries.TryGetValue(row.Path,out var entry)||entry.Size!=row.Size))
                throw new Exception("包内路径或解压大小与 N 站此文件版本的清单不同，请重新核对文件。");
            checks.Add("与 N 站文件清单一致 · "+p.Index.Count+" 项路径和大小");
        }else if(p.Source=="Nexus Mods")review.Add("N 站未提供完整文件清单，请对照作者原页确认版本和内容。");
        else if(p.Source is Storage.DirectSource or Storage.BrowserSource)review.Add("网页下载包未与 N 站完整清单比对，请核对来源、版本和作者要求。");
        if(Storage.KnownDD2Framework(p)&&p.Source!="Nexus Mods"){
            review.Add("识别为龙之信条 2 的 REFramework 01422（N 站 #8）。文件指纹仅用于识别，请确认来自可信的作者页面。");
        }else if(p.Mod>0&&p.Source!="Nexus Mods"&&p.Index.Count>0)review.Add("已关联 N 站清单，请确认包的来源和文件版本。");
        Dependencies(g,p,batch,checks,review);
        Dictionary<string,string> map;
        if(branch!=""){
            if(batch.Count!=1||!Variants(g,paths).Contains(branch))throw new InvalidDataException("版本选择已失效。");
            var selection=paths.Where(x=>x.StartsWith(branch,StringComparison.Ordinal)).Select(x=>x[branch.Length..]).ToList();
            map=Routes(g,p,selection,re).ToDictionary(x=>branch+x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
            review.Add("只安装分支 "+branch+"，请核对作者要求和下方忽略的文件。");
        }else if(repair!=null)map=RepairRoutes(g,p,paths,re,repair,review);
        else map=Routes(g,p,paths,re);
        if(map.Count==0)throw new Exception("未识别可部署的文件。");
        long installedBytes=archive?map.Keys.Sum(key=>entries[key].Size):p.Size;
        storage.CheckSpace(g.Id,storage.Home,installedBytes);
        Directory.CreateDirectory(Path.GetDirectoryName(Stage(p,0))!);
        var output=new List<DepotFile>();
        foreach(var (src,dest) in map){
            cancel.ThrowIfCancellationRequested();
            var file=Safe(g.Root,dest);
            if(planned.TryGetValue(dest,out var other))throw new Collision(dest,other,true);
            var owner=storage.Data.Packs.FirstOrDefault(x=>x.Game==g.Id&&x.Files.Any(f=>f.Path.Equals(dest,StringComparison.OrdinalIgnoreCase)));
            if((owner!=null||File.Exists(file)||Directory.Exists(file))&&!(owner!=null&&owner==retiring&&File.Exists(file)))throw new Collision(dest,owner,false);
            string stage=Stage(p,output.Count);
            if(!archive)File.Copy(path,stage,true);
            else{
                using var input=entries[src].OpenEntryStream();
                using var tmp=File.Create(stage);
                var buffer=new byte[65536];int n;
                while((n=input.Read(buffer))>0){
                    cancel.ThrowIfCancellationRequested();
                    if(tmp.Length+n>entries[src].Size)throw new Exception("解压大小异常。");
                    tmp.Write(buffer,0,n);
                }
                if(tmp.Length!=entries[src].Size)throw new Exception("解压不完整。");
            }
            Validate(stage,dest);
            if(g.Id==Catalog.DD&&Ext(dest)==".lua"&&!map.Values.Contains(HotkeysFile,StringComparer.OrdinalIgnoreCase)&&ImportsHotkeys(stage))
                RequireHotkeys(p);
            output.Add(new(dest,Storage.Digest(stage)));
        }
        if(g.Id==Catalog.DD&&p.UsesHotkeys){
            CheckHotkeys(g,p,planned.ContainsKey(HotkeysFile)||HasHotkeys(output));
            checks.Add(planned.ContainsKey(HotkeysFile)?"Hotkeys.lua 将随前置一起安装":"已找到所需的 Hotkeys.lua");
        }
        foreach(var f in output)planned.Add(f.Path,p);
        return new(p.Key,p.Name,output,output.Any(f=>Match(f.Path,@"\.(dll|lua|wasm|js)$")),""){
            Rule=Describe(g,p,output[0].Path),Readme=readme,Inputs=map.Keys.ToArray(),InstalledBytes=installedBytes,
            Skipped=paths.Except(map.Keys).ToArray(),Checks=checks,Review=review};
    }
    public List<Preview> PreviewAll(Game game,List<Pack> packs)=>PreviewCore(game,packs,"");
    List<Preview> PreviewCore(Game game,List<Pack> packs,string branch,Dictionary<string,Repair>? repairs=null,CancellationToken cancel=default){
        storage.MatchDownloads();
        previews.Clear();previewBuild=game.Build;previewRoot=game.Root;
        lastError="";ticket=Guid.NewGuid().ToString("N");lastGame=game.Id;
        lastPacks=packs.Select(p=>(p.Key,p.Hash)).ToArray();
        var result=new List<Preview>();var planned=new Dictionary<string,Pack>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in packs.Distinct().OrderBy(x=>game.Id==Catalog.DD?x.Mod==8?0:x.Mod==30?1:2:0)){
            diagnosticInputs=[];diagnosticNotes="";
            try {
                storage.ClearStage(p);
                cancel.ThrowIfCancellationRequested();
                var data=Inspect(game,p,planned.ContainsKey("dinput8.dll"),planned,packs,branch,repairs?.GetValueOrDefault(p.Key),cancel) with {Ticket=ticket};
                if(repairs!=null)data.Review.Add("智能体试装方案，请核对文件去向和跳过的内容。");
                previews.Add(p.Key,data);result.Add(data);
            }
            catch(OperationCanceledException){throw;}
            catch(Exception e){
                var conflict=e as Collision;
                result.Add(new(p.Key,p.Name,[],false,e.Message){Inputs=diagnosticInputs,Readme=diagnosticNotes,Ticket=ticket,
                    ConflictKey=conflict?.Key??"",ConflictPath=conflict?.Target??""});
            }
        }
        lastPreview=result;BuildChoices(game,packs,branch);
        return result;
    }
    public void Change(Game g,List<Pack> packs,string action,bool reviewed=false,bool trusted=false){
        CheckGame(g);
        if(action is not ("install" or "enable" or "disable" or "uninstall"))throw new Exception("未知操作。");
        if(packs.Count==0)throw new Exception("请选择要管理的模组。");
        var changes=new List<(string Src,string Dest,string Hash)>();
        bool add=action is "install" or "enable";
        if(action=="install"&&(previewRoot!=g.Root||previewBuild!=g.Build||packs.Count!=previews.Count||previews.Count!=lastPacks.Length||packs.Any(p=>!previews.ContainsKey(p.Key))))
            throw new Exception("游戏版本、目录或预览项目已变化，请重新预览。");
        if(action=="install"&&ticket==trialTicket&&Gaps(g,packs).Length>0)
            throw new Exception("试装后前置状态变化，请重新检查。");
        if(!add&&packs.Any(p=>p.Enabled&&p.Mod>0&&storage.Data.Packs.Any(x=>x.Game==g.Id&&x.Enabled&&!packs.Contains(x)&&x.Requires.Any(r=>r.Id==p.Mod&&!r.Optional))))
            throw new Exception("仍有启用中的模组依赖此项，请先停用它们。");
        bool includesFramework=g.Id==Catalog.DD&&packs.Any(p=>p.Mod==8);
        if(!add&&includesFramework&&storage.Data.Packs.Any(x=>x.Game==g.Id&&x.Enabled&&!packs.Contains(x)))throw new Exception("请先停用依赖此框架的模组。");
        var affected=packs.ToList();
        if(retiring!=null){
            if(action!="install"||packs.Count!=1)throw new InvalidOperationException("版本操作无效。");
            affected.Insert(0,retiring);
            for(int i=0;i<retiring.Files.Count;i++){
                var (actual,stage)=ManagedPair(g,retiring,i);
                changes.Add((actual,stage,retiring.Files[i].Hash));
            }
        }
        var before=affected.Select(p=>(p,p.Files,p.Enabled,p.Root,p.Build,p.PackageGuide)).ToArray();
        foreach(var p in packs){
            if(g.Id!=p.Game||(!add||action=="enable")&&g.Root!=p.Root)throw new Exception("游戏位置发生变化，请重新检查。");
            if(action=="install"?p.Installed:!p.Installed||action!="uninstall"&&p.Enabled==add)throw new Exception("状态已变化。");
            if(action=="enable"&&p.Build!=g.Build)throw new Exception("游戏版本已改变，请卸载旧记录，核实兼容性后重新预览安装。");
            var files=action=="install"?previews[p.Key].Files:p.Files;
            if(add){
                if(g.Id==Catalog.DD&&p.UsesHotkeys)
                    CheckHotkeys(g,p,packs.Any(x=>HasHotkeys(action=="install"?previews[x.Key].Files:x.Files)));
                var warnings=new List<string>();Dependencies(g,p,packs,[],warnings);
                if(action=="install"){
                    var view=previews[p.Key];
                    if(view.Code&&!trusted)throw new InvalidOperationException("包中含可执行代码，须单独确认信任后才能安装。");
                    if((view.Review.Count>0||warnings.Count>0)&&!reviewed)throw new Exception("请先核实尚未确认的前置和文件信息。");
                    if(!lastPacks.Contains((p.Key,p.Hash))||Storage.Digest(storage.FileOf(p))!=p.Hash)throw new Exception("预览后模组包已发生变化。");
                }
                var first=files[0].Path;
                if(first.StartsWith("DawnOfWar4/")&&!Directory.Exists(Safe(g.Root,"DawnOfWar4/BepInEx/plugins")))throw new Exception("请先检查 BepInEx。");
                if(first.StartsWith("crmods/")&&(!File.Exists(Safe(g.Root,"winmm.dll"))||File.Exists(Safe(g.Root,"xinput1_4.dll"))))throw new Exception("请先检查 DLL Mod Loader。");
                if(first.StartsWith("crml/")&&(!Catalog.Ready(g.Rule,g.Root)||File.Exists(Safe(g.Root,"winmm.dll"))))throw new Exception("请先检查 CRML 加载器。");
                if(g.Rule.Method=="smapi"&&!Catalog.Ready(g.Rule,g.Root))throw new Exception("请先检查 SMAPI。");
            }
            if(add&&g.Id==Catalog.DD&&!includesFramework&&!Catalog.Ready(g.Rule,g.Root))throw new Exception("未检测到 REFramework。");
            if(action=="uninstall"&&!p.Enabled)continue;
            for(int i=0;i<files.Count;i++){
                var file=files[i];
                GuardSaves(file.Path);
                string src=Stage(p,i),dst=Safe(g.Root,file.Path);
                if(!add)(src,dst)=(dst,src);
                if(!File.Exists(src)||Storage.Digest(src)!=file.Hash)throw new Exception("文件缺失或已改动，保留现场："+file.Path);
                if(File.Exists(dst)&&!OwnedByRetiring(file.Path)||Directory.Exists(dst))throw new Exception("发现文件冲突："+file.Path);
                changes.Add((src,dst,file.Hash));
            }
        }
        storage.Data.LastSwitch.TryGetValue(g.Id,out var undo);
        if(add)storage.CheckSpace(g.Id,g.Root,Path.GetPathRoot(storage.Home)==Path.GetPathRoot(g.Root)?0:
            changes.Where(c=>c.Dest.StartsWith(g.Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)).Sum(c=>new FileInfo(c.Src).Length));
        ApplyMoves(changes,()=>{
            if(retiring!=null){retiring.Enabled=false;retiring.Files=[];retiring.Root="";retiring.Build="";}
            foreach(var p in packs){
                if(action=="install"){p.Files=previews[p.Key].Files;p.Root=g.Root;p.Build=g.Build;p.PackageGuide=previews[p.Key].Readme;}
                if(action=="uninstall"){p.Files=[];p.Root="";p.Build="";}
                p.Enabled=add;
            }
            storage.Data.LastSwitch.Remove(g.Id);
            storage.LogOperation(g,retiring==null?action:"replace",affected);
        },()=>{
            foreach(var (p,files,enabled,root,build,guide) in before){p.Files=files;p.Enabled=enabled;p.Root=root;p.Build=build;p.PackageGuide=guide;}
            if(undo!=null)storage.Data.LastSwitch[g.Id]=undo;
        });
        if(action=="uninstall")foreach(var (p,files,_,_,_,_) in before)
            for(int i=0;i<files.Count;i++)if(File.Exists(Stage(p,i))&&Storage.Digest(Stage(p,i))==files[i].Hash)File.Delete(Stage(p,i));
    }
    void ApplyMoves(List<(string Src,string Dest,string Hash)> changes,Action update,Action restore){
        var tasks=storage.Data.Tasks;var history=storage.Data.History;
        var completed=new Stack<(string Src,string Dest)>();
        try{
            foreach(var c in changes){
                Directory.CreateDirectory(Path.GetDirectoryName(c.Dest)!);
                File.Move(c.Src,c.Dest);
                completed.Push((c.Src,c.Dest));
                if(Storage.Digest(c.Dest)!=c.Hash)throw new Exception("目标校验失败。");
            }
            update();storage.Save();previews.Clear();ticket="";lastPreview=[];choices.Clear();
        }catch{
            storage.Data.Tasks=tasks;storage.Data.History=history;
            restore();
            bool partial=false;
            foreach(var (src,dest) in completed){
                try{File.Move(dest,src);}catch(Exception){partial=true;}
            }
            if(partial)throw new IOException("部分文件无法撤回，请先备份现场，再到「已安装」检查文件。");
            throw;
        }
    }
}
