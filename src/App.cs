using System.Windows;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
namespace ModDeck;

public class App:Window
{
    const string Host="https://moddeck.local/";
    readonly WebView2 web=new();
    readonly LockPanel curtain=new(){Visibility=Visibility.Collapsed};
    bool concealed;
    readonly Steam steam=new();
    readonly Func<Library>? librarySource;
    readonly Action<string>? testLaunch;
    readonly Storage storage;
    readonly Installer installer;
    readonly Workshop workshop;
    CancellationTokenSource? writing;
    readonly Dictionary<string,Finder> chats=new();
    readonly HashSet<string> sharedInventories=new();
    string? pickedRoot;
    CancellationTokenSource? asking;
    CancellationTokenSource? repairing;
    CancellationTokenSource? searching;
    Library library=new([],[],[]);
    readonly Dictionary<string,Plan> plans=new();
    bool ending;
    long lastActivity=Environment.TickCount64;
    bool busy;
    CancellationTokenSource? download;
    string browserTicket="";
    DateTime matchUntil;
    void ActivateMatch(BrowserRequest request){
        browserTicket=request.Ticket;
        matchUntil=DateTime.UtcNow.AddMinutes(15);
    }
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [STAThread]public static void Main(){
        using var mutex=new Mutex(true,@"Local\ModDeckDesktop",out bool first);
        if(!first){MessageBox.Show("ModDeck 正在运行，请从任务栏打开。","ModDeck");return;}
        try{
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ModDeck");
            Vault.Restrict(home);
            var gate=new Gate(home);
            if(gate.ShowDialog()!=true)return;
            using var secret=gate.Secret!;
            try{
                gate.Store!.SetUpWorkspace(Storage.DefaultLocation(AppContext.BaseDirectory,home));
                gate.Store.InitializeDownloads();
                gate.Store.BrowserFolder=BrowserFolders.Default();
                gate.Store.ClearTemporary();
            }catch(Exception e){
                MessageBox.Show("数据目录准备失败。请关闭旧版本并检查磁盘权限与可用空间。\n"+e.Message,"ModDeck");
                return;
            }
            var window=new App(gate.Store!);
            application.MainWindow=window;
            application.ShutdownMode=ShutdownMode.OnMainWindowClose;
            application.Run(window);
        }
        catch(Exception){MessageBox.Show("无法启动。请确认当前 Windows 账户有权使用本地应用数据目录，且已安装 WebView2。","ModDeck");}
    }
    void Lock(string reason="已手动锁定"){
        if(ending)return;
        repairing?.Cancel();
        concealed=true;
        web.Visibility=Visibility.Hidden;
        web.IsEnabled=false;
        foreach(var gate in OwnedWindows.OfType<Gate>().ToArray())gate.Close();
        curtain.Reset(reason);
        Send(new{eventName="privacyLocked"});
    }
    async void Unlock(object sender,RoutedEventArgs args){
        if(ending||!concealed||!curtain.Go.IsEnabled)return;
        curtain.Go.IsEnabled=false;
        var password=Gate.Read(curtain.Entry);
        try{
            storage.VerifyPassword(password);
            concealed=false;lastActivity=Environment.TickCount64;
            curtain.Visibility=Visibility.Collapsed;
            web.IsEnabled=true;web.Visibility=Visibility.Visible;web.Focus();
            Send(new{eventName="privacyUnlocked"});
        }catch{
            curtain.Error.Text="口令或账户校验失败，请重新输入。";
            await Task.Delay(1800);
            if(!ending)curtain.Entry.Focus();
        }finally{Array.Clear(password);curtain.Go.IsEnabled=true;}
    }
    void SessionChanged(object sender,SessionSwitchEventArgs e){
        if(e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)
            Dispatcher.BeginInvoke(()=>Lock("Windows 会话已锁定或断开"));
    }
    public App(Storage store,Func<Library>? librarySource=null,Action<string>? testLaunch=null){
        this.librarySource=librarySource;
        this.testLaunch=testLaunch;
        Title="ModDeck  ·  游戏模组管理器";
        storage=store;installer=new(storage);workshop=new(storage);
        Background=new SolidColorBrush(Color.FromRgb(15,16,21));
        Width=Math.Min(1420,SystemParameters.WorkArea.Width*.93);
        Height=Math.Min(935,SystemParameters.WorkArea.Height*.93);
        MinHeight=590;MinWidth=930;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(6)});
        MaxHeight=SystemParameters.WorkArea.Height;
        MaxWidth=SystemParameters.WorkArea.Width;
        SourceInitialized+=(_,_)=>Gate.Protect(this);
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        timer.Tick+=(_,_)=>{
            if(!ending&&!concealed&&storage.Data.Prefs.ShouldLock(Environment.TickCount64-lastActivity))Lock("已闲置 "+storage.Data.Prefs.IdleMinutes+" 分钟");
        };
        timer.Start();
        SystemEvents.SessionSwitch+=SessionChanged;
        web.DefaultBackgroundColor=System.Drawing.Color.FromArgb(255,15,16,21);
        curtain.Go.Click+=Unlock;
        curtain.Exit.Click+=(_,_)=>Close();
        curtain.Minimize.Click+=(_,_)=>WindowState=WindowState.Minimized;
        Content=new System.Windows.Controls.Grid{Children={web,curtain}};
        Loaded+=async(_,_)=>{
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(storage.Home,"web"));
                var options=env.CreateCoreWebView2ControllerOptions();
                options.IsInPrivateModeEnabled=true;
                await web.EnsureCoreWebView2Async(env,options);
                var core=web.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.AddWebResourceRequestedFilter(Host+"*",CoreWebView2WebResourceContext.All);
                core.NewWindowRequested+=(_,args)=>args.Handled=true;
                core.NavigationStarting+=(_,args)=>args.Cancel=!args.Uri.StartsWith(Host,StringComparison.Ordinal);
                core.AddWebResourceRequestedFilter("https://art.moddeck.local/*",CoreWebView2WebResourceContext.Image);
                core.WebResourceRequested+=(_,args)=>{
                    var route=new Uri(args.Request.Uri).AbsolutePath.TrimStart('/');
                    if(args.Request.Uri.StartsWith(Host,StringComparison.Ordinal)){
                        var stream=typeof(App).Assembly.GetManifestResourceStream("ModDeck.ui."+route);
                        var mime=Path.GetExtension(route) switch{".html"=>"text/html; charset=utf-8",".css"=>"text/css",".js"=>"text/javascript; charset=utf-8",".svg"=>"image/svg+xml",_=>"text/plain"};
                        args.Response=stream==null?env.CreateWebResourceResponse(null,404,"Missing",""):env.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+mime+"\r\nCache-Control: no-store");
                    }else if(steam.Art.TryGetValue(route,out var f)&&File.Exists(f))
                        args.Response=env.CreateWebResourceResponse(new MemoryStream(File.ReadAllBytes(f)),200,"OK","Content-Type: image/jpeg");
                    else args.Response=env.CreateWebResourceResponse(null,404,"Missing","");
                };
                core.WebMessageReceived+=Receive;
                library=ScanLibrary();
                web.Source=new Uri(Host+"index.html");
            }catch(Exception){if(!ending)MessageBox.Show("启动失败，请检查 WebView2 运行时。","ModDeck");Close();}
        };
        Closing+=(_,e)=>{if(busy){
            e.Cancel=true;download?.Cancel();repairing?.Cancel();
            const string message="正在完成当前操作，请稍后关闭。";
            if(concealed)curtain.Error.Text=message;else Send(new {eventName="notice",message});
        }};
        Closed+=(_,_)=>{ending=true;curtain.Entry.Clear();asking?.Cancel();writing?.Cancel();searching?.Cancel();SystemEvents.SessionSwitch-=SessionChanged;timer.Stop();web.Dispose();};
    }
    void Send(object response){if(!ending)web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(response,Storage.Json));}
    void Launch(string target){
        if(ending)return;
        if(testLaunch!=null){testLaunch(target);return;}
        Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
    }
    Library ScanLibrary()=>librarySource?.Invoke()??steam.Scan(storage.Data.Prefs.Libraries,personal:storage.Data.Prefs.Personal);
    object StateView(bool scan=false){
        if(scan)library=ScanLibrary();
        return new{library,packs=storage.Data.Packs,resume=storage.Data.Browser?.View(),
            inventory=ModInventory.Collect(library.Games,storage.Data.Packs),sharedInventories=sharedInventories.ToArray(),
            tasks=storage.Data.Tasks,history=storage.Data.History,preferences=storage.Data.Preferences,
            loadouts=storage.Data.Loadouts,undoGames=storage.Data.LastSwitch.Keys,prefs=storage.Data.Prefs.View(),catalog=Catalog.Offers,home=storage.Home,downloads=storage.Downloads,
            autoInbox=storage.AutomaticInbox,manualInbox=storage.Data.Prefs.ManualInbox};
    }
    async void Receive(object? sender,CoreWebView2WebMessageReceivedEventArgs ev){
        if(ending||!ev.Source.StartsWith(Host,StringComparison.Ordinal))return;
        int id=0;bool locked=false;
        try{
            var msg=JsonSerializer.Deserialize<JsonElement>(ev.WebMessageAsJson);
            id=msg.GetProperty("id").GetInt32();
            string action=msg.GetProperty("action").GetString()!;
            if(concealed){
                if(action is "ready" or "activity")return;
                throw new InvalidOperationException("应用已锁定，请解锁后继续。");
            }
            if(action is not ("pollInbox" or "recentDownloads"))lastActivity=Environment.TickCount64;
            switch(action){
                case "min":WindowState=WindowState.Minimized;return;
                case "max":WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;return;
                case "close":Close();return;
                case "drag":ReleaseCapture();SendMessage(new WindowInteropHelper(this).Handle,0xA1,2,0);return;
                case "cancel":download?.Cancel();return;
                case "stopWriting":writing?.Cancel();return;
                case "stopChat":asking?.Cancel();return;
                case "stopAgent":repairing?.Cancel();return;
                case "lock":Lock();return;
                case "ready":case "activity":return;
            }
            bool changing=action is not ("search" or "resolve" or "open" or "show" or "state" or "checkKey" or "testAI" or "play" or "writeMod" or "chat" or "clearChat");
            if(changing&&busy)throw new Exception("请先等待上一项操作完成。");
            if(changing)busy=locked=true;
            var r=await Handle(action,msg);
            Send(new{id,result=r});
        }catch(Exception e){Send(new{id,error=e is OperationCanceledException?"已取消或请求超时，请检查网络后重试。":e.Message});}
        finally { if(locked){busy=false;if(ending)Close();} }
    }

    async Task<object?> Handle(string action,JsonElement msg){
        var data=storage.Data;var prefs=data.Prefs;
        string S(string k)=>msg.TryGetProperty(k,out var v)?v.ToString():"";
        int N(string k)=>int.Parse(S(k));
        string[] Ids(string name)=>msg.TryGetProperty(name,out var a)?a.EnumerateArray().Select(x=>x.ToString()).Distinct().ToArray():[];
        List<Pack> Selected()=>msg.GetProperty("keys").EnumerateArray().Select(x=>storage.Get(x.ToString())).Distinct().ToList();
        Game GameOf(string id)=>library.Games.SingleOrDefault(x=>x.Id==id)??throw new Exception("未检测到游戏，请重新扫描。");
        Game G()=>GameOf(S("game"));
        string InventoryFor(Game? g)=>ModInventory.Describe(ModInventory.Collect(g==null?library.Games:[g],data.Packs));
        Pack P()=>storage.Get(S("key"));
        switch(action){
            case "state":return StateView();
            case "track":{
                var journey=storage.Track(G(),N("mod"),S("main"),Ids("keys"),S("phase"));
                return new{journey,state=StateView()};
            }
            case "resumeTask":{
                library=ScanLibrary();
                var g=G();var key=S("key");
                var journey=await Task.Run(()=>storage.Resume(g,key));
                return new{journey,state=StateView()};
            }
            case "forgetTask":storage.ForgetTask(S("key"));return StateView();
            case "clearHistory":{
                var before=data.History;
                data.History=before.Where(x=>S("game")!=""&&x.Game!=S("game")).ToList();
                try{storage.Save();}catch{data.History=before;throw;}
                return StateView();
            }
            case "remember":storage.Remember(G(),S("note"),N("reserve"),S("share")=="True");return StateView();
            case "usage":{
                var g=G();var p=P();
                return await Task.Run(()=>installer.Usage(g,p));
            }
            case "explainUsage":{
                var g=G();var p=P();string approved=S("material");
                using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(90));
                repairing=cts;
                try{
                    var guide=await Task.Run(()=>installer.Usage(g,p),cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    return await Nexus.ExplainUsage(guide,approved,prefs,cts.Token);
                }finally{repairing=null;}
            }
            case "refreshUsage":{
                var g=G();var p=P();var old=p.AuthorUsage;
                using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(28));
                p.AuthorUsage=await Nexus.FetchUsage(g,p,prefs.Rating,cts.Token);
                try{storage.Save();}catch{p.AuthorUsage=old;throw;}
                return StateView();
            }
            case "previewVersion":{
                library=ScanLibrary();
                var g=G();var old=P();var next=storage.Get(S("next"));
                return await Task.Run(()=>installer.PreviewVersion(g,old,next));
            }
            case "applyVersion":{
                library=ScanLibrary();var g=G();
                await Task.Run(()=>installer.ApplyVersion(g,S("ticket"),S("reviewed")=="True",S("trusted")=="True"));
                return StateView(true);
            }
            case "undoInstall":{
                library=ScanLibrary();var g=G();
                await Task.Run(()=>installer.UndoInstall(g,S("key")));
                return StateView(true);
            }
            case "idleLock":{
                var minutes=N("minutes");
                if(!Preferences.IsIdleSetting(minutes))throw new InvalidDataException("请选择有效的闲置时间。");
                var old=prefs.IdleMinutes;prefs.IdleMinutes=minutes;
                try{storage.Save();}catch{prefs.IdleMinutes=old;throw;}
                return minutes;
            }
            case "clearChat":chats.Remove(S("game"));sharedInventories.Remove(S("game"));return null;
            case "chatInventory":{
                string id=S("game");
                var g=id=="general"?null:G();
                string body=InventoryFor(g);
                string target=prefs.Provider+" · "+prefs.ActiveModel()+(prefs.Provider=="custom"?" · "+prefs.Endpoint:"");
                if(S("mode")=="preview")return new{body,target};
                if(asking!=null)throw new InvalidOperationException("请先等当前回复完成。");
                if(S("mode")=="allow"){
                    if(prefs.ActiveModel()==""||S("target")!=target||S("body")!=body)
                        throw new InvalidOperationException("清单或模型已变化，请重新查看。");
                    sharedInventories.Add(id);
                }else if(S("mode")=="stop"){
                    sharedInventories.Remove(id);
                    if(chats.TryGetValue(id,out var previous))previous.ForgetInventory();
                }else throw new InvalidOperationException("未知清单操作。");
                return sharedInventories.ToArray();
            }
            case "chat":{
                var id=S("game");
                var g=id=="general"?null:G();
                if(asking!=null)throw new InvalidOperationException("请先等当前对话完成，或停止回复。");
                bool share=sharedInventories.Contains(id);
                if(share!=(S("inventory")=="True"))throw new InvalidOperationException("清单授权已变化，请重新打开对话。");
                if(share&&busy)throw new InvalidOperationException("正在更新本机记录，请完成后重试。");
                string inventory=share?InventoryFor(g):"";
                if(share&&g==null&&library.Games.FirstOrDefault(x=>!x.Tool&&x.Id==S("inventoryFocus")) is Game focus)
                    inventory+="\n用户刚才在本机查看了这款游戏的清单 "+JsonSerializer.Serialize(Installer.Redact(focus.Rule.Title,90));
                InstallReport? report=null;
                if(S("ticket")!=""){
                    if(busy||g==null)throw new InvalidOperationException("请等当前预览完成。");
                    report=installer.Report(g,S("ticket"),S("notes")=="True",S("includeInstalled")=="True");
                    if(S("report")!=report.Body)throw new InvalidOperationException("本地诊断已变化，请重新核对。");
                }
                if(!chats.TryGetValue(id,out var chat))chats[id]=chat=new Finder();
                using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(4));
                asking=cts;
                var connection=new Preferences{Provider=prefs.Provider,Model=prefs.Model,ModelKey=prefs.ModelKey,Endpoint=prefs.Endpoint,Rating=prefs.Rating,
                    DeepSeekKey=prefs.DeepSeekKey,DeepSeekModel=prefs.DeepSeekModel,OpenAIKey=prefs.OpenAIKey,OpenAIModel=prefs.OpenAIModel};
                try{
                    var preference=g!=null&&data.Preferences.GetValueOrDefault(g.Id) is {Share:true} memory?memory.Note:"";
                    var reply=await chat.Ask(g,connection,S("text"),N("selected"),cts.Token,
                        message=>Send(new{eventName="chatProgress",game=id,message}),
                        selectedDomain:S("domain"),allowSearch:S("search")=="True",
                        partial:text=>Send(new{eventName="chatText",game=id,text}),diagnosis:report?.Body??"",
                        prepareInstall:report==null&&S("prepareInstall")=="True",preference:preference,inventory:inventory,
                        reportInventory:report!=null&&S("includeInstalled")=="True");
                    if(report==null||reply.Plan<1||reply.Plan>report.Plans.Length)return reply with{Plan=0};
                    return reply;
                }
                finally{asking=null;}
            }
            case "simulator":{
                string Source(string file){
                    using var reader=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("ModDeck.ui."+file)!);
                    return reader.ReadToEnd();
                }
                return string.Join("\n;\n",Source("luaparse.js"),Source("vm.js"),Source("trial-worker.js"));
            }
            case "studio":case "writeMod":{
                var op=S("op");var id=S("project");
                if((action=="writeMod")!=(op is "ask" or "guide"))throw new Exception("操作类型不正确。");
                Project? project=op switch {
                    "new"=>workshop.Create(G(),S("name"),S("guided")=="True"),
                    "example"=>workshop.Example(G(),S("kind")),
                    _=>id!=""?workshop.Get(id):workshop.List().FirstOrDefault()
                };
                if(project!=null&&op is not ("new" or "example" or "load")){
                    if(project.Revision!=N("revision"))throw new Exception("项目已有更新。请重新载入再修改。");
                    switch(op){
                        case "edit":workshop.Edit(project,msg.GetProperty("files").Deserialize<List<ProjectFile>>(Storage.Json)!);break;
                        case "undo":workshop.Undo(project);break;
                        case "restore":workshop.Restore(project,N("target"));break;
                        case "trim":workshop.Trim(project);break;
                        case "rename":workshop.Rename(project,S("name"));break;
                        case "rehearse":await workshop.Rehearse(project,msg.GetProperty("runtime").Deserialize<TrialReport>(Storage.Json)!);break;
                        case "discard":workshop.Discard(project);break;
                        case "clearHistory":workshop.ClearHistory(project);break;
                        case "apply":workshop.Apply(project,msg.GetProperty("names").Deserialize<List<string>>()!);break;
                        case "ask":case "guide":{
                            if(action!="writeMod"||writing!=null)throw new Exception("模型正在回复。");
                            using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(4));
                            writing=cts;
                            try{
                                if(op=="ask")await workshop.Ask(project,S("prompt"),cts.Token);
                                else{
                                    var connection=new Preferences{Provider=prefs.Provider,Model=prefs.Model,ModelKey=prefs.ModelKey,Endpoint=prefs.Endpoint,Rating=prefs.Rating,
                                        DeepSeekKey=prefs.DeepSeekKey,DeepSeekModel=prefs.DeepSeekModel,OpenAIKey=prefs.OpenAIKey,OpenAIModel=prefs.OpenAIModel};
                                    await workshop.Guide(project,GameOf(project.Game),connection,S("prompt"),S("research")=="True",S("repair")=="True",cts.Token,
                                        message=>Send(new{eventName="creatorProgress",message}));
                                }
                            }finally{writing=null;}
                            break;
                        }
                        case "export":{
                            string zip=workshop.Export(project,false);
                            Launch(Path.GetDirectoryName(zip)!);
                            return Path.GetFileName(zip);
                        }
                        case "pack":{
                            if(project.Proposed.Count>0)throw new InvalidOperationException("请先处理候选版本。");
                            if(project.Current.Report?.State=="failed")throw new Exception("最近一次试跑失败，请先修复并重新测试。");
                            var g=GameOf(project.Game);
                            var archive=workshop.Export(project,true);
                            try{
                                var pack=storage.Import(g,archive);
                                if(pack.Source=="本地导入"){
                                    pack.Name=project.Name;pack.Source="创作工作台";pack.Version="r"+project.Head;
                                    pack.ProjectId=project.Id;
                                    if(project.Game=="413150")pack.Requires=[new(1915,"Content Patcher","请核实版本并通过 SMAPI 启动。",false)];
                                    storage.Save();
                                }
                                return new{state=StateView(),key=pack.Key};
                            }finally{File.Delete(archive);}
                        }
                    }
                }
                return new{project,bytes=workshop.Bytes,projects=workshop.List().OrderByDescending(x=>x.Edited).Select(x=>new{x.Id,x.Name,x.Game,x.Edited})};
            }
            case "password":return new Gate(storage.ConfigHome,storage){Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog()==true;
            case "clearTemp":return await Task.Run(()=>storage.ClearTemporary());
            case "scan":return StateView(true);
            case "saveLoadout":installer.SaveLoadout(G(),S("name"),Ids("enabled"));return StateView();
            case "deleteLoadout":installer.DeleteLoadout(G(),S("preset"));return StateView();
            case "health":{
                library=ScanLibrary();
                var game=G();
                var rows=await Task.Run(()=>installer.Health(game));
                return new{rows,state=StateView()};
            }
            case "previewSwitch":{
                library=ScanLibrary();
                var game=G();string preset=S("preset");
                return await Task.Run(()=>installer.PreviewSwitch(game,preset));
            }
            case "applySwitch":{
                library=ScanLibrary();
                var game=G();
                await Task.Run(()=>installer.ApplySwitch(game,S("ticket"),S("reviewed")=="True",S("trusted")=="True"));
                return StateView(true);
            }
            case "pickGame":{
                var picker=new OpenFolderDialog{Title="选择单个游戏的安装目录（含游戏主程序）"};
                pickedRoot=null;
                if(picker.ShowDialog(this)!=true)return null;
                var path=picker.FolderName;
                if(library.Games.Any(g=>g.Root.Equals(path,StringComparison.OrdinalIgnoreCase)))throw new Exception("此游戏已在游戏库中。");
                var id=Steam.Identify(path);
                pickedRoot=path;
                return new{path,name=Path.GetFileName(path),match=id==""?"":Catalog.For(id,"").Title};
            }
            case "addGame":{
                var entry=Steam.MakeGame(pickedRoot??throw new Exception("请先选择游戏目录。"),S("name"),S("matched")=="True");
                if(library.Games.Any(g=>g.Id==entry.Id||g.Root.Equals(entry.Root,StringComparison.OrdinalIgnoreCase))||
                   prefs.Personal.Any(p=>p.Id==entry.Id||p.Root.Equals(entry.Root,StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("游戏或路径已在库中。可以取消匹配，以只读目录形式添加另一版本。");
                prefs.Personal.Add(entry);storage.Save();pickedRoot=null;
                return new{state=StateView(true),id=entry.Id};
            }
            case "forget":{
                bool folder=S("kind")=="library";
                var path=folder?prefs.Libraries.Single(x=>x==S("value")):prefs.Personal.Single(x=>x.Id==S("value")).Root;
                if(data.Packs.Any(x=>x.Installed&&(x.Root.Equals(path,StringComparison.OrdinalIgnoreCase)||
                    folder&&x.Root.StartsWith(Path.TrimEndingDirectorySeparator(path)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))))
                    throw new Exception("此目录还有由 ModDeck 管理的安装。请先卸载这些模组，以保留恢复能力。");
                if(folder)prefs.Libraries.Remove(path);
                else{prefs.Personal.RemoveAll(x=>x.Id==S("value"));prefs.Favorites.Remove(S("value"));chats.Remove(S("value"));sharedInventories.Remove(S("value"));}
                storage.Save();return StateView(true);
            }
            case "favorite":
                if(!prefs.Favorites.Remove(G().Id))prefs.Favorites.Add(G().Id);
                storage.Save();return StateView();
            case "directory":{
                var inbox=S("type")=="inbox";var downloads=S("type")=="downloads";
                var picker=new OpenFolderDialog{Title=downloads?"选择 ModDeck 下载目录":inbox?"选择浏览器下载目录":"选择含 steamapps 的 Steam 库目录"};
                if(picker.ShowDialog(this)==true){
                    if(downloads)storage.ChooseDownloads(picker.FolderName);
                    else if(inbox){prefs.Inbox=picker.FolderName;prefs.ManualInbox=true;}
                    else{
                        var path=Steam.LibraryRoot(picker.FolderName);
                        if(!library.Roots.Contains(path,StringComparer.OrdinalIgnoreCase)&&!prefs.Libraries.Contains(path,StringComparer.OrdinalIgnoreCase))prefs.Libraries.Add(path);
                    }
                    storage.Save();
                }
                return StateView(true);
            }case "settings":
                if(asking!=null)throw new InvalidOperationException("请在本轮回复结束后保存连接设置。");
                foreach(var id in sharedInventories)if(chats.TryGetValue(id,out var oldChat))oldChat.ForgetInventory();
                sharedInventories.Clear();
                prefs.Provider=S("provider") switch{"openai"=>"openai","deepseek"=>"deepseek","custom"=>"custom",_=>"local"};
                prefs.OpenAIModel=S("openAIModel").Trim();
                prefs.DeepSeekModel=S("deepSeekModel").Trim();
                if(S("openAIKey").Trim()!="")prefs.OpenAIKey=Preferences.Lock(S("openAIKey").Trim());
                if(S("deepSeekKey").Trim()!="")prefs.DeepSeekKey=Preferences.Lock(S("deepSeekKey").Trim());
                if(S("clear")=="openai")prefs.OpenAIKey="";
                if(S("clear")=="deepseek")prefs.DeepSeekKey="";
                string url=S("endpoint").Trim().TrimEnd('/');
                if(url!=prefs.Endpoint)prefs.ModelKey="";
                prefs.Endpoint=url;prefs.Model=S("model").Trim();
                if(S("nexus")!="")prefs.Token=Preferences.Lock(S("nexus").Trim());
                if(S("aiKey")!="")prefs.ModelKey=Preferences.Lock(S("aiKey").Trim());
                if(S("clear")=="nexus")prefs.Token="";
                if(S("clear")=="ai")prefs.ModelKey="";
                storage.Save();return StateView();
            case "checkKey":return await Nexus.Validate(prefs.Token);
            case "testAI":{
                string result=await Nexus.Complete(prefs,"Reply with OK only.","Connection test",CancellationToken.None);
                if(string.IsNullOrWhiteSpace(result))throw new Exception("模型未返回内容，请检查配置。");
                return prefs.ActiveModel();
            }
            case "rating":{
                var previous=prefs.Rating;
                prefs.Rating=Nexus.RatingValue(S("rating"));
                try{storage.Save();}catch{prefs.Rating=previous;throw;}
                return prefs.Rating;
            }
            case "search":{
                searching?.Cancel();
                using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(40));
                searching=cancel;
                var opts=new SearchOptions(int.TryParse(S("page"),out var page)?page:1,S("scope"),S("order"),prefs.Rating);
                try{return await Nexus.Browse(G(),S("text"),opts,cancel.Token);}
                finally{if(searching==cancel)searching=null;}
            }
            case "resolve":{
                var plan=await Nexus.Resolve(G(),N("mod"),prefs.Rating!="standard");
                if(S("include")!="")plan=Nexus.Include(plans[S("include")],plan,N("mod"));
                if(plans.Count>50)plans.Clear();
                var ticket=Guid.NewGuid().ToString("N");plans[ticket]=plan;
                return new{plan,ticket};
            }
            case "queue":{
                var plan=plans[S("ticket")];
                var selected=new List<(Node node,NexusFile file)>();
                foreach(var value in msg.GetProperty("files").EnumerateArray()){
                    var file=value.GetInt32();
                    var node=plan.Nodes.Single(n=>n.Files.Any(f=>f.FileId==file));
                    selected.Add((node,node.Files.Single(f=>f.FileId==file)));
                }
                var index=await Nexus.Index(GameOf(plan.Game),selected);
                foreach(var (node,file) in selected)storage.Queue(GameOf(plan.Game),node,file,index.GetValueOrDefault(file.FileId));
                return StateView();
            }
            case "offer":{
                var offer=Catalog.Offers[N("index")];GameOf(offer.Game);
                if(offer.GitId=="")throw new Exception("请访问原页。");
                var pack=data.Packs.FirstOrDefault(p=>p.Source=="GitHub"&&p.Filename==offer.Filename);
                if(pack==null){
                    pack=new Pack{Game=offer.Game,Source="GitHub",Filename=offer.Filename,Name=offer.Name};
                    data.Packs.Add(pack);storage.Save();
                }
                return StateView();
            }
            case "direct":{
                var game=G();var job=S("key")==""?null:P();
                var target=DownloadTarget.Parse(game,S("url"),job);
                if(target.Mod!=0||target.IsFile)storage.CheckSpace(game.Id,storage.Downloads,job?.Size??0);
                if(!target.IsFile){
                    if(target.Mod==0){Launch(target.Address.AbsoluteUri);return new{external=true,ticket=""};}
                    var match=storage.BeginBrowser(game,target.Mod,job,Ids("remaining"),Ids("received"),Ids("install"),S("only")=="True");
                    try{Launch(target.Address.AbsoluteUri);}catch{storage.ForgetBrowser(match.Ticket);throw;}
                    ActivateMatch(match);
                    return new{external=true,ticket=match.Ticket,resume=match.View()};
                }
                string temp=storage.Incoming();
                using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(40));
                download=cts;
                try{
                    string name=await DownloadTarget.Fetch(game,target.Address,temp,(got,total)=>Send(new{eventName="progress",got,total}),cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    var pack=await Task.Run(()=>storage.AcceptDownload(game,temp,name,job),cts.Token);
                    return new{state=StateView(),key=pack.Key};
                }finally{
                    download=null;
                    try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }
            case "fetch":{
                var pack=P();
                var offer=pack.Source=="GitHub"?Catalog.Offers.First(o=>o.Filename==pack.Filename):null;
                using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(10));
                download=cts;
                try{await storage.Fetch(pack,offer,(got,total)=>Send(new{eventName="progress",got,total}),cts.Token);}
                catch(BrowserAuthorizationRequired)when(S("allowBrowser")=="True"&&!cts.Token.IsCancellationRequested){
                    return new{browserRequired=true};
                }
                finally{download=null;}
                return StateView();
            }
            case "resumeMatch":{
                var task=data.Browser;
                if(task==null||task.Ticket!=S("key"))throw new InvalidOperationException("任务已结束，请查看下载清单。");
                storage.CheckBrowser(task,GameOf(task.Game),DateTime.UtcNow);
                ActivateMatch(task);
                return task.View();
            }
            case "stopMatch":{
                storage.ForgetBrowser(S("key"));
                if(S("key")==browserTicket)browserTicket="";
                return StateView();
            }
            case "pollInbox":{
                var task=data.Browser;
                var requested=Ids("keys");
                var receivedKeys=new Dictionary<string,string>();
                if(task==null||browserTicket!=task.Ticket||!requested.Contains(browserTicket)||
                   DateTime.UtcNow>=matchUntil||task.Expired(DateTime.UtcNow))
                    return new{count=0,done=requested,receivedKeys,state=StateView()};
                var game=GameOf(task.Game);
                var job=storage.CheckBrowser(task,game,DateTime.UtcNow);
                var received=job?.Cached==true?job:await Task.Run(()=>storage.ReceiveExternal(game,task.Mod,task.Started,job));
                if(received==null)return new{count=0,done=Array.Empty<string>(),receivedKeys,state=(object?)null};
                receivedKeys[task.Ticket]=received.Key;
                storage.ForgetBrowser(task.Ticket);browserTicket="";
                return new{count=1,done=requested,receivedKeys,state=StateView()};
            }
            case "autoInbox":{
                prefs.ManualInbox=false;
                if(librarySource==null)storage.BrowserFolder=BrowserFolders.Default();
                storage.Save();return StateView();
            }
            case "recentDownloads":return await Task.Run(()=>storage.RecentDownloads(DateTime.UtcNow));
            case "takeRecent":{
                var game=G();string ticket=S("ticket"),job=S("job");
                var pack=await Task.Run(()=>storage.TakeRecent(game,ticket,job));
                if(data.Browser?.Ticket==job){storage.ForgetBrowser(job);browserTicket="";}
                return new{key=pack.Key,state=StateView()};
            }
            case "inbox":{
                var selected=data.Packs.ToList();
                int count=await Task.Run(()=>{
                    var candidates=storage.InboxFiles().ToArray();
                    int n=0;
                    foreach(var p in selected.Where(p=>p.Mod!=0&&!p.Cached&&library.Games.Any(g=>p.Game==g.Id))){
                        var found=candidates.Where(f=>f.Length==p.Size&&DownloadTarget.MatchesMod(f.Name,p.Mod)&&f.Extension.Equals(Path.GetExtension(p.Filename),StringComparison.OrdinalIgnoreCase)).ToArray();
                        if(found.Length!=1||data.Packs.Count(x=>x.Size==p.Size&&x.Mod==p.Mod)>1)continue;
                        storage.Import(GameOf(p.Game),found[0].FullName,p);n++;
                    }return n;
                });
                return new{count,state=StateView()};
            }
            case "import":{
                var picker=new OpenFileDialog{Title="选择可信来源的模组文件",Filter="模组文件|*.zip;*.rar;*.7z;*.lua;*.archive;*.lang",Multiselect=S("key")==""};
                if(Directory.Exists(storage.Downloads))picker.InitialDirectory=storage.Downloads;
                else if(Directory.Exists(prefs.Inbox))picker.InitialDirectory=prefs.Inbox;
                if(picker.ShowDialog(this)==true){
                    var g=G();var target=S("key")==""?null:P();
                    await Task.Run(()=>{foreach(var f in picker.FileNames)storage.Import(g,f,target);});
                    return StateView();
                }return null;
            }
            case "diagnose":return installer.Report(G(),S("ticket"),S("notes")=="True",S("includeInstalled")=="True");
            case "installAgent":{
                var game=G();
                string ticket=S("ticket"),report=S("report"),question=S("question");
                bool notes=S("notes")=="True";
                bool includeInstalled=S("includeInstalled")=="True";
                using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(4));
                var progress=new Progress<string>(message=>Send(new{eventName="agentProgress",message}));
                repairing=cts;
                try{
                    return await Task.Run(()=>installer.RunAgent(game,ticket,notes,report,question,prefs,cts.Token,
                        ((IProgress<string>)progress).Report,includeInstalled:includeInstalled));
                }finally{repairing=null;}
            }
            case "recheck":{
                library=ScanLibrary();
                var game=G();var token=S("ticket");int number=N("plan");
                return await Task.Run(()=>installer.Recheck(game,token,number));
            }
            case "preview":{
                library=ScanLibrary();
                var game=G();var packs=Selected();return await Task.Run(()=>installer.PreviewAll(game,packs));
            }
            case "quickPreview":{
                var before=G();
                library=ScanLibrary();
                var game=G();var packs=Selected();
                if(before.Root!=game.Root||before.Build!=game.Build)throw new Exception("游戏目录或版本刚刚发生变化，请重新扫描再安装。");
                return await Task.Run(()=>installer.PrepareQuick(game,packs));
            }
            case "change":{
                library=ScanLibrary();
                var g=G();var packs=Selected();
                if(S("op")=="quick")
                    await Task.Run(()=>installer.CommitQuick(g,packs,S("ticket")));
                else if(S("op")=="install")
                    await Task.Run(()=>installer.Commit(g,packs,S("ticket"),S("reviewed")=="True",S("trusted")=="True"));
                else await Task.Run(()=>installer.Change(g,packs,S("op")));
                return StateView(true);
            }
            case "remove":{
                var item=P();
                if(data.Browser?.Ticket==item.Key)storage.ForgetBrowser(item.Key);
                storage.Remove(item);return StateView();
            }
            case "show":{
                var folder=S("type") switch{"home"=>storage.Home,"cache"=>P().DownloadFolder!=""?P().DownloadFolder:storage.Folder(P()),"downloads"=>Directory.CreateDirectory(storage.Downloads).FullName,"inbox"=>prefs.Inbox,_=>G().Root};
                if(!Directory.Exists(folder))throw new Exception("尚未找到目录。");
                Launch(folder);return null;
            }
            case "play":if(G().Manual)throw new Exception("手动添加的游戏请通过原启动器运行。");Launch("steam://rungameid/"+G().Id);return null;
            case "open":{
                var link=S("url");
                if(!Uri.TryCreate(link,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo!=""||
                    uri.Host is not ("www.nexusmods.com" or "nexusmods.com" or "store.steampowered.com" or "steamcommunity.com" or "github.com" or "probablystolenguide.com" or "smapi.io" or "stardewvalleywiki.com" or "wiki.redmodding.org" or "help.nexusmods.com" or "cursey.github.io"))
                    throw new Exception("请从模组作者页核对这个站外地址。");
                Launch(uri.AbsoluteUri);return null;
            }
            default:throw new Exception("未知操作。");
        }
    }
}
