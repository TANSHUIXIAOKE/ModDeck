using System.Net.Http;
using SharpCompress.Archives;
namespace ModDeck;

// Keep signed links inside the current operation. Never put a URL into the package database.
public record DownloadTarget(Uri Address, bool IsFile, int Mod=0)
{
    public static bool Secure(string raw,out Uri uri){
        uri=null!;
        if(raw.Length>8192||raw.Any(char.IsControl)||raw.Contains('\\')||
           !Uri.TryCreate(raw,UriKind.Absolute,out var u)||u.Scheme!="https"||!u.IsDefaultPort||
           u.UserInfo!=""||u.IdnHost!=u.Host||!(u.Host=="nexusmods.com"||u.Host.EndsWith(".nexusmods.com",StringComparison.Ordinal)))return false;
        uri=u;return true;
    }
    public static bool IsCDN(Uri u)=>Regex.IsMatch(u.Host,@"^(?:[a-z0-9-]+\.)*(?:[a-z0-9-]*files[0-9-]*|cdn[a-z0-9-]*)\.nexusmods\.com$");
    public static void CheckGame(Game game,Uri address){
        var number=Regex.Match(address.AbsolutePath,@"^/cdn/([0-9]+)/",RegexOptions.IgnoreCase);
        if(number.Success&&number.Groups[1].Value!=Nexus.Number(game.Rule.Nexus).ToString())
            throw new InvalidDataException("直链属于其他游戏，请先切换游戏。");
    }
    public static DownloadTarget Parse(Game game,string value,Pack? job=null){
        var slug=game.Rule.Nexus;
        if(slug=="")throw new InvalidDataException("请选择已关联 N 站的游戏。");
        if(job!=null&&(job.Cached||job.Game!=game.Id||job.Source!="Nexus Mods"||job.File<=0||job.Mod<=0))
            throw new InvalidDataException("下载任务已变更，请刷新清单。");
        DownloadTarget Page(int mod,int file=0)=>new(new Uri(Nexus.ModUrl(slug,mod)+"?tab=files"+(file>0?"&file_id="+file:"")),false,mod);
        var raw=value.Trim();
        if(raw=="")return job!=null?Page(job.Mod,job.File):new(new Uri(Catalog.Nexus(game.Rule)),false);
        if(job==null&&int.TryParse(raw,out int number)&&number>0)return Page(number);
        if(!Secure(raw,out var u))throw new InvalidDataException("请粘贴 N 站 HTTPS 模组网址或有效的文件直链。");
        if(IsCDN(u)&&u.Fragment==""){
            CheckGame(game,u);
            return new(u,true);
        }
        if(job==null&&u.Host is "www.nexusmods.com" or "nexusmods.com"){
            var path=Regex.Match(u.AbsolutePath,@"^/([a-z0-9]+)/mods/([0-9]+)/?$",RegexOptions.IgnoreCase);
            if(path.Success&&int.TryParse(path.Groups[2].Value,out int mod)&&mod>0){
                if(!slug.Equals(path.Groups[1].Value,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("链接与所选游戏不一致，请检查游戏。");
                int.TryParse(Regex.Match(u.Query,@"[?&]file_id=(\d+)(?:&|$)").Groups[1].Value,out int file);
                return Page(mod,file);
            }
        }
        throw new InvalidDataException("请粘贴 N 站模组详情页，或从浏览器下载记录复制有效的 N 站文件直链。");
    }

    public static bool MatchesMod(string name,int mod)=>mod>0&&
        Regex.Match(Path.GetFileNameWithoutExtension(name),@"([-_ ])([0-9]+)(?=\1)",RegexOptions.CultureInvariant).Groups[2].Value==mod.ToString();
    public static string ArchiveName(string name,Pack? job,long size){
        if(name.Length>180||name!=Path.GetFileName(name)||name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)
           ||!Regex.IsMatch(name,@"^.+\.(zip|rar|7z)$",RegexOptions.IgnoreCase))
            throw new InvalidDataException("仅接收 ZIP、7Z、RAR 压缩包，请使用网页上的 Manual Download。");
        if(size>Storage.Limit)throw new InvalidDataException("此文件超过 1 GiB 的单包上限。");
        if(job!=null&&((size>0&&job.Size!=size)||!MatchesMod(name,job.Mod)||
            !Path.GetExtension(name).Equals(Path.GetExtension(job.Filename),StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("文件与所选任务的编号、格式或大小不符，请核对版本。");
        return name;
    }
    static readonly HttpClient NoLogin=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromMinutes(10)};
    public static async Task<string> Fetch(Game game,Uri link,string temp,Action<long,long> progress,CancellationToken cancel,HttpClient? client=null){
        try{
            for(int i=0;i<5;i++){
                var target=Parse(game,link.AbsoluteUri);
                if(!target.IsFile)throw new InvalidDataException("文件地址已失效，请重新在 N 站确认。");
                using var request=new HttpRequestMessage(HttpMethod.Get,target.Address);
                request.Headers.UserAgent.ParseAdd("ModDeck/2.0.1");
                using var response=await (client??NoLogin).SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel);
                if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is Uri redirect){
                    link=new Uri(link,redirect);continue;
                }
                var content=response.Content;
                if((int)response.StatusCode!=200||content.Headers.ContentType?.MediaType is "text/html" or "application/json")
                    throw new InvalidDataException("直链已失效或需登录，请在 N 站页面重新确认下载。");
                var disposition=content.Headers.ContentDisposition;
                string name=(disposition?.FileNameStar??disposition?.FileName)?.Trim('"')??Uri.UnescapeDataString(link.Segments.Last());
                var size=content.Headers.ContentLength??-1;
                ArchiveName(name,null,size);
                await using var input=await content.ReadAsStreamAsync(cancel);
                await using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true);
                byte[] buffer=new byte[131072];int n;long got=0;
                var sw=Stopwatch.StartNew();
                while((n=await input.ReadAsync(buffer,cancel))>0){
                    got+=n;
                    if(got>Storage.Limit||(size>=0&&got>size))throw new InvalidDataException("下载超出声明大小或 1 GiB 上限。");
                    await output.WriteAsync(buffer.AsMemory(0,n),cancel);
                    if(sw.ElapsedMilliseconds>=180){progress(got,size);sw.Restart();}
                }
                if(got==0||size>=0&&size!=got)throw new InvalidDataException("下载不完整，请重新确认下载。");
                progress(got,size);
                return name;
            }
            throw new InvalidDataException("下载重定向过多，请重新获取直链。");
        }catch(Exception e)when(e is HttpRequestException or UriFormatException or IOException){
            throw new InvalidDataException("下载中断，请检查网络、磁盘空间或重新获取有效直链。");
        }
    }
}

