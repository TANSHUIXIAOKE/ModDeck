using System.Security.Cryptography;
namespace ModDeck;

public record Loadout(string Id,string Game,string Name,string[] Enabled);
public record LoadoutUndo(string[] Enabled,string After);
public record HealthRow(string Key,string Name,int Files,string[] Issues);
public record SwitchView(string Id,string Ticket,string Name,string[] Enable,string[] Disable,string[] Notes,bool Code);

public partial class Installer
{
    SwitchView? lastSwitch;
    string switchStamp="";
    Pack[] Managed(Game g)=>storage.Data.Packs.Where(p=>p.Game==g.Id&&p.Installed).OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray();

    public void SaveLoadout(Game game,string name,string[] enabled){
        var presets=storage.Data.Loadouts;
        name=name.Trim();
        if(name.Length is <1 or >32||name.Any(char.IsControl))throw new InvalidDataException("方案名请填写 1 到 32 个字符。");
        var list=Managed(game);
        if(game.Rule.Folder==""||list.Length==0||enabled.Any(key=>!list.Any(p=>p.Key==key)))
            throw new InvalidOperationException("可用模组发生变化，请刷新后重试。");
        if(presets.Where(x=>x.Game==game.Id).Any(x=>string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("当前游戏已有同名方案，请换个名称。");
        if(presets.Count(x=>x.Game==game.Id)>=30)throw new InvalidOperationException("每款游戏最多保存 30 套方案。");
        var profile=new Loadout(Guid.NewGuid().ToString("N"),game.Id,name,enabled.Distinct().ToArray());
        presets.Add(profile);
        try{storage.Save();}catch{presets.Remove(profile);throw;}
    }
    public void DeleteLoadout(Game game,string id){
        var presets=storage.Data.Loadouts;
        var index=presets.FindIndex(x=>x.Id==id&&x.Game==game.Id);
        if(index<0)throw new InvalidOperationException("没有找到这套方案。");
        var old=presets[index];presets.RemoveAt(index);
        try{storage.Save();}catch{presets.Insert(index,old);throw;}
    }
    static string Stamp(Game game,Pack[] list)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new{game.Id,game.Build,game.Root,items=list.Select(p=>new{p.Key,p.Hash,p.Enabled,p.Files,p.Requires})})));

    // Only files in the encrypted deployment manifest are examined. A disabled mod lives in stage.
    (string Actual,string Other) ManagedPair(Game game,Pack p,int index){
        var entry=p.Files[index];
        GuardSaves(entry.Path);
        string local=Safe(game.Root,entry.Path),stage=Stage(p,index);
        return p.Enabled?(local,stage):(stage,local);
    }
    static void CheckLoader(Game g,Pack pack,Pack[] all,Pack[] active){
        string first=pack.Files[0].Path;
        if(g.Id==Catalog.DD&&pack.Mod!=8){
            var known=all.Any(p=>p.Mod==8);
            if(known?!active.Any(p=>p.Mod==8):!Catalog.Ready(g.Rule,g.Root))
                throw new InvalidOperationException("需要启用 REFramework。");
        }
        if(first.StartsWith("DawnOfWar4/")&&!Directory.Exists(Safe(g.Root,"DawnOfWar4/BepInEx/plugins")))throw new InvalidOperationException("请先检查 BepInEx。");
        if(first.StartsWith("crmods/")&&(!File.Exists(Safe(g.Root,"winmm.dll"))||File.Exists(Safe(g.Root,"xinput1_4.dll"))))throw new InvalidOperationException("请先检查 DLL Mod Loader。");
        if(first.StartsWith("crml/")&&(!Catalog.Ready(g.Rule,g.Root)||File.Exists(Safe(g.Root,"winmm.dll"))))throw new InvalidOperationException("请先检查 CRML 加载器。");
        if(g.Rule.Method=="smapi"&&!Catalog.Ready(g.Rule,g.Root))throw new InvalidOperationException("请先检查 SMAPI。");
    }
    static void CheckSet(Game game,Pack p,Pack[] all,Pack[] active,List<string> notes){
        CheckCycle(p,active);
        CheckLoader(game,p,all,active);
        CheckHotkeys(game,p,active.Any(x=>HasHotkeys(x.Files)));
        if(p.Mod!=0&&active.Any(x=>x!=p&&x.Mod==p.Mod))throw new InvalidOperationException("同一模组只能启用一个版本。");
        if(game.Id==Catalog.DD&&p.Mod is 150 or 1311&&active.Any(x=>x.Mod==(p.Mod==150?1311:150)))
            throw new InvalidOperationException("Clock 与 _NickCore 不可同时启用。");
        foreach(var req in p.Requires.Where(r=>!r.Optional)){
            if(req.Id>0&&active.Any(x=>x.Mod==req.Id&&x!=p)){
                if(req.Notes!=""&&!req.Notes.Equals("required",StringComparison.OrdinalIgnoreCase))notes.Add(req.Name+" · "+req.Notes);
                continue;
            }
            if(req.Id>0&&all.Any(x=>x.Mod==req.Id))throw new InvalidOperationException("需要同时启用前置「"+req.Name+"」。");
            if(game.Id==Catalog.DD&&req.Id==8&&Catalog.Ready(game.Rule,game.Root))continue;
            if(game.Id==Catalog.DD&&req.Id==30&&p.UsesHotkeys&&ExternalHotkeys(game))continue;
            notes.Add("请核实外部前置「"+req.Name+"」"+req.Notes);
        }
    }
    public HealthRow[] Health(Game game){
        GuardSaves(game.Root);
        var all=Managed(game);
        var active=all.Where(p=>p.Enabled).ToArray();
        return all.Select(p=>{
            List<string> issues=[];
            if(game.Updating)issues.Add("游戏正在更新，请稍后复查。");
            if(game.Build!=p.Build)issues.Add("游戏版本已变化，请核对兼容性。");
            if(game.Root!=p.Root||!Directory.Exists(game.Root))issues.Add("游戏目录已变化或不可用。");
            else{
                if(p.Enabled)try{CheckSet(game,p,all,active,issues);}catch(Exception e){issues.Add(e.Message);}
                for(int i=0;i<p.Files.Count;i++){
                    try{
                        var (actual,other)=ManagedPair(game,p,i);
                        var f=p.Files[i];
                        if(!File.Exists(actual))issues.Add("缺失 · "+f.Path);
                        else if(Storage.Digest(actual)!=f.Hash)issues.Add("内容已改变 · "+f.Path);
                        if(File.Exists(other)||Directory.Exists(other))issues.Add("切换目标已被占用 · "+f.Path);
                    }catch(Exception){issues.Add("无法核验 · "+p.Files[i].Path);}
                }
            }
            return new HealthRow(p.Key,p.Name,p.Files.Count,issues.Distinct().ToArray());
        }).ToArray();
    }

    // Empty is a built-in preset; undo only exists until the next change to this game.
    SwitchView PrepareSwitch(Game game,string id,List<(string Src,string Dest,string Hash)> moves){
        CheckGame(game);
        var all=Managed(game);
        if(all.Length==0)throw new InvalidOperationException("当前游戏还没有受管理的模组。");
        var profile=id switch{
            "off"=>new Loadout(id,game.Id,"全部停用",[]),
            "undo" when storage.Data.LastSwitch.TryGetValue(game.Id,out var last)&&last.After==Stamp(game,all)
                =>new Loadout(id,game.Id,"上次切换前的组合",last.Enabled),
            _=>storage.Data.Loadouts.FirstOrDefault(l=>l.Game==game.Id&&l.Id==id)
                ??throw new InvalidOperationException("方案不可用，请重新选择。")
        };
        var desired=profile.Enabled.ToHashSet();
        var active=all.Where(p=>desired.Contains(p.Key)).ToArray();
        if(active.Length!=desired.Count)throw new InvalidOperationException("方案中有已卸载的模组，请重新选择并保存方案。");
        List<string> notes=[];
        bool code=false;
        foreach(var p in all){
            bool enable=desired.Contains(p.Key);
            if(!p.Enabled&&!enable)continue;
            if(p.Root!=game.Root||enable&&p.Build!=game.Build)
                throw new InvalidOperationException("「"+p.Name+"」的游戏目录或版本已变化，请检查后重新安装。");
            if(enable)try{CheckSet(game,p,all,active,notes);}
            catch(Exception e){throw new InvalidOperationException("「"+p.Name+"」"+e.Message);}
            for(int i=0;i<p.Files.Count;i++){
                var (actual,other)=ManagedPair(game,p,i);
                var f=p.Files[i];
                if(!File.Exists(actual)||Storage.Digest(actual)!=f.Hash)
                    throw new IOException("「"+p.Name+"」文件缺失或已改变，无法切换："+f.Path);
                if(enable==p.Enabled)continue;
                if(File.Exists(other)||Directory.Exists(other))throw new IOException("切换目标已存在，不会覆盖："+f.Path);
                if(enable&&Match(f.Path,@"\.(dll|lua|wasm|js)$"))code=true;
                moves.Add((actual,other,f.Hash));
            }
        }
        return new(id,Guid.NewGuid().ToString("N"),profile.Name,
            active.Where(p=>!p.Enabled).Select(p=>p.Key).ToArray(),
            all.Where(p=>p.Enabled&&!desired.Contains(p.Key)).Select(p=>p.Key).ToArray(),notes.Distinct().ToArray(),code);
    }
    public SwitchView PreviewSwitch(Game game,string id){
        lastSwitch=null;
        var view=PrepareSwitch(game,id,[]);
        switchStamp=Stamp(game,Managed(game));
        lastSwitch=view;
        return view;
    }
    public void ApplySwitch(Game game,string token,bool reviewed,bool trusted){
        var view=lastSwitch;lastSwitch=null;
        var all=Managed(game);
        if(view==null||view.Ticket!=token||switchStamp!=Stamp(game,all))
            throw new InvalidOperationException("方案或游戏状态已改变，请重新查看切换内容。");
        List<(string Src,string Dest,string Hash)> moves=[];
        var check=PrepareSwitch(game,view.Id,moves);
        if(!view.Enable.SequenceEqual(check.Enable)||!view.Disable.SequenceEqual(check.Disable)||!view.Notes.SequenceEqual(check.Notes))
            throw new InvalidOperationException("切换内容改变，请重新查看。");
        if(check.Code&&!trusted||check.Notes.Length>0&&!reviewed)throw new InvalidOperationException("请先确认文件来源和前置。");
        if(moves.Count==0)return;
        var history=storage.Data.LastSwitch;
        var previous=all.Where(p=>p.Enabled).Select(p=>p.Key).ToArray();
        history.TryGetValue(game.Id,out var prior);
        ApplyMoves(moves,()=>{
            foreach(var p in all){
                if(view.Enable.Contains(p.Key))p.Enabled=true;
                if(view.Disable.Contains(p.Key))p.Enabled=false;
            }
            if(view.Id=="undo")history.Remove(game.Id);
            else history[game.Id]=new(previous,Stamp(game,all));
            storage.LogOperation(game,view.Id=="undo"?"undoSwitch":"switch",all.Where(p=>view.Enable.Contains(p.Key)||view.Disable.Contains(p.Key)).ToList());
        },()=>{
            foreach(var p in all)p.Enabled=previous.Contains(p.Key);
            if(prior!=null)history[game.Id]=prior;else history.Remove(game.Id);
        });
    }
}
