namespace ModDeck;

public partial class Installer
{
    // A separate installer owns the replacement preview. Its ticket cannot
    // be used with the regular single-click installer.
    Pack? retiring;
    record Replacement(Installer Worker,Pack Old,Pack Next,string Stamp,string OldHash);
    Replacement? replacement;
    void CheckReplacement(Game game,Pack old,Pack next){
        CheckGame(game);
        bool match=old.Mod>0&&old.Mod==next.Mod&&old.File>0&&next.File>0&&old.File!=next.File||
            old.ProjectId!=""&&old.ProjectId==next.ProjectId;
        if(!match||old==next||old.Game!=game.Id||next.Game!=game.Id||!old.Enabled||!old.Installed||
           old.Root!=game.Root||old.Build!=game.Build||next.Installed||!next.Cached||next.Hash==old.Hash)
            throw new InvalidOperationException("仅可切换同一游戏中已启用模组的其他已下载版本。");
        if(!old.Cached||!File.Exists(storage.FileOf(old))||Storage.Digest(storage.FileOf(old))!=old.Hash)
            throw new InvalidOperationException("原安装包已缺失或改变，无法保证可切回，请先核对。");
        if(game.Id==Catalog.DD&&old.Mod==8||HasHotkeys(old.Files)||
            old.Mod>0&&Managed(game).Any(x=>x!=old&&x.Requires.Any(d=>d.Id==old.Mod&&!d.Optional)))
            throw new InvalidOperationException("框架或被其他模组依赖的版本需要单独核对，不直接替换。");
        for(int i=0;i<old.Files.Count;i++){
            var (actual,stage)=ManagedPair(game,old,i);
            if(!File.Exists(actual)||Storage.Digest(actual)!=old.Files[i].Hash||File.Exists(stage)||Directory.Exists(stage))
                throw new IOException("原版文件已改变或暂存位置被占用，保留现场："+old.Files[i].Path);
        }
    }
    public Preview PreviewVersion(Game game,Pack old,Pack next){
        replacement=null;
        CheckReplacement(game,old,next);
        var worker=new Installer(storage){retiring=old};
        var view=worker.PreviewAll(game,[next]).Single();
        if(view.Error!="")throw new InvalidDataException(view.Error);
        if(worker.Gaps(game,[next]).Length!=0)throw new InvalidOperationException("请先补齐新版本要求的前置。");
        worker.Trial([view],default);
        view.Review.Add("将撤下当前版本并部署所选版本。两个已下载的安装包均会保留。");
        replacement=new(worker,old,next,Stamp(game,Managed(game)),old.Hash);
        return view;
    }
    public void ApplyVersion(Game game,string token,bool reviewed,bool trusted){
        var plan=replacement??throw new InvalidOperationException("版本预览已失效。");
        var worker=plan.Worker;
        worker.RequirePreview(game,token);
        if(!reviewed||worker.lastPreview.Any(x=>x.Code)&&!trusted)
            throw new InvalidOperationException("请核对版本、来源及代码信任。");
        if(plan.Stamp!=Stamp(game,Managed(game))||plan.OldHash!=plan.Old.Hash||
           !storage.Data.Packs.Contains(plan.Next)||!storage.Data.Packs.Contains(plan.Old)||worker.Gaps(game,[plan.Next]).Length>0)
            throw new InvalidOperationException("安装状态或前置已变化，请重新预览版本。");
        CheckReplacement(game,plan.Old,plan.Next);
        replacement=null;
        worker.Commit(game,[plan.Next],token,reviewed,trusted);
        previews.Clear();ticket="";choices.Clear();lastPreview=[];
        // Only staging copies are expendable. The verified original archive stays.
        try{storage.ClearStage(plan.Old);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    bool OwnedByRetiring(string path)=>retiring!=null&&retiring.Files.Any(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase));
    public void UndoInstall(Game game,string id){
        var op=storage.Data.History.FirstOrDefault(o=>o.Game==game.Id);
        if(op==null||op.Id!=id||op.Kind!="install")throw new InvalidOperationException("最近操作已变化，请重新查看记录。");
        var batch=op.Keys.Select(storage.Get).ToList();
        if(batch.Any(p=>!p.Enabled||p.Root!=game.Root||p.Build!=game.Build))throw new InvalidOperationException("游戏版本或启用状态已变化，请先检查文件。");
        Change(game,batch,"uninstall");
    }
}
