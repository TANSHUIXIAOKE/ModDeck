using System.Net.Http;
using System.Security.Cryptography;
namespace ModDeck;

public record DepotFile(string Path,string Hash);
public class Pack
{
    public string Key {get;set;}=Guid.NewGuid().ToString("N");
    public string Game {get;set;}="";
    public string Name {get;set;}="";
    public string Source {get;set;}="本地导入";
    public string ProjectId {get;set;}="";
    public string Version {get;set;}="";
    public int Mod {get;set;}
    public int File {get;set;}
    public string Instructions {get;set;}="";
    public string FileNotes {get;set;}="";
    public string AuthorUsage {get;set;}="";
    public string PackageGuide {get;set;}="";
    public List<Requirement> Requires {get;set;}=[];
    public bool UsesHotkeys {get;set;}
    public List<ListedFile> Index {get;set;}=[];
    public long Size {get;set;}
    public string Filename {get;set;}="";
    public string DownloadFolder {get;set;}="";
    public string Hash {get;set;}="";
    public string Error {get;set;}="";
    public string Root {get;set;}="";
    public string Build {get;set;}="";
    public bool Enabled {get;set;}
    public List<DepotFile> Files {get;set;}=[];
    public bool Installed=>Files.Count>0;
    public bool Cached=>Hash!="";
    public string Date {get;set;}=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
}
public class State
{
    public string Workspace {get;set;}="";
    public string StudioSecret {get;set;}="";
    public Preferences Prefs {get;set;}=new();
    public List<Pack> Packs {get;set;}=[];
    public BrowserRequest? Browser {get;set;}
    public List<Loadout> Loadouts {get;set;}=[];
    public Dictionary<string,LoadoutUndo> LastSwitch {get;set;}=new();
    public List<Journey> Tasks {get;set;}=[];
    public List<Operation> History {get;set;}=[];
    public Dictionary<string,GamePreference> Preferences {get;set;}=new();
}
public partial class Storage
{
    public string Home {get;private set;}
    public readonly string ConfigHome;
    public State Data;
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public string Database=>Path.Combine(ConfigHome,"private.mdk");
    readonly Vault vault;
    public string Folder(Pack p)=>Path.Combine(Home,"packages",p.Key);
    public string FileOf(Pack p)=>Installer.Safe(p.DownloadFolder==""?Folder(p):p.DownloadFolder,p.Filename);
    public static string Digest(string path){
        using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));
    }
    public Storage(string home,Vault secret){
        ConfigHome=Home=home;vault=secret;
        Directory.CreateDirectory(home);
        if(File.Exists(Database)){
            var bytes=vault.Open(File.ReadAllBytes(Database));
            try{Data=JsonSerializer.Deserialize<State>(bytes,Json)??throw new Exception("数据文件无法读取。");}
            finally{CryptographicOperations.ZeroMemory(bytes);}
        }else { Data=new();Save(); }
    }
    // Identify this exact DD2 build in older browser/import records. This fingerprint
    // is for routing only. It never grants trust, nor does it attest to the publisher.
    public static bool KnownDD2Framework(Pack p)=>p.Game==Catalog.DD&&p.Mod is 0 or 8&&
        p.File is 0 or 8118&&p.Size==13270161&&p.Filename.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)&&
        p.Hash=="C97478B918EAF3BABB8381B83165CC924B6E5F9C0EC40EF7352C99434D139E62";
    public static bool IndexedFramework(Pack p)=>p.Game==Catalog.DD&&p.Mod==8&&p.File>0&&
        p.Index.Any(x=>x.Path.Equals("dinput8.dll",StringComparison.OrdinalIgnoreCase)&&x.Size>0);
    // A user may have the exact package already. Keep its key and provenance.
    // The installer compares the full archive to the index again before staging.
    Pack AttachExisting(Pack old,Pack job){
        if(old.Installed||old.Mod!=0&&(old.Mod!=job.Mod||old.File!=0)||job.Game!=old.Game||job.Cached||job.Source!="Nexus Mods"||
           old.Size!=job.Size||!Path.GetExtension(old.Filename).Equals(Path.GetExtension(job.Filename),StringComparison.OrdinalIgnoreCase)||
           job.Game==Catalog.DD&&job.Mod==8&&!KnownDD2Framework(old)&&!IndexedFramework(job)||
           !File.Exists(FileOf(old))||Digest(FileOf(old))!=old.Hash)
            throw new InvalidDataException("相同文件已经入库，无法自动关联。请核对「"+old.Name+"」的版本与来源。");
        old.Index=job.Index;old.Requires=job.Requires;old.Instructions=job.Instructions;old.FileNotes=job.FileNotes;old.AuthorUsage=job.AuthorUsage;
        old.Name=job.Name;old.Mod=job.Mod;old.File=job.File;old.Version=job.Version;
        Data.Packs.Remove(job);RebindTasks(job,old);MatchDownloads();Save();return old;
    }
    public void MatchDownloads(){
        foreach(var p in Data.Packs.Where(p=>p.Game==Catalog.DD&&p.Cached)){
            // Identify previously saved browser packages without claiming a file index or trust.
            if(p.Mod is 0 or 30&&p.Hash=="B4D67A5DEF09F388E785315D964935242DB8676BC4B5A2535351998A5B580419"){
                p.Mod=30;
                if(p.File==0){p.Name="_ScriptCore";p.Version="1.2.08";}
            }
            if(p.Mod is 0 or 1642&&p.Hash=="56902A5C0D2D42BD751EF12C79ABD72BFB1DD0BB405E14C49552087F2F40AD7E"){
                p.Mod=1642;
                if(p.File==0){p.Name="Fast Travel Anywhere";p.Version="2.6";}
                Installer.RequireHotkeys(p);
            }
        }
        foreach(var p in Data.Packs.Where(p=>!p.Installed&&KnownDD2Framework(p)).ToList()){
            var queued=Data.Packs.FirstOrDefault(x=>x!=p&&x.Game==p.Game&&x.Mod==8&&x.File==8118&&x.Size==p.Size&&!x.Cached&&x.Source=="Nexus Mods");
            if(queued!=null){
                p.Index=queued.Index;p.Requires=queued.Requires;p.Instructions=queued.Instructions;p.FileNotes=queued.FileNotes;p.AuthorUsage=queued.AuthorUsage;
                Data.Packs.Remove(queued);RebindTasks(queued,p);
            }
            p.Mod=8;p.File=8118;p.Version="01422";p.Name="REFramework";p.Error="";
        }
    }
    public void Save(){
        File.WriteAllBytes(Database+".new",vault.Seal(JsonSerializer.SerializeToUtf8Bytes(Data,Json)));
        File.Move(Database+".new",Database,true);
    }
    public void VerifyPassword(ReadOnlySpan<char> current){
        using var check=new Vault(current,Database);
        CryptographicOperations.ZeroMemory(check.Open(File.ReadAllBytes(Database)));
    }
    public void ChangePassword(ReadOnlySpan<char> current,ReadOnlySpan<char> next){
        VerifyPassword(current);
        using var fresh=new Vault(next,Database,true);
        var temp=Database+".new";
        File.WriteAllBytes(temp,fresh.Seal(JsonSerializer.SerializeToUtf8Bytes(Data,Json)));
        using var verify=new Vault(next,temp);
        CryptographicOperations.ZeroMemory(verify.Open(File.ReadAllBytes(temp)));
        File.Move(temp,Database,true);
        vault.ReplaceWith(fresh);
    }
    public Pack Get(string key)=>Data.Packs.Single(x=>x.Key==key);
    public Pack Queue(Game game,Node node,NexusFile f,List<ListedFile>? index=null){
        if(f.Size<=0||f.Size>Limit)throw new Exception("该文件大小未知或超过 1 GiB，请手动下载。");
        if(f.Scan is not ("VERIFIED" or "SCAN_PASSED" or "MANUAL_VERIFICATION" or "PASSED"))throw new Exception("N 站未确认文件的扫描状态，请先到原页核实。");
        var old=Data.Packs.FirstOrDefault(p=>p.Game==game.Id&&p.File==f.FileId);
        var pack=old??new Pack{Game=game.Id,Name=node.Name,Source="Nexus Mods",Mod=node.ModId,File=f.FileId,Size=f.Size,Version=f.Version,Filename=$"Nexus-{node.ModId}-{f.FileId}."+ (Regex.IsMatch(f.Ext,@"^[a-zA-Z0-9]{1,7}$")?f.Ext:"zip")};
        pack.Requires=node.Requires;
        pack.Instructions=node.Instructions;
        pack.AuthorUsage=node.AuthorUsage;
        pack.FileNotes=Nexus.Plain(f.Notes);
        if(index!=null)pack.Index=index;
        if(old==null&&pack.Index.Count>0){
            var found=Data.Packs.Where(p=>p.Game==game.Id&&p.Cached&&!p.Installed&&(p.Mod==0||p.Mod==pack.Mod&&p.File==0)&&p.Size==pack.Size&&
                p.Source is BrowserSource or DirectSource or "本地导入"&&DownloadTarget.MatchesMod(p.Filename,pack.Mod)&&
                Path.GetExtension(p.Filename).Equals(Path.GetExtension(pack.Filename),StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if(found.Length==1&&(game.Id!=Catalog.DD||pack.Mod!=8||IndexedFramework(pack)))return AttachExisting(found[0],pack);
        }
        if(old==null)Data.Packs.Add(pack);
        Save();return pack;
    }
    public const long Limit=1024L*1024*1024;
    static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(10)};
    public async Task Fetch(Pack p,Offer? offer,Action<long,long> update,CancellationToken cancel){
        if(p.Cached)return;
        CheckSpace(p.Game,Downloads,p.Size);
        var tmp=Incoming();
        try{
            p.Error="";
            if(offer!=null){
                using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/Zharay/DD2-LUAModFixes/git/blobs/"+offer.GitId);
                req.Headers.UserAgent.ParseAdd("ModDeck/2.0.1");
                using var result=await Http.SendAsync(req,cancel);
                result.EnsureSuccessStatusCode();
                var json=JsonSerializer.Deserialize<JsonElement>(await result.Content.ReadAsStringAsync(cancel));
                await File.WriteAllBytesAsync(tmp,Convert.FromBase64String(json.GetProperty("content").GetString()!),cancel);
                if(Digest(tmp)!=offer.Hash)throw new Exception("作者文件校验不符，已取消下载。");
            }else{
                var domain=Catalog.For(p.Game,"").Nexus;
                var link=await Nexus.GetLink(domain,p.File,Data.Prefs.Token);
                using var res=await Http.GetAsync(link,HttpCompletionOption.ResponseHeadersRead,cancel);
                if((int)res.StatusCode!=200)throw new Exception("CDN 无法下载，请在 N 站网页确认。");
                await using var input=await res.Content.ReadAsStreamAsync(cancel);
                await using var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
                var bytes=new byte[131072];long total=0;int count;
                var sw=Stopwatch.StartNew();
                while((count=await input.ReadAsync(bytes,cancel))>0){
                    total+=count;if(total>p.Size||total>Limit)throw new Exception("文件长度超出声明大小。");
                    await output.WriteAsync(bytes.AsMemory(0,count),cancel);
                    if(sw.ElapsedMilliseconds>180){update(total,p.Size);sw.Restart();}
                }
                if(total!=p.Size)throw new Exception("未下载完整，请重试。");
            }
            var hash=Digest(tmp);
            StoreDownload(p,tmp,p.Filename);
            p.Hash=hash;p.Size=new FileInfo(FileOf(p)).Length;
            MatchDownloads();
        }catch(Exception e){p.Error=e is OperationCanceledException?"已取消或超时":e.Message;throw;}
        finally {if(File.Exists(tmp))File.Delete(tmp);Save();}
    }
    public Pack Import(Game g,string file,Pack? forTask=null){
        var info=new FileInfo(file);
        if(!info.Exists||info.Length<=0||info.Length>Limit)throw new Exception("文件不存在、为空或大于 1 GiB。");
        if(!Regex.IsMatch(info.Extension,@"^\.(zip|rar|7z|lang|archive|lua)$",RegexOptions.IgnoreCase))throw new Exception("请选择 ZIP、RAR、7Z、LANG、ARCHIVE 或 LUA 文件。");
        var hash=Digest(file);
        if(forTask!=null&&(forTask.Game!=g.Id||forTask.Size!=info.Length||forTask.Cached||
           !info.Extension.Equals(Path.GetExtension(forTask.Filename),StringComparison.OrdinalIgnoreCase)))throw new Exception("与 N 站清单的游戏、文件格式或大小不匹配。");
        if(Data.Packs.FirstOrDefault(x=>x.Game==g.Id&&x.Hash==hash) is Pack old){
            if(forTask!=null)return AttachExisting(old,forTask);
            return old;
        }
        var p=forTask??new Pack{Game=g.Id,Name=Path.GetFileNameWithoutExtension(file)};
        if(!SameDirectory(info.DirectoryName!,Downloads))CheckSpace(g.Id,forTask==null?Home:Downloads,info.Length);
        if(SameDirectory(info.DirectoryName!,Downloads)){
            p.Filename=info.Name;p.DownloadFolder=Downloads;
            _=FileOf(p);
        }else if(forTask!=null){
            var temp=Incoming();
            try{
                File.Copy(file,temp);
                if(Digest(temp)!=hash)throw new Exception("文件仍在变化，请等待浏览器完成下载。");
                StoreDownload(p,temp,info.Name);
            }finally{File.Delete(temp);}
        }else{
            p.Filename=info.Name;
            Directory.CreateDirectory(Folder(p));
            File.Copy(file,FileOf(p),true);
            if(Digest(FileOf(p))!=hash)throw new Exception("文件仍在变化，请等待浏览器完成下载。");
        }
        p.Hash=hash;p.Error="";p.Size=info.Length;
        if(forTask==null)Data.Packs.Add(p);
        MatchDownloads();Save();return p;
    }
    public void Remove(Pack p){
        if(p.Installed)throw new Exception("请先卸载模组。");
        ClearStage(p);
        if(p.DownloadFolder==""&&p.Cached&&System.IO.File.Exists(FileOf(p)))System.IO.File.Delete(FileOf(p));
        Data.Packs.Remove(p);Data.Tasks.RemoveAll(j=>j.Items.Any(row=>row.Key==p.Key));Save();
    }
}
