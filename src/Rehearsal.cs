using System.Security.Cryptography;
namespace ModDeck;

public partial class Workshop
{
    static string DialogueFolder(Project p)=>"ModDeck_"+p.Id[..8];
    static ProjectFile Manifest(Project p)=>new(DialogueFolder(p)+"/manifest.json",JsonSerializer.Serialize(new{
        Name="ModDeck "+p.Id[..8],Author="Local",Version="1.0.0",Description="Custom daily dialogue",
        UniqueID="ModDeck.Dialogue"+p.Id[..8],ContentPackFor=new{UniqueID="Pathoschild.ContentPatcher"}
    }));
    static void ValidateDialogue(Project p){
        var file=p.Files.SingleOrDefault(f=>f.Path==DialogueFolder(p)+"/content.json");
        if(file==null||!p.Files.Contains(Manifest(p))||p.Files.Any(f=>f!=file&&f!=Manifest(p)&&f.Path!="README.md"))
            throw new InvalidDataException("仅支持工作台生成的独立台词包，需要完整清单与台词文件。");
        using var doc=JsonDocument.Parse(file.Text);
        void Require(bool condition){
            if(!condition)throw new InvalidDataException("只支持 Content Patcher 2.0.0 的日常台词，请检查人物、星期、重复条目和特殊指令。");
        }
        var root=doc.RootElement;
        Require(root.EnumerateObject().Count()==2&&root.GetProperty("Format").GetString()=="2.0.0");
        var changes=root.GetProperty("Changes");
        Require(changes.GetArrayLength() is >0 and <=32);
        HashSet<string> keys=new(StringComparer.OrdinalIgnoreCase);
        foreach(var row in changes.EnumerateArray()){
            string target=row.GetProperty("Target").GetString()??"";
            Require(row.EnumerateObject().Count()==3&&row.GetProperty("Action").GetString()=="EditData"&&
                Regex.IsMatch(target,@"^Characters/Dialogue/[A-Za-z]{2,24}\z"));
            var entries=row.GetProperty("Entries").EnumerateObject();
            Require(entries.Any());
            foreach(var entry in entries){
                var line=entry.Value.GetString();
                Require(entry.Name is "Mon" or "Tue" or "Wed" or "Thu" or "Fri" or "Sat" or "Sun");
                Require(keys.Add(target+"/"+entry.Name)&&!string.IsNullOrWhiteSpace(line)&&line.Length<=400&&
                    !line.Any(char.IsControl)&&line.IndexOfAny(['$','#','{','}','[',']','|','^','%'])<0);
            }
        }
    }
    public Project Example(Game game,string kind){
        if(game.Id!=Catalog.DD&&game.Id!="413150")throw new InvalidOperationException("这个游戏暂时没有离线示例。");
        string name=game.Id=="413150"?"阿比盖尔的周一问候":kind=="counter"?"探索计数器":"半小时休息提醒";
        var p=Create(game,name,true);
        var details=new GuideInfo{Summary=name};
        if(game.Id=="413150"){
            details=details with{Verify="通过 SMAPI 启动，周一与阿比盖尔对话。节日、剧情和其他模组可能优先。"};
            p.Proposed=[Manifest(p),new(DialogueFolder(p)+"/content.json","""
                {
                  "Format": "2.0.0",
                  "Changes": [{
                    "Action": "EditData",
                    "Target": "Characters/Dialogue/Abigail",
                    "Entries": { "Mon": "这周要不要一起去森林里找点新鲜事？" }
                  }]
                }
                """)];
        }else{
            bool counter=kind=="counter";
            var script=counter?"""
                local count = 0
                re.on_draw_ui(function()
                    if imgui.button("Add") then count = count + 1 end
                    imgui.same_line()
                    if imgui.button("Reset") then count = 0 end
                    imgui.text("Found: " .. tostring(count))
                end)
                """:"""
                local start = os.time()
                re.on_frame(function()
                    local seconds = os.difftime(os.time(), start)
                    if seconds >= 1800 and (seconds % 1800) < 15 then
                        draw.text("Time for a break!", 50, 80, 0xFFFFFFFF)
                    end
                end)
                re.on_draw_ui(function()
                    if imgui.button("Restart") then start = os.time() end
                    imgui.text("Minutes: " .. tostring(math.floor(os.difftime(os.time(), start) / 60)))
                end)
                """;
            details=details with{
                Verify=counter?"在 REFramework 的 Script Generated UI 点 Add 增加计数，Reset 清零。重新启动后计数归零。":
                    "从脚本加载起按现实时间计时，每半小时在左上角显示英文休息提醒 15 秒。可在 Script Generated UI 点 Restart 重计。",
                Steps=counter?[new(0,"","Found: 0"),new(0,"Add","Found: 1"),new(0,"Reset","Found: 0")]:
                    [new(1799,"","Minutes: 29"),new(1,"","Time for a break!"),new(15,"Restart","Minutes: 0")]
            };
            p.Proposed=[new("reframework/autorun/ModDeck_"+p.Id[..8]+".lua",script)];
        }
        p.Candidate=details;
        p.Proposed.Add(new("README.md","# "+name+"\n\n"+details.Verify));
        Record(p,name,"这是可直接试跑的本地示例。"+details.Verify);
        return p;
    }

