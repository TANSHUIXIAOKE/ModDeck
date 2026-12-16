using Microsoft.Win32;
using System.Text.Json.Serialization;
namespace ModDeck;

public record Game(string Id,string Name,string Root,string Build,long Last,int Minutes,bool Tool,bool Updating,Rule Rule,bool Ready,
    string Hero,string Cover,string Icon,List<External> External,bool Manual=false);
public record PersonalGame(string Id,string Name,string Root);
public record External(string Name,string Item,string Origin);
public record Library(List<string> Roots,List<Game> Games,List<string> Issues);

public class Steam
{
    public readonly Dictionary<string,string> Art = new();
    static string Get(string vdf,string key) => Regex.Match(vdf,"\""+key+"\"\\s*\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value.Replace(@"\\",@"\");
    static long Num(string s)=>long.TryParse(s,out var n)?n:0;
    public static string DefaultRoot()
    {
        foreach (var (key,value) in new[]{(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath"),(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),(@"HKEY_LOCAL_MACHINE\Software\Valve\Steam","InstallPath")})
        {
            try { if(Registry.GetValue(key,value,null) is string s && Directory.Exists(Path.Combine(s,"steamapps"))) return Path.GetFullPath(s); } catch {}
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
    }
    static Dictionary<string,(long last,int minutes)> PlayHistory(string root)
    {
        var entries = new Dictionary<string,(long,int)>();
        try {
            var cfg=Directory.EnumerateDirectories(Path.Combine(root,"userdata"))
              .Select(u=>new FileInfo(Path.Combine(u,"config","localconfig.vdf")))
              .Where(f=>f.Exists).OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault();
            if(cfg==null)return entries;
            string app=""; long last=0; int minutes=0;
            foreach(var line in File.ReadLines(cfg.FullName)){
                var m=Regex.Match(line,"^\\s*\"(\\d+)\"\\s*$");
                if(m.Success){app=m.Groups[1].Value;last=0;minutes=0;continue;}
                if(app=="")continue;
                if(line.Contains("\"LastPlayed\"",StringComparison.OrdinalIgnoreCase))last=Num(Get(line,"LastPlayed"));
                else if(line.Contains("\"Playtime\"",StringComparison.OrdinalIgnoreCase))minutes=(int)Num(Get(line,"Playtime"));
                else continue;
                if(last>0)entries[app]=(last,minutes);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return entries;
    }

    static readonly Dictionary<string,string[]> Markers=new(){
        [Catalog.DD]=["DD2.exe"],[Catalog.Pawn]=["Probably Stolen.exe"],[Catalog.Control]=["CONTROLResonant.exe"],
        [Catalog.Dawn]=["DawnOfWar4.exe"],["413150"]=["Stardew Valley.exe","StardewModdingAPI.exe"],
        ["1091500"]=[@"bin\x64\Cyberpunk2077.exe"],[Catalog.Wilds]=["MonsterHunterWilds.exe"]
    };
    public static string Identify(string path)=>Markers.FirstOrDefault(x=>x.Value.Any(f=>File.Exists(Path.Combine(path,f)))).Key??"";
    public static string LibraryRoot(string path){
        var dir=new DirectoryInfo(path);
        if(dir.Name.Equals("common",StringComparison.OrdinalIgnoreCase)&&dir.Parent?.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)==true)dir=dir.Parent;
        if(dir.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)&&dir.Parent!=null)dir=dir.Parent;
        if(!Directory.Exists(Path.Combine(dir.FullName,"steamapps")))throw new InvalidDataException("请选择 Steam 库、steamapps 或其 common 目录。");
        return dir.FullName;
    }
    public static PersonalGame MakeGame(string root,string name,bool useRule){
        var directory=new DirectoryInfo(root);
        if(directory.Parent==null||!directory.Exists||directory.FullName.StartsWith(@"\\")||directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("请在本机选择游戏的实际安装文件夹。");
        var id=useRule?Identify(root):"";
        if(id!="")return new(id,Catalog.For(id,"").Title,directory.FullName);
        name=name.Trim();
        if(name.Length is <1 or >90||name.Any(char.IsControl))throw new InvalidDataException("请填写 1 到 90 字的游戏名。");
        return new("local-"+Guid.NewGuid().ToString("N"),name,directory.FullName);
    }
    public Library Scan(List<string> manual,string? primary=null,IEnumerable<PersonalGame>? personal=null)
    {
        var root=primary??DefaultRoot();
        var issues=new List<string>();
        HashSet<string> folders=new(StringComparer.OrdinalIgnoreCase);
        void Add(string path){
            if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!Directory.Exists(Path.Combine(path,"steamapps")))return;
            folders.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        }
        Add(root);
        foreach(var p in manual){
            Add(p);
            if(!folders.Contains(Path.TrimEndingDirectorySeparator(p)))issues.Add("手动添加的库暂不可用 · "+p);
        }
        foreach(var folder in folders.ToArray()){
            var list=Path.Combine(folder,"steamapps","libraryfolders.vdf");
            if(!File.Exists(list))continue;
            try { foreach(Match m in Regex.Matches(File.ReadAllText(list),"\"path\"\\s*\"([^\"]+)\""))Add(m.Groups[1].Value.Replace(@"\\",@"\")); }
            catch(Exception ex){issues.Add("无法读取库列表 · "+ex.Message);}
        }
        var history=PlayHistory(root);
        var games=new List<Game>();
        Art.Clear();
        foreach(var folder in folders){
            var apps=Path.Combine(folder,"steamapps");
            try{
                foreach(var file in Directory.GetFiles(apps,"appmanifest_*.acf")){
                    try{
                        var data=File.ReadAllText(file);
                        var id=Get(data,"appid");var dir=Get(data,"installdir");
                        var flags=Num(Get(data,"StateFlags"));
                        if(!Regex.IsMatch(id,@"^\d{1,10}$") || id=="228980" || (flags&4)==0 || dir is "" or "." or ".." || dir.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                        var path=Path.Combine(apps,"common",dir);
                        if(!Directory.Exists(path)||games.Any(g=>g.Id==id)) continue;
                        var name=Get(data,"name");
                        var rule=Catalog.For(id,name);
                        var play=history.GetValueOrDefault(id);
                        var last=Math.Max(Num(Get(data,"LastPlayed")),play.last);
                        var artDir=Path.Combine(root,"appcache","librarycache",id);
                        string[] art=[];
                        try{ if(Directory.Exists(artDir))art=Directory.GetFiles(artDir,"*.jpg",new EnumerationOptions { RecurseSubdirectories=true,MaxRecursionDepth=2,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint });}catch(IOException){}
                        string Img(string key,params string[] types){
                            foreach(var type in types){
                                var match=art.FirstOrDefault(x=>Regex.IsMatch(Path.GetFileName(x),"^"+type+@"(_schinese|_english)?\.jpg$"));
                                if(match==null)continue;
                                var route=id+"/"+key;
                                Art[route]=match;
                                return "https://art.moddeck.local/"+route;
                            }
                            return "";
                        }
                        var extras=new List<External>();
                        if(rule.Workshop){
                            var workshop=Path.Combine(apps,"workshop","content",id);
                            if(Directory.Exists(workshop))foreach(var sub in Directory.GetDirectories(workshop)){
                                string item=Path.GetFileName(sub);
                                if(!Regex.IsMatch(item,@"^\d+$"))continue;
                                string title="工坊项目 "+item;
                                try{
                                    var info=new FileInfo(Path.Combine(sub,"project.json"));
                                    if(info.Exists&&info.Length<1048576){
                                        using var doc=JsonDocument.Parse(File.ReadAllBytes(info.FullName));
                                        if(doc.RootElement.TryGetProperty("title",out var prop))title=prop.GetString()??title;
                                    }
                                }catch{}
                                extras.Add(new(title,item,"Steam 创意工坊"));
                            }
                        }
                        if(rule.Folder!=""){
                            var target=Path.Combine(path,rule.Folder);
                            if(Directory.Exists(target)){
                                var files=rule.Method switch{
                                    "lua"=>Directory.GetFiles(target,"*.lua"),
                                    "archive"=>Directory.GetFiles(target,"*.archive"),
                                    "lang"=>Array.Empty<string>(),
                                    _=>Directory.GetDirectories(target)
                                };
                                foreach(var f in files)extras.Add(new(Path.GetFileName(f),"","本地文件"));
                            }
                        }
                        games.Add(new(id,name,path,Get(data,"buildid"),last,play.minutes,Catalog.Tool(id),(flags & ~6L)!=0,rule,Catalog.Ready(rule,path),
                            Img("hero","library_hero","library_header"),Img("cover","library_hero","library_header","library_600x900"),Img("icon","[a-z0-9]{40}","library_capsule","library_600x900","library_header"),extras));
                    }catch(Exception e){issues.Add(Path.GetFileName(file)+" · "+e.Message);}
                }
            }catch(Exception e){issues.Add(folder+" · "+e.Message);}
        }
        foreach(var entry in personal??[]){
            if(!Directory.Exists(entry.Root)){issues.Add("手动添加的游戏暂不可用 · "+entry.Name);continue;}
            if(games.Any(g=>g.Id==entry.Id||g.Root.Equals(entry.Root,StringComparison.OrdinalIgnoreCase))){
                issues.Add("相同游戏已从 Steam 识别 · "+entry.Name);continue;
            }
            if(!entry.Id.StartsWith("local-")&&Identify(entry.Root)!=entry.Id){
                issues.Add("游戏主程序已移动，请检查目录 · "+entry.Name);continue;
            }
            var rule=entry.Id.StartsWith("local-")?new Rule(entry.Name,"read","手动添加 · 只读","","","尚未识别这款游戏的安装规则，仅保留本地目录。",""):Catalog.For(entry.Id,entry.Name);
            games.Add(new(entry.Id,entry.Name,entry.Root,"手动添加",0,0,false,false,rule,Catalog.Ready(rule,entry.Root),"","","",[],true));
        }
        return new(folders.ToList(),games.OrderBy(g=>g.Tool).ThenByDescending(g=>g.Last).ToList(),issues);
    }
}
