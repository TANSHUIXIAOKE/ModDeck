namespace ModDeck;

public record InstallReport(string Ticket,string Body,string[] Plans,bool Ready,string AgentBody="");
public record QuickPreview(List<Preview> Items,bool Immediate,string[] Versions,AgentNeed[]? Needs=null);

// Chat suggestions use these fixed choices. Adaptive trials use a separate
// consented snapshot and the same native routing and deployment checks.
public partial class Installer
{
    record Choice(string Label,(string Key,string Hash)[] Packages,string Branch);
    readonly List<Choice> choices=[];
    List<Preview> lastPreview=[];
    (string Key,string Hash)[] lastPacks=[];
    string ticket="",lastGame="",lastError="",diagnosticNotes="";
    string[] diagnosticInputs=[];

    static void GuardSaves(string path){
        if(Regex.IsMatch(path.Replace('\\','/'),@"(?:^|/)(?:saves?|save[ _-]?games?|save[ _-]?data|saved|saved games|userdata|profiles?|存档|存档文件)(?:/|$)|\.(sav|save|sav[0-9]+|ess|fos|lsv|sl2|co2|rpgsave|sfs|skse|bak|dmp)(?:\.|$)",RegexOptions.IgnoreCase))
            throw new InvalidDataException("含存档、用户数据或备份路径，已阻止操作。");
    }
    static string[] Variants(Game game,IEnumerable<string> inputs){
        // Only mutually exclusive data packs with a common option layout.
        // Do not infer optional code, installer instructions or dependencies.
        var ext=game.Rule.Method switch{"lang"=>".lang","archive"=>".archive",_=>""};
        if(ext=="")return [];
        var groups=new HashSet<string>(StringComparer.Ordinal);
        string? common=null;
        foreach(var path in inputs){
            if(Match(path,@"^(readme|license|changelog|安装说明|使用说明|操作说明|说明|how to use|usage)[^/]*\.(txt|md)$"))continue;
            if(Ext(path)!=ext)return [];
            var match=Regex.Match(path,@"^((?:[^/]+/)?(?:options?|variants?|alternatives?|choose one|任选|可选|二选一)/)([^/]{1,60}/)(.+)$",RegexOptions.IgnoreCase);
            if(!match.Success||Match(path,@"(?:^|/)(fomod|scripts|bin|mods|archives)(/|$)"))return [];
            try{GuardSaves(path);}catch(InvalidDataException){return [];}
            common??=match.Groups[1].Value;
            if(common!=match.Groups[1].Value)return [];
            groups.Add(common+match.Groups[2].Value);
        }
        return groups.Count is >=2 and <=10?groups.Order().ToArray():[];
    }
    void BuildChoices(Game game,List<Pack> packs,string branch){
        choices.Clear();
        if(packs.Count==0||packs.Any(p=>p.Game!=game.Id||!p.Cached||p.Installed))return;
        if(packs.Count==1&&lastPreview[0].Error.Contains("可选分支")){
            foreach(var version in Variants(game,lastPreview[0].Inputs))
                choices.Add(new("仅预览 "+version,lastPacks,version));
        }
        if(branch==""&&lastPreview.Any(x=>x.Error!=""||x.Review.Count>0)){
            var combined=packs.ToList();
            for(int i=0;i<combined.Count&&combined.Count<20;i++){
                var ids=combined[i].Requires.Where(x=>x.Id>0&&!x.Optional).Select(x=>x.Id).ToList();
                if(game.Id==Catalog.DD&&!Catalog.Ready(game.Rule,game.Root))ids.Add(8);
                foreach(int id in ids.Distinct()){
                    if(combined.Count>=20||combined.Any(x=>x.Mod==id))continue;
                    if(game.Id==Catalog.DD&&id==30&&combined[i].UsesHotkeys&&ExternalHotkeys(game))continue;
                    var available=storage.Data.Packs.Where(x=>x.Game==game.Id&&(x.Source=="Nexus Mods"||x.Index.Count>0||Storage.KnownDD2Framework(x)||game.Id==Catalog.DD&&id==30)&&x.Mod==id&&x.Cached).ToArray();
                    if(available.Length==1&&!available[0].Installed)combined.Add(available[0]);
                }
            }
            if(combined.Count>packs.Count)
                choices.Add(new("连同已缓存的前置一起预览 · "+string.Join("、",combined.Skip(packs.Count).Select(p=>p.Name)),
                    combined.Select(p=>(p.Key,p.Hash)).ToArray(),""));
        }
        choices.Add(new(lastPreview.Any(x=>x.Error!="")?"重新检查原始安装包":"按当前游戏规则安装",lastPacks,""));
    }
    public void RequirePreview(Game game,string token){
        if(ticket.Length==0||ticket!=token||game.Id!=lastGame||game.Build!=previewBuild||game.Root!=previewRoot||lastPreview.Count==0)
            throw new InvalidOperationException("安装预览已变化，请重新检查安装包。");
    }
    // Only explicit clicks on a single uncomplicated data package can deploy
    // without a second confirmation. The installer still checks the ticket,
    // destination and content hashes again when committing.
    bool SimpleData(Game game,List<Pack> packs){
        if(packs.Count!=1||lastPreview.Count!=1||lastPreview[0].Key!=packs[0].Key)return false;
        var pack=packs[0];var view=lastPreview[0];
        var ext=game.Rule.Method switch{"lang"=>".lang","archive"=>".archive",_=>""};
        return ext!=""&&game.Id==pack.Game&&pack.Cached&&!pack.Installed&&
            (pack.Source=="本地导入"||pack.Source=="Nexus Mods"&&pack.Index.Count>0)&&
            pack.Requires.Count==0&&pack.Instructions==""&&pack.FileNotes==""&&
            view.Error==""&&view.Review.Count==0&&!view.Code&&view.Readme==""&&view.Skipped.Length==0&&
            view.Files.Count>0&&view.Files.All(f=>Ext(f.Path)==ext);
    }
    public QuickPreview PrepareQuick(Game game,List<Pack> selected){
        if(selected.Count==0||game.Rule.Folder==""||selected.Any(p=>p.Game!=game.Id||p.Installed||!p.Cached))
            throw new InvalidOperationException("请选择同一款已适配游戏中已下载、未安装的模组。");
        var views=PreviewAll(game,selected);
        int combined=choices.FindIndex(c=>c.Branch==""&&c.Packages.Length>selected.Count);
        if(combined>=0)views=Recheck(game,views[0].Ticket,combined+1);
        var versions=choices.TakeWhile(c=>c.Branch!="").Select(c=>c.Branch.TrimEnd('/')).ToArray();
        var gaps=Gaps(game,views.Select(v=>storage.Get(v.Key)).ToList());
        return new(views,combined<0&&SimpleData(game,selected),versions,gaps);
    }
    public void CommitQuick(Game game,List<Pack> packs,string token){
        RequirePreview(game,token);
        if(!SimpleData(game,packs))throw new InvalidOperationException("需要核对安装内容，请重新预览。");
        Commit(game,packs,token,false,false);
    }
    public void Commit(Game game,List<Pack> packs,string token,bool reviewed,bool trusted){
        RequirePreview(game,token);
        try{Change(game,packs,"install",reviewed,trusted);}
        catch(Exception e){lastError=e.Message;throw;}
    }
    public List<Preview> Recheck(Game game,string token,int number){
        RequirePreview(game,token);
        if(number<1||number>choices.Count)throw new InvalidDataException("找不到这个预览方案。");
        var choice=choices[number-1];
        var packages=choice.Packages.Select(x=>{
            var p=storage.Get(x.Key);
            if(p.Game!=game.Id||p.Hash!=x.Hash||p.Installed||!p.Cached)throw new InvalidDataException("安装包状态已变化，请重新预览。");
            return p;
        }).ToList();
        var alternatives=choices.ToArray();
        var result=PreviewCore(game,packages,choice.Branch);
        // Closing a preview is not approval. Keep the local alternatives available
        // under the new ticket so another branch can be checked before committing.
        choices.Clear();choices.AddRange(alternatives);
        return result;
    }
    internal static string Redact(string? value,int limit=420){
        var s=Regex.Replace(value??"",@".*(?:[a-z]:[/\\]|\\\\|/(?:home|users)/|sk-[\w-]{10,}|(?:token|key|secret|password|cookie|authorization|密钥|口令)\s*[:=]|BEGIN .*PRIVATE KEY).*","[已隐藏]",RegexOptions.IgnoreCase|RegexOptions.NonBacktracking);
        s=Regex.Replace(s,@"https?://\S+|[\w.+-]+@[\w.-]+|\b[A-Za-z0-9_-]{36,}\b","[已隐藏]",RegexOptions.IgnoreCase|RegexOptions.NonBacktracking);
        return s.Length>limit?s[..limit]+"…":s;
    }
    public InstallReport Report(Game game,string token,bool notes,bool includeInstalled=false){
        RequirePreview(game,token);
        var text=new StringBuilder();
        void Line(string label,string? value,int length=420){
            if(!string.IsNullOrWhiteSpace(value)&&text.Length<9500)text.AppendLine(label+"  "+Redact(value,length));
        }
        Line("游戏",game.Rule.Title);
        Line("游戏规则",game.Rule.Tips);
        Line("安装时的错误",lastError);
        foreach(var view in lastPreview.Take(12)){
            var p=storage.Get(view.Key);
            Line("模组",p.Name+" "+p.Version);
            Line("检查结果",view.Error==""?view.Rule:view.Error);
            foreach(var warning in view.Review.Concat(view.Checks).Take(6))Line("核对",warning);
            foreach(var dep in p.Requires.Take(8))Line(dep.Optional?"可选":"前置",dep.Name+" "+dep.Notes,150);
            foreach(var src in view.Inputs.Take(20))Line("包内",src,180);
            foreach(var dest in view.Files.Take(12))Line("拟新增",dest.Path,180);
            if(notes){
                Line("作者说明",p.Instructions,850);Line("版本说明",p.FileNotes,450);
                Line("包内 README",view.Readme,1250);
            }
        }
        var labels=choices.Select(x=>Redact(x.Label,160)).ToArray();
        for(int i=0;i<labels.Length;i++)text.AppendLine($"本机可预览方案 {i+1}  "+labels[i]);
        if(includeInstalled)text.AppendLine(ModInventory.Describe(ModInventory.Collect([game],storage.Data.Packs),3000));
        string body=text.ToString();
        return new(ticket,body,labels,lastPreview.All(x=>x.Error=="")||choices.Count>1,AgentContext(game,body).Text);
    }
}
