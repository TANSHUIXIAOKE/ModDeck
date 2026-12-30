using System.Security.Principal;
namespace ModDeck;

public partial class Storage
{
    public string Downloads=>Data.Prefs.DownloadFolder==""?Path.Combine(Home,"downloads"):Data.Prefs.DownloadFolder;
    public static bool SameDirectory(string a,string b)=>string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),StringComparison.OrdinalIgnoreCase);
    public void InitializeDownloads(){
        MatchDownloads();
        if(Data.Prefs.DownloadFolder!="")return;
        // An explicitly prepared, private directory on the data drive takes precedence.
        // Don't adopt another account's directory or a public folder on a shared PC.
        var path=Path.Combine(Path.GetPathRoot(Home)!,"ModDeck下载");
        try{
            var d=new DirectoryInfo(path);
            if(d.Exists&&!d.Attributes.HasFlag(FileAttributes.ReparsePoint)){
                var acl=d.GetAccessControl();
                if(acl.AreAccessRulesProtected&&WindowsIdentity.GetCurrent().User!.Equals(acl.GetOwner(typeof(SecurityIdentifier))))
                    Data.Prefs.DownloadFolder=path;
            }
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
        Data.Prefs.DownloadFolder=Downloads;
        Save();
    }
    public void ChooseDownloads(string path){
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!Directory.Exists(path))
            throw new IOException("请选择本机磁盘中的下载目录。");
        var test=Installer.Safe(path,".moddeck-"+Guid.NewGuid().ToString("N")+".part");
        using(var f=new FileStream(test,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){}
        Data.Prefs.DownloadFolder=path;
    }
    public string Incoming(){
        var dir=Downloads;
        if(Data.Prefs.DownloadFolder!=""&&!Directory.Exists(dir)&&!SameDirectory(dir,Path.Combine(Home,"downloads")))
            throw new DirectoryNotFoundException("下载位置不可用，请检查磁盘或更改下载目录。");
        Directory.CreateDirectory(dir);
        return Installer.Safe(dir,".moddeck-"+Guid.NewGuid().ToString("N")+".part");
    }
    void StoreDownload(Pack pack,string file,string name){
        var dir=Downloads;
        Directory.CreateDirectory(dir);
        var dest=Installer.Safe(dir,name);
        if(!string.Equals(dest,file,StringComparison.OrdinalIgnoreCase)){
            for(int n=1;File.Exists(dest)||Directory.Exists(dest);n++){
                if(n>999)throw new IOException("同名下载过多，请整理下载目录。");
                dest=Installer.Safe(dir,Path.GetFileNameWithoutExtension(name)+" ("+n+")"+Path.GetExtension(name));
            }
            File.Move(file,dest);
        }
        pack.DownloadFolder=dir;pack.Filename=Path.GetFileName(dest);
    }
    public IEnumerable<FileInfo> InboxFiles(){
        var inbox=Data.Prefs.Inbox;
        foreach(var dir in new[]{Downloads,inbox,AutomaticInbox}.Where(Directory.Exists).Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.OrdinalIgnoreCase)){
            var folder=new DirectoryInfo(dir);
            FileInfo[] files;
            try{
                if(folder.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                files=folder.GetFiles("*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint});
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){continue;}
            foreach(var file in files){
                if(!file.Attributes.HasFlag(FileAttributes.ReparsePoint)&&file.Length>0&&file.Length<=Limit&&
                   Regex.IsMatch(file.Extension,@"^\.(zip|7z|rar)$",RegexOptions.IgnoreCase))yield return file;
            }
        }
    }
}
