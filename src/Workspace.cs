using System.Security.Principal;
using System.Security.Cryptography;

namespace ModDeck;

public partial class Storage
{
    public static string DefaultLocation(string app,string config){
        var parent=new DirectoryInfo(app).Parent;
        var location=parent?.Parent?.Name.Equals("projects",StringComparison.OrdinalIgnoreCase)==true
            ?parent.Parent.Parent?.FullName:parent?.FullName;
        if(location==null||string.Equals(Path.GetPathRoot(location),Path.GetPathRoot(config),StringComparison.OrdinalIgnoreCase))return config;
        var sid=WindowsIdentity.GetCurrent().User!.Value;
        var id=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sid)))[..16];
        return Path.Combine(location,"ModDeckData",id);
    }
    // Keep the encrypted settings profile small and independent of application updates.
    public void SetUpWorkspace(string preferred){
        var dest=string.IsNullOrEmpty(Data.Workspace)?preferred:Data.Workspace;
        if(string.Equals(ConfigHome,dest,StringComparison.OrdinalIgnoreCase))return;
        if(Data.Workspace!=""&&!Directory.Exists(dest)&&Data.Packs.Any(p=>p.Cached||p.Installed))
            throw new IOException("未找到原模组数据目录，请检查磁盘连接后重试。");
        if(!Path.IsPathFullyQualified(dest)||dest.StartsWith(@"\\"))throw new IOException("请选择本机数据目录。");
        var parent=Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        if(parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("请检查数据目录链接。");
        Vault.Restrict(dest);
        foreach(string name in new[]{"packages","web"}){
            var old=Installer.Safe(ConfigHome,name);
            if(!Directory.Exists(old))continue;
            var next=Installer.Safe(dest,name);
            if(Directory.Exists(next)&&name=="web"){
                // An old client may have been launched again. Keep it separate from the new profile.
                next=Installer.Safe(dest,"legacy-web");
            }
            CopyChecked(old,next);
        }
        if(Data.Workspace!=dest){Data.Workspace=dest;Save();}
        Home=dest;
    }
    static void CopyChecked(string from,string to){
        var files=new List<(string old,string dest)>();
        var dirs=new List<string>();
        void Copy(string a,string b){
            Directory.CreateDirectory(b);
            dirs.Add(a);
            foreach(string file in Directory.EnumerateFileSystemEntries(a)){
                FileAttributes attrs=File.GetAttributes(file);
                if(attrs.HasFlag(FileAttributes.ReparsePoint))throw new IOException("迁移中发现链接，保留原文件。");
                var target=Installer.Safe(b,Path.GetFileName(file));
                if(attrs.HasFlag(FileAttributes.Directory)){Copy(file,target);continue;}
                if(!File.Exists(target))File.Copy(file,target,false);
                if(Digest(target)!=Digest(file))throw new IOException("迁移时发现同名不同内容文件，已停止。");
                files.Add((file,target));
            }
        }
        Copy(from,to);
        foreach(var (file,target) in files){
            if(File.Exists(target)&&Digest(target)==Digest(file))File.Delete(file);
        }
        foreach(string dir in dirs.AsEnumerable().Reverse())if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
    public long ClearStage(Pack pack){
        long freed=0;
        if(pack.Installed)return 0;
        var dir=Installer.Safe(Folder(pack),"stage");
        if(!Directory.Exists(dir))return 0;
        foreach(string file in Directory.EnumerateFiles(dir)){
            if(!Regex.IsMatch(Path.GetFileName(file),@"^\d+$")||File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))continue;
            long length=new FileInfo(file).Length;
            File.Delete(file);freed+=length;
        }
        return freed;
    }
    public long ClearTemporary(){
        long total=0;
        // Only remove interrupted rehearsals in the private app workspace.
        foreach(var dir in new DirectoryInfo(Home).EnumerateDirectories("trial-*")){
            if(!Regex.IsMatch(dir.Name,@"^trial-[0-9a-f]{32}\z")||dir.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
            try{
                string marker=Installer.Safe(dir.FullName,".moddeck-trial");
                if(!File.Exists(marker)||new FileInfo(marker).Length!=1||File.ReadAllText(marker)!="1")continue;
                var entries=dir.EnumerateFileSystemInfos("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}).ToList();
                long n=entries.OfType<FileInfo>().Sum(f=>f.Length);
                foreach(var f in entries.OfType<FileInfo>().Where(f=>f.FullName!=marker))f.Delete();
                foreach(var d in entries.OfType<DirectoryInfo>().OrderByDescending(d=>d.FullName.Length))d.Delete(false);
                File.Delete(marker);dir.Delete(false);total+=n;
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException){}
        }
        var incoming=Installer.Safe(Home,"incoming");
        if(Directory.Exists(incoming)){
            foreach(var file in new DirectoryInfo(incoming).EnumerateFiles()){
                if(!Regex.IsMatch(file.Name,@"^[a-f0-9]{32}\.part(?:\.crdownload)?$")||file.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                try{long n=file.Length;file.Delete();total+=n;}catch(IOException){ }
            }
        }
        if(Directory.Exists(Downloads)){
            try{
                var dir=new DirectoryInfo(Downloads);
                if(!dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                foreach(var f in dir.EnumerateFiles(".moddeck-*.part")){
                    if(!Regex.IsMatch(f.Name,@"^\.moddeck-[a-f0-9]{32}\.part$")||f.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                    long n=f.Length;f.Delete();total+=n;
                }
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
        foreach(var p in Data.Packs){
            total+=ClearStage(p);
            var part=Installer.Safe(Folder(p),"download.part");
            if(File.Exists(part)){long n=new FileInfo(part).Length;File.Delete(part);total+=n;}
        }
        return total;
    }
}