    // No real game path, user profile, vault or package records are passed to the trial installer.
    static List<string> DryInstall(string home,Project test){
        string root=Installer.Safe(home,"trial-"+Guid.NewGuid().ToString("N"));
        if(Directory.Exists(root))throw new IOException("测试目录已存在。");
        Directory.CreateDirectory(root);
        try{
            File.WriteAllText(Installer.Safe(root,".moddeck-trial"),"1");
            string dir=Directory.CreateDirectory(Installer.Safe(root,"mock")).FullName;
            File.WriteAllBytes(Installer.Safe(dir,test.Game==Catalog.DD?"dinput8.dll":"StardewModdingAPI.exe"),[]);
            using var key=new Vault(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),Path.Combine(root,"private.mdk"),true);
            var store=new Storage(root,key);
            var rule=Catalog.For(test.Game,"") with{ProcessName=""};
            var game=new Game(test.Game,rule.Title,dir,"fixture",0,0,false,false,rule,true,"","","",[]);
            var zip=new Workshop(store).Export(test,true);
            var item=store.Import(game,zip);
            var engine=new Installer(store);
            var preview=engine.PreviewAll(game,[item]).Single();
            if(preview.Error!="")throw new InvalidDataException(preview.Error);
            engine.Change(game,[item],"install",trusted:true);
            foreach(var f in preview.Files)
                if(Storage.Digest(Installer.Safe(dir,f.Path))!=f.Hash)throw new InvalidDataException("测试文件校验失败。");
            engine.Change(game,[item],"uninstall");
            if(preview.Files.Any(f=>File.Exists(Installer.Safe(dir,f.Path))))throw new InvalidDataException("卸载测试残留文件。");
            return ["临时目录 · 模拟加载器占位文件，无游戏本体",..preview.Files.Select(f=>"校验通过 · "+f.Path),"打包、试装、哈希比对和卸载通过"];
        }finally{
            if(Directory.Exists(root)&&!File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(root,true);
        }
    }
    public async Task Rehearse(Project p,TrialReport runtime){
        int rev=p.Revision;
        bool pending=p.Proposed.Count>0;
        var info=pending?p.Candidate??=new():p.Current;
        var files=pending?Merge(p,p.Proposed):p.Files.ToList();
        Validate(files);
        string state=runtime.State is "passed" or "limited"?runtime.State:"failed";
        string note=Short(runtime.Note,260);
        var log=runtime.Log.Take(20).Select(x=>Short(x,360)).ToList();
        bool installable=p.Game==Catalog.DD&&files.Any(x=>x.Path.EndsWith(".lua"))||
            p.Game=="413150"&&files.Any(x=>x.Path.EndsWith("/content.json"));
        if(installable&&state!="failed"){
            try{
                var test=new Project{Files=files,Id=p.Id,Game=p.Game};
                log.AddRange(await Task.Run(()=>DryInstall(storage.Home,test)));
                log.Add("已清理临时目录");
            }catch(Exception e)when(e is not OutOfMemoryException){
                state="failed";
                note=e is InvalidDataException?e.Message:"试装失败，请检查工程结构、文件名或数据盘可用空间。";
            }
        }else if(!installable&&state!="failed"){state="limited";note="源码工程 · 未编译或运行";}
        if(rev!=p.Revision)throw new Exception("测试期间项目已更新，请复测。");
        info.Report=new(state,note,log,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        Save(p);
    }
}
