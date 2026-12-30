namespace ModDeck;

public record TaskFile(string Key,int Mod,int File,string Hash);
public record Journey(string Id,string Game,string Root,string Build,int Mod,string Main,TaskFile[] Items,string Phase,DateTime At);
public record GamePreference(string Note,int Reserve,bool Share);
public record Operation(string Id,string Game,string Kind,string[] Keys,string[] Names,DateTime At);

public partial class Storage
{
    void RebindTasks(Pack job,Pack existing){
        Data.Tasks=Data.Tasks.Select(t=>{
            if(t.Game!=job.Game||!t.Items.Any(item=>item.Key==job.Key||item.Key==existing.Key))return t;
            var items=t.Items.Select(item=>item.Key==job.Key||item.Key==existing.Key?
                new TaskFile(existing.Key,existing.Mod,existing.File,existing.Hash):item).DistinctBy(item=>item.Key).ToArray();
            return t with{Items=items,Main=t.Main==job.Key?existing.Key:t.Main,
                Mod=t.Main==job.Key||t.Main==existing.Key?existing.Mod:t.Mod};
        }).ToList();
    }
    // A checkpoint describes the intended packages. Chat, signed links, previous
    // preview tickets and trust decisions are never resumed.
    public Journey Track(Game game,int mod,string main,string[] keys,string phase){
        if(game.Rule.Folder==""||mod<0||phase is not ("resolve" or "download" or "review" or "repair")||keys.Length>20||
           keys.Length!=keys.Distinct().Count())throw new InvalidDataException("安装任务无效。");
        var items=keys.Select(Get).ToArray();
        if(items.Any(x=>x.Game!=game.Id||x.Installed)||items.Length==0&&(mod==0||phase!="resolve"||main!=""||game.Rule.Nexus=="")||
           items.Length>0&&!items.Any(p=>p.Key==main&&p.Mod==mod))throw new InvalidOperationException("请核对主模组和同一游戏的文件。");
        var prior=Data.Tasks;
        var same=prior.FirstOrDefault(j=>j.Game==game.Id&&
            (main!=""&&main==j.Main||mod>0&&mod==j.Mod&&(j.Main==""||main=="")));
        var updated=new Journey(same?.Id??Guid.NewGuid().ToString("N"),game.Id,game.Root,game.Build,mod,main,
            items.Select(p=>new TaskFile(p.Key,p.Mod,p.File,p.Hash)).ToArray(),phase,DateTime.UtcNow);
        Data.Tasks=prior.Where(j=>j!=same).Prepend(updated).Take(50).ToList();
        try{Save();}catch{Data.Tasks=prior;throw;}
        return updated;
    }
    public Journey Resume(Game game,string id){
        var task=Data.Tasks.SingleOrDefault(j=>j.Id==id&&j.Game==game.Id)??throw new InvalidOperationException("此任务已经结束。");
        if(task.Root!=game.Root||task.Build!=game.Build||game.Updating||game.Rule.Folder==""||!Directory.Exists(game.Root))
            throw new InvalidOperationException("游戏目录或版本已变，请重新选择模组并核对。");
        foreach(var row in task.Items){
            var p=Get(row.Key);
            if(p.Game!=game.Id||p.Mod!=row.Mod||p.File!=row.File||p.Key==task.Main&&p.Installed||
                row.Hash!=""&&p.Hash!=row.Hash||p.Cached&&(!File.Exists(FileOf(p))||Digest(FileOf(p))!=p.Hash))
                throw new InvalidOperationException("任务中的文件已变化，请重新选择安装包。");
        }
        return task;
    }
    public void ForgetTask(string id){
        var prior=Data.Tasks;
        Data.Tasks=prior.Where(j=>j.Id!=id).ToList();
        try{Save();}catch{Data.Tasks=prior;throw;}
    }
    public void Remember(Game game,string note,int reserve,bool share){
        note=note.Trim();
        if(note.Length>200||note.Any(char.IsControl)||reserve is <0 or >4096||Installer.Redact(note)!=note)
            throw new InvalidDataException("请用 200 字以内的单行文字描述偏好，避免填写密钥、链接或个人路径。预留空间可填 0 至 4096 GiB。");
        var old=Data.Preferences;
        Data.Preferences=new(old);
        if(note==""&&reserve==0)Data.Preferences.Remove(game.Id);
        else Data.Preferences[game.Id]=new(note,reserve,note!=""&&share);
        try{Save();}catch{Data.Preferences=old;throw;}
    }
    public void CheckSpace(string game,string folder,long amount){
        if(!Data.Preferences.TryGetValue(game,out var settings)||settings.Reserve<=0)return;
        string drive=Path.GetPathRoot(Path.GetFullPath(folder))!;
        long bytes=new DriveInfo(drive).AvailableFreeSpace;
        if(bytes-settings.Reserve*1073741824L<Math.Max(amount,0))
            throw new IOException($"按游戏偏好需在 {drive} 预留 {settings.Reserve} GiB。请清理空间或修改预留值。");
    }
    internal void LogOperation(Game game,string kind,List<Pack> packs){
        var entry=new Operation(Guid.NewGuid().ToString("N"),game.Id,kind,packs.Select(x=>x.Key).ToArray(),
            packs.Select(x=>(x.Name+" "+x.Version).Trim()).ToArray(),DateTime.UtcNow);
        Data.History=Data.History.Prepend(entry).Take(100).ToList();
        if(kind is "install" or "replace")
            Data.Tasks=Data.Tasks.Where(j=>j.Game!=game.Id||!packs.Any(p=>p.Installed&&
                (j.Main==p.Key||j.Main==""&&j.Mod>0&&j.Mod==p.Mod))).ToList();
    }
}
