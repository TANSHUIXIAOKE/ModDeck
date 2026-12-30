using System.Security.Cryptography;
using Microsoft.Win32;
namespace ModDeck;

// Only folder settings are used. No download history, cookie or signed URL is retained.
public static class BrowserFolders
{
    static string Setting(string file,string node,string property){
        try{
            using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(stream.Length>16*1024*1024)return "";
            using var data=JsonDocument.Parse(stream);
            if(data.RootElement.TryGetProperty(node,out var config)&&config.TryGetProperty(property,out var value)
                &&value.ValueKind==JsonValueKind.String)return value.GetString()??"";
        }catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException){}
        return "";
    }
    public static string Read(string root){
        string profile=Setting(Path.Combine(root,"Local State"),"profile","last_used");
        if(!Regex.IsMatch(profile,@"^Profile [0-9]{1,5}\z"))profile="Default";
        var location=Setting(Path.Combine(root,profile,"Preferences"),"download","default_directory");
        try{
            if(location.Length>3&&Regex.IsMatch(location,@"^[a-zA-Z]:[\\/]")&&Path.IsPathFullyQualified(location)
                &&DriveInfo.GetDrives().Any(d=>d.DriveType==DriveType.Fixed&&d.Name.Equals(Path.GetPathRoot(location),StringComparison.OrdinalIgnoreCase))
                &&Directory.Exists(location)&&!File.GetAttributes(location).HasFlag(FileAttributes.ReparsePoint))
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(location));
        }catch(Exception e)when(e is IOException or ArgumentException or UnauthorizedAccessException){}
        return "";
    }
    public static string Default(){
        string app="";
        try{app=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice","ProgId","") as string??"";}
        catch(Exception e)when(e is UnauthorizedAccessException or System.Security.SecurityException or IOException){}
        string folder=app.StartsWith("ChromeHTML",StringComparison.OrdinalIgnoreCase)?@"Google\Chrome\User Data":
            app==""||app.StartsWith("MSEdge",StringComparison.OrdinalIgnoreCase)?@"Microsoft\Edge\User Data":"";
        return folder==""?"":Read(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),folder));
    }
}

public record RecentDownload(string Id,string Name,long Size,string Game,string Job,bool Resume);
public partial class Storage
{
    public string BrowserFolder {get;set;}="";
    public string AutomaticInbox=>Data.Prefs.ManualInbox?"":BrowserFolder;
    static bool NexusMark(FileInfo file){
        try{
            // Only check the origin host in Windows' zone marker. Never return the URL.
            using var zone=File.OpenRead(file.FullName+":Zone.Identifier");
            if(zone.Length>32768)return false;
            using var reader=new StreamReader(zone);
            while(reader.ReadLine() is {} line){
                if(!line.StartsWith("HostUrl=",StringComparison.OrdinalIgnoreCase)||
                    !Uri.TryCreate(line[8..],UriKind.Absolute,out var url)||url.Scheme!="https"||url.UserInfo!=""||!url.IsDefaultPort)continue;
                string host=url.IdnHost.ToLowerInvariant();
                return host.EndsWith(".nexus-cdn.com",StringComparison.Ordinal)||host.EndsWith(".nexusmods.com",StringComparison.Ordinal);
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){}
        return false;
    }
    static string FileTicket(FileInfo f)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        $"{f.FullName}\n{f.Length}\n{f.CreationTimeUtc.Ticks}\n{f.LastWriteTimeUtc.Ticks}")));
    static bool Fits(FileInfo f,Pack p)=>p.Mod>0&&p.Source=="Nexus Mods"&&p.File>0&&!p.Cached&&!p.Installed&&
        f.Length==p.Size&&f.Extension.Equals(Path.GetExtension(p.Filename),StringComparison.OrdinalIgnoreCase)&&DownloadTarget.MatchesMod(f.Name,p.Mod);
    IEnumerable<(RecentDownload View,FileInfo File)> FindRecent(DateTime now){
        var recent=InboxFiles().Where(f=>f.CreationTimeUtc>=now.AddHours(-24)&&f.CreationTimeUtc<=now&&f.LastWriteTimeUtc<=now)
            .OrderByDescending(f=>f.LastWriteTimeUtc).Take(100).ToArray();
        var pending=Data.Packs.Where(p=>!p.Cached&&!p.Installed&&p.Source=="Nexus Mods").ToArray();
        var req=Data.Browser;
        foreach(var f in recent){
            if(Data.Packs.Any(p=>p.Cached&&p.Size==f.Length&&string.Equals(p.Filename,f.Name,StringComparison.OrdinalIgnoreCase)))continue;
            var jobs=pending.Where(p=>Fits(f,p)).Take(2).ToArray();
            bool relates=req!=null&&DownloadTarget.MatchesMod(f.Name,req.Mod)&&f.CreationTimeUtc>=req.Started&&!req.Expired(now)
              &&(req.File==0||jobs.Any(p=>p.Key==req.Ticket));
            // A standalone browser file is only suggested when marked as coming from Nexus.
            // A suggestion never imports or deploys anything by itself.
            if(!relates&&jobs.Length==0&&!NexusMark(f))continue;
            var task=jobs.Length==1?jobs[0]:null;
            bool resume=relates&&req!=null&&SameDirectory(req.Inbox,Data.Prefs.Inbox)&&SameDirectory(req.Destination,Downloads)
                &&recent.Count(x=>x.CreationTimeUtc>=req.Started&&DownloadTarget.MatchesMod(x.Name,req.Mod)
                       &&(req.File==0||jobs.Any(p=>p.Key==req.Ticket&&Fits(x,p))))==1;
            yield return (new(FileTicket(f),f.Name,f.Length,resume?req!.Game:task?.Game??"",task?.Key??"",resume),f);
        }
    }
    public RecentDownload[] RecentDownloads(DateTime now)=>FindRecent(now).Take(8).Select(x=>x.View).ToArray();
    public Pack TakeRecent(Game game,string ticket,string job){
        var match=FindRecent(DateTime.UtcNow).FirstOrDefault(x=>x.View.Id==ticket);
        if(match.View==null||match.View.Job!=job||match.View.Game!=""&&match.View.Game!=game.Id||
             match.View.Resume||game.Rule.Nexus=="")throw new InvalidOperationException("下载任务或文件已变化，请刷新后再试。");
        var pack=job==""?null:Get(job);
        var result=ReceiveFile(game,match.File,pack,ticket);
        return result??throw new IOException("文件还在下载，请稍后重试。");
    }
}