public partial class Storage
{
    public const string DirectSource="N 站直下";
    public const string BrowserSource="浏览器下载";
    public Pack? ReceiveExternal(Game game,int mod,DateTime started,Pack? forTask=null){
        var files=InboxFiles().Where(f=>f.CreationTimeUtc>=started&&DownloadTarget.MatchesMod(f.Name,mod)
                &&(forTask==null||f.Length==forTask.Size&&f.Extension.Equals(Path.GetExtension(forTask.Filename),StringComparison.OrdinalIgnoreCase)))
            .Take(2).ToArray();
        if(files.Length!=1)return null;
        return ReceiveFile(game,files.Single(),forTask);
    }
    Pack? ReceiveFile(Game game,FileInfo file,Pack? forTask,string ticket=""){
        var inPlace=SameDirectory(file.DirectoryName!,Downloads);
        var temp=inPlace?file.FullName:Incoming();
        try{
            try{
                using var input=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
                file.Refresh();
                if(!file.Exists||file.Attributes.HasFlag(FileAttributes.ReparsePoint)||file.Length<=0||file.Length>Limit
                    ||ticket!=""&&FileTicket(file)!=ticket)return null;
                if(inPlace)return AcceptDownload(game,temp,file.Name,forTask,true);
                if(input.Length!=file.Length)return null;
                CheckSpace(game.Id,Downloads,file.Length);
                using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                input.CopyTo(output);
            }catch(IOException ex)when((ex.HResult&0xffff) is 32 or 33){return null;}
            return AcceptDownload(game,temp,file.Name,forTask,true);
        }finally{if(!inPlace)File.Delete(temp);}
    }
    public Pack AcceptDownload(Game game,string file,string name,Pack? task=null,bool external=false){
        long size=new FileInfo(file).Length;
        DownloadTarget.ArchiveName(name,task,size);
        if(task!=null)DownloadTarget.Parse(game,"",task);
        if(size<8||File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException("下载文件无效。");
        var pack=task??new Pack{Game=game.Id,Name=Path.GetFileNameWithoutExtension(name),Source=external?BrowserSource:DirectSource};
        _=Installer.Safe(Downloads,name);
        using(var stream=File.OpenRead(file)){
            Span<byte> h=stackalloc byte[8];stream.ReadExactly(h);
            bool valid=Path.GetExtension(name).ToLowerInvariant() switch{
                ".zip"=>h.StartsWith("PK\x03\x04"u8),
                ".rar"=>h.StartsWith("Rar!\x1a\x07"u8),
                ".7z"=>h.StartsWith(new byte[]{0x37,0x7a,0xbc,0xaf,0x27,0x1c}),
                _=>false
            };
            if(!valid)throw new InvalidDataException("文件内容和压缩格式不一致，已拒绝入库。");
        }
        try{
            using var archive=ArchiveFactory.OpenArchive(file);
            if(!archive.Entries.Any(x=>!x.IsDirectory))throw new InvalidDataException();
        }catch(Exception){throw new InvalidDataException("压缩包为空或无法读取，请检查下载是否完整。");}
        var hash=Digest(file);
        if(Data.Packs.FirstOrDefault(x=>x.Game==game.Id&&x.Hash==hash) is Pack existing){
            if(task!=null)return AttachExisting(existing,task);
            return existing;
        }
        var original=(pack.Filename,pack.Size,pack.Error,pack.DownloadFolder);
        StoreDownload(pack,file,name);
        var dest=FileOf(pack);
        pack.Hash=hash;pack.Size=size;pack.Error="";
        if(task==null)Data.Packs.Add(pack);
        try{MatchDownloads();Save();}
        catch{
            if(task==null)Data.Packs.Remove(pack);
            (pack.Filename,pack.Size,pack.Error,pack.DownloadFolder)=original;
            pack.Hash="";
            if(!string.Equals(dest,file,StringComparison.OrdinalIgnoreCase))File.Move(dest,file);
            throw;
        }
        return pack;
    }
}
