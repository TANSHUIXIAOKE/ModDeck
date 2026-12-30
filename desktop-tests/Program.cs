using ModDeck;
using System.Windows;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Wpf;
class Verify
{
 [STAThread] static int Main(){
   var home=Path.Combine(Path.GetTempPath(),"CreatorTest-"+Guid.NewGuid().ToString("N"));
   Vault.Restrict(home);
   try{
    using var key=new Vault("local-test",Path.Combine(home,"private.mdk"));
    var store=new Storage(home,key);
    var dir=Directory.CreateDirectory(Path.Combine(home,"fiction")).FullName;
    var rule=Catalog.For(Catalog.DD,"");
    File.WriteAllText(Path.Combine(dir,"dinput8.dll"),"fixture");
    var farm=Catalog.For("413150","");
    var target=new Game(Catalog.DD,"fixture",dir,"test",0,0,false,false,rule,true,"","","",[],true);
    var lang=target with{Id=Catalog.Dawn,Rule=Catalog.For(Catalog.Dawn,"")};
    var library=new Library([],[target,target with{Id="413150",Rule=farm,Ready=false},lang],[]);
    var simplePath=Path.Combine(home,"hello.lang");
    File.WriteAllText(simplePath,"one click");
    store.Import(lang,simplePath);
    var multi=Path.Combine(home,"multiple.zip");
    using(var zip=System.IO.Compression.ZipFile.Open(multi,System.IO.Compression.ZipArchiveMode.Create)){
      foreach(var item in new[]{"A","B"}){
        using var entry=new StreamWriter(zip.CreateEntry("Options/"+item+"/branch.lang").Open());
        entry.Write(item);
      }
    }
    store.Import(lang,multi);
    using var socket=new TcpListener(IPAddress.Loopback,0);socket.Start();
    store.Data.Prefs=new Preferences{Provider="custom",Endpoint="http://127.0.0.1:"+((IPEndPoint)socket.LocalEndpoint).Port+"/v1",Model="test"};
    int calls=0;
    var server=Task.Run(async()=>{
     while(true){
      using var client=await socket.AcceptTcpClientAsync();
      var io=client.GetStream();
      var raw=new byte[120000];int len=0;
      while(len<raw.Length){
       var n=await io.ReadAsync(raw.AsMemory(len));if(n==0)break;
       len+=n;var req=Encoding.UTF8.GetString(raw,0,len);
       if(req.Contains("Transfer-Encoding: chunked",StringComparison.OrdinalIgnoreCase)?req.EndsWith("\r\n0\r\n\r\n"):req.EndsWith("]}"))break;
      }
      calls++;
      var content=JsonSerializer.Serialize(new {name="休息一下",reply="显示提醒，可在面板验证。",summary="显示新文字",verify="看看有没有 Hello",steps=new[]{new{expect="Hello"}},changes=new[]{new{path="reframework/autorun/Test.lua",text=calls==1?"re.on_draw_ui(function() imgui.text('Wrong') end)":"re.on_draw_ui(function() imgui.text('Hello') end)"}}});
      if(calls>2)content=JsonSerializer.Serialize(new{decision="trial",summary="安装说明要求将 Compass.lua 放进 autorun。保留脚本，去掉发行包外层目录，宣传图留在压缩包中。",plan=0,add=Array.Empty<int>(),edits=new[]{new{package=1,strip=calls==3?0:1,skip=new[]{2}}}});
      if(calls==5)content="请按 F8 打开菜单。";
      if(calls>5){
        var request=Encoding.UTF8.GetString(raw,0,len);
        Console.WriteLine("Local chat fixture "+calls+" bytes="+len+" scoped="+request.Contains("Puzzle library"));
        content=request.Contains("Puzzle library")&&!request.Contains("REFramework")&&!request.Contains("Compass")?"已收到本游戏清单":"无清单";
      }
      var payload=JsonSerializer.Serialize(new{choices=new[]{new{message=new{content}}}});
      var response=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: "+Encoding.UTF8.GetByteCount(payload)+"\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"+payload);
      await io.WriteAsync(response);
     }
    });
    var desktop=new Application();
    var launches=new List<string>();
    var app=new App(store,()=>library,launches.Add){Width=1140,Height=765,ShowInTaskbar=false};
    var container=(System.Windows.Controls.Grid)app.Content;
    var web=container.Children.OfType<WebView2>().Single();
    var curtain=container.Children.OfType<LockPanel>().Single();
    int result=1;
    app.ContentRendered+=async(_,_)=>{
     try{
       async Task<string> JS(string s)=>await web.ExecuteScriptAsync("(()=>{"+s+"})()");
       async Task CaptureFixture(string name){
         if(Environment.GetEnvironmentVariable("MODDECK_FIXTURES")!="1")return;
         await JS("document.querySelector('#toast')?.classList.remove('on')");
         await Task.Delay(300);
         using var image=File.Create(Path.Combine(Path.GetTempPath(),"moddeck-fixture-"+name+".png"));
         await web.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
       }
       async Task Wait(string test){
         for(int i=0;i<190;i++){
           await Task.Delay(70);
           if(web.CoreWebView2==null)continue;
           if(await JS("return !!("+test+")")=="true")return;
         }
         throw new Exception(test+" "+await JS("return [document.body.innerText.slice(-600),document.querySelector('#toast')?.textContent,project()?.candidate?.report]"));
       }
       async Task Click(string act){
         string find="document.querySelector('[data-act=\""+act+"\"]')";
         await Wait(find);
         await JS(find+".click()");
       }
       await Wait("window.document.querySelector('[data-v=studio]')&&db?.library.games[0]?.build==='test'");
       await Wait("$$('.shortcut').length===3&&$('#scroll').scrollWidth<=$('#scroll').clientWidth+1");
       await CaptureFixture("library");
       if(await JS("""
         const real=db
         try{
           db={...real,packs:[]};render()
           $('#featured [data-act=slide][data-v="1"]').click()
           return heroIndex===1&&$('.libraryActions [data-act=discover]').dataset.v===heroGames()[1].id
         }finally{db=real;heroIndex=0;render()}
       """)!="true")throw new Exception("library shortcuts did not follow the active slide");
       if(await JS("const real=db;try{db={...real,library:{...real.library,games:[]}};render();return !!document.querySelector('#view [data-act=libraryMenu]')} finally {db=real;render()}")!="true")throw new Exception("empty library should offer manual setup");
       await JS("document.querySelector('.libraryActions [data-v=ready]').click()");
       await Wait("page==='queue'&&queueTab==='ready'&&scope==='all'");
       await JS("nav('home')");
       await JS("document.querySelector('[data-v=studio]').click()");
       await Wait("$('#ideaGame')");
       await JS("$('#useResearch').click();$('#task').value='做个提醒';$('#task').dispatchEvent(new Event('input',{bubbles:true}))");
       await Click("work-make");await Wait("project()?.candidate?.report?.state==='passed'&&!writingMod");
       if(calls!=2)throw new Exception("model call count "+calls);
       Console.WriteLine("PASS desktop model draft -> isolated Lua failure -> repair -> verified package, 2 calls");
       await Wait("project().candidate.beforeRepair.note.includes('Hello')");
       await Click("work-revise");await Wait("$('#task')");await Click("work-back");
       await Click("work-diff");await Wait("dia.open&&!!$('.diff .plus')");await Click("dismiss");
       await Click("work-adopt");await Wait("project().history.length===1");
       await Click("work-pack");await Wait("dia.open&&$('#trust')&&$('[data-act=install]')");
       await Click("dismiss");
       await Click("work-editor");await Wait("$('#editor')");
       await Click("work-back");await Wait("$('.talkPane')");
       await Click("work-history");await Wait("dia.open&&$('[data-act=work-compare]')");
       await Click("work-compare");await Wait("$('[data-act=work-restore]')");
       await Click("work-restore");await Wait("!writingMod&&project().current.report?.state==='limited'&&project().files.length===1");
       Console.WriteLine("PASS file diff, accept, real installer preview with script confirmation, editor and history restore");
       await Click("work-home");await Click("work-demo");await Wait("!writingMod&&project()?.candidate?.report?.state==='passed'");
       Console.WriteLine("PASS offline timer · "+await JS("return project().candidate.report.log"));
       await Click("work-home");await Wait("$('#ideaGame')");await JS("document.querySelector('[data-v=counter]').click()");
       await Wait("!writingMod&&project().candidate?.report?.state==='passed'&&project().name==='探索计数器'");
       Console.WriteLine("PASS local counter, Add and Reset");
       app.Width=932;app.Height=602;await Task.Delay(350);
       await Wait("$('#scroll').scrollWidth<=$('#scroll').clientWidth+1 && $('.talkPane').scrollWidth<=$('.talkPane').clientWidth+1");
       await Click("work-home");await Wait("$('#ideaGame')");await JS("$('#ideaGame').value='413150';$('#ideaGame').dispatchEvent(new Event('change',{bubbles:true}))");
       await Click("work-demo");await Wait("!writingMod&&project()?.game==='413150'&&project()?.candidate?.report?.state==='passed'");
       if(Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Length!=1||Directory.EnumerateDirectories(home,"trial-*").Any())throw new Exception("unexpected writes");
       Console.WriteLine("PASS compact layout, offline dialogue pack, trial cleanup, no deployment");
       await JS("document.querySelector('[data-v=hub]').click()");
       await Wait("$('#hubGame')&&$('#hub .tabs')&&queueTab==='ready'");
       await JS("$('#hubGame').value='2054970';$('#hubGame').dispatchEvent(new Event('change',{bubbles:true}))");
       await Wait("$('#view [data-act=quickPack]')");
       await Click("quickPack");
       await Wait("dia.open&&$('#trust')&&$('dialog [data-act=install]')&&!$('#trust').checked");
       await Click("install");await Wait("$('.modalerror')");
       if(calls!=2||File.Exists(Path.Combine(dir,"reframework/autorun/Test.lua")))throw new Exception("code trust bypass");
       await Click("dismiss");
       await Click("assist");await Wait("dia.open&&$('dialog [data-act=quickHere]')");
       await Click("quickHere");await Wait("dia.open&&$('#trust')&&!$('#trust').checked");
       await Click("dismiss");
       Console.WriteLine("PASS direct local route and diagnosis shortcut keep script trust mandatory");
       await JS("$('#hubGame').value='2272360';$('#hubGame').dispatchEvent(new Event('change',{bubbles:true}))");
       await Wait("game==='2272360'&&$$('.taskRow').length===2");
       await CaptureFixture("queue");
       await JS("nav('home')");
       await Wait("$$('.shortcut').every(el=>el.scrollWidth<=el.clientWidth+1)&&$('#scroll').scrollWidth<=$('#scroll').clientWidth+1");
       await CaptureFixture("compact");
       await JS("scope='2272360';nav('queue',scope,'ready')");
       await Wait("$('#hub').scrollWidth<=$('#hub').clientWidth+1&&$('header').scrollWidth<=$('header').clientWidth+1&&$('#scroll').scrollWidth<=$('#scroll').clientWidth+1");
       await Click("quickPack");
       await Wait("page==='manage'&&game==='2272360'&&installs(G()).length===1");
       string deployed=Path.Combine(dir,"Lang/hello.lang");
       if(!File.Exists(deployed)||File.ReadAllText(deployed)!="one click"||calls!=2)throw new Exception("expected local deployment");
       await CaptureFixture("managed");
       await Wait("$('.managedTools').scrollWidth<=$('.managedTools').clientWidth+1");
       await Click("flow-health");await Wait("$('#healthResult')?.textContent.includes('未发现异常')");
       await Click("dismiss");await Click("flow-profiles");await Click("flow-new");
       await Wait("$('#presetName')&&$('input[name=presetItem]').checked");
       await JS("$('#presetName').value='日常游玩'");
       await Click("flow-save");await Wait("presetsFor(game).length===1&&$('dialog').textContent.includes('正在使用')");
       await CaptureFixture("profiles");
       await JS("$('[data-act=flow-switch][data-v=off]').click()");
       await Click("flow-apply");
       await Wait("!dia.open&&!installs(G())[0].enabled");
       if(File.Exists(deployed))throw new Exception("preset failed to deactivate file");
       await Click("flow-profiles");await JS("$('[data-act=flow-switch][data-v=undo]').click()");
       await Click("flow-apply");
       await Wait("!dia.open&&installs(G())[0].enabled&&db.undoGames.length===0");
       if(!File.Exists(deployed)||File.ReadAllText(deployed)!="one click")throw new Exception("preset undo did not restore file");
       Console.WriteLine("PASS health check, save, disable and undo with local files");
       await JS("document.querySelector('[data-act=hubTab][data-v=ready]').click()");
       await Wait("page==='queue'&&$$('.taskRow').length===1");
       await Click("quickPack");await Wait("$$('dialog [data-act=localVersion]').length===2");
       await JS("document.querySelectorAll('dialog [data-act=localVersion]')[1].click()");
       await Wait("$('#reviewed')&&$('dialog .mapping')?.textContent.includes('branch.lang')");
       await Click("dismiss");
       await JS("document.querySelector('[data-act=hubTab][data-v=manage]').click()");
       await Wait("page==='manage'&&game==='2272360'");
       await Click("uninstall");await Click("confirmed");
       await Wait("installs(G()).length===0&&readyItems(subset()).length===2");
       if(File.Exists(deployed)||calls!=2)throw new Exception("unexpected install or cloud call");
       Console.WriteLine("PASS one-click local install, manual variant handling, game tab selection, uninstall, no additional model requests");
       await JS("document.querySelector('[data-v=settings]').click()");
       await Wait("!!$('[data-group=library]')&&!$('[data-group=library]').hidden");
       await JS("document.querySelector('[data-act=settingsTab][data-v=download]').click()");
       await Wait("!!$('#nexus')&&!$('[data-group=download]').hidden&&$('[data-group=download] [data-v=inbox]')");
       Console.WriteLine("PASS grouped storage, downloads and model settings");
       // Bind a cached fixture to a public-catalog shaped result. No download,
       // browser login or model is required to test either installation entry.
       var script=store.Data.Packs.Single(x=>x.ProjectId!="");
       script.Mod=708;script.File=7008;
       await JS("""
         const real=rpc
         const card={modId:708,name:"Existing script",game:"2054970",domain:"dragonsdogma2",version:"1",author:"Example",downloads:1,summary:"Example",canQueue:true}
         const file={fileId:7008,name:"Main",ext:"zip",category:1,scan:"VERIFIED",size:1234}
         const plan={game:card.game,nodes:[{...card,main:true,files:[file]}],warnings:[]}
         rpc=(a,d)=>a==='search'?Promise.resolve({terms:[],matches:[card],exactTitles:[],total:1,pages:1}):a==='resolve'?Promise.resolve({plan,ticket:"fixture"}):real(a,d)
         window.sampleCard=card
         rpc('state').then(data=>{db=data;nav('discover',card.game)})
       """);
       await Wait("page==='discover'&&$('.modcard [data-act=quickMod]')&&$('#hubGame').value==='2054970'");
       await CaptureFixture("catalog");
       await Wait("$('.catalogBadge')?.textContent.includes('已下载')");
       await Click("quickMod");await Wait("dia.open&&$('#trust')&&!$('#trust').checked");
       await Click("dismiss");
       await JS("nav('ai','2054970');thread().turns.push({user:'测试',reply:{answer:'推荐',picks:[window.sampleCard]}});render()");
       await Wait("$('.choice [data-act=quickMod]')");
       await Click("quickMod");await Wait("dia.open&&$('#trust')&&!$('#trust').checked");
       await Click("dismiss");
       await JS("nav('discover','2054970')");
       await Wait("$('.modcard [data-act=resolve]')");
       await Click("resolve");await Wait("dia.open&&$('dialog [data-act=installPlan]')");
       await Click("installPlan");await Wait("dia.open&&$('#trust')&&!$('#trust').checked");
       if(calls!=2||script.Installed)throw new Exception("unexpected installation or AI message");
       Console.WriteLine("PASS discovery, assistant card and file picker share safe local install and reuse cache");
       await Click("dismiss");
       await JS("nav('ai','2054970');thread().draft='帮我安装刚下载的模组';render()");
       await Click("chat-send");
       await Wait("dia.open&&!!$('#trust')&&!$('#trust').checked&&!!$('dialog [data-act=install]')&&!!$('[data-act=chat-local]')");
       if(calls!=2||script.Installed)throw new Exception("chat must only prepare, no model/commit");
       await Click("install");
       await Wait("!!$('dialog .modalerror')");
       if(script.Installed)throw new Exception("chat bypassed approval");
       await Click("dismiss");await Click("chat-local");
       await Wait("dia.open&&!!$('#trust')&&!$('#trust').checked");
       await JS("$('#trust').click();if($('#reviewed'))$('#reviewed').click()");
       await Click("install");
       await Wait("page==='ai'&&!dia.open&&thread().turns.at(-1).receipt&&!!$('.installChoice [data-act=manage]')");
       if(!script.Installed||calls!=2)throw new Exception("expected local chat installation");
       Console.WriteLine("PASS conversational install -> unchecked approval -> reject -> retry -> trusted fixture -> receipt, no model calls");
       await JS("chatId='general';db.prefs.model='';thread().draft='帮我装一下';render()");
       await Click("chat-send");
       await Wait("!dia.open&&$$('[data-act=chat-local]').length===2");
       await JS("thread().draft='第一个';render()");
       await Click("chat-send");
       await Wait("dia.open&&!!$('dialog [data-act=install]')");
       if(File.Exists(deployed)||calls!=2)throw new Exception("offline chat must wait for consent");
       await Click("install");await Wait("!dia.open&&page==='ai'&&chatId==='general'&&thread().turns.at(-1).receiptGame==='2272360'");
       if(!File.Exists(deployed)||calls!=2)throw new Exception("offline chat receipt mismatch");
       Console.WriteLine("PASS offline general chat, ambiguous selection, ordinal follow-up, explicit install, correct game receipt");
       await JS("nav('queue','2054970','ready');directAsk('2054970')");
       await Wait("dia.open&&!!$('#directUrl')&&!$('[data-act=directOutside]')&&$('dialog .path').textContent===db.downloads");
       await Click("dismiss");
       Console.WriteLine("PASS single default browser action and configured destination");
       var inbox=Directory.CreateDirectory(Path.Combine(home,"browser")).FullName;
       store.Data.Prefs.Inbox=inbox;
       store.ChooseDownloads(Directory.CreateDirectory(Path.Combine(home,"target-downloads")).FullName);
       byte[] Archive(int mod){
         using var bytes=new MemoryStream();
         using(var zip=new System.IO.Compression.ZipArchive(bytes,System.IO.Compression.ZipArchiveMode.Create,true)){
            using var w=new StreamWriter(zip.CreateEntry("Lang/fixture"+mod+".lang").Open());w.Write("text"+mod);
         }
         return bytes.ToArray();
       }
       var jobs=new List<Pack>();
       foreach(int mod in new[]{818,819,820}){
         var info=new NexusFile(70000+mod,"Fixture","1",Archive(mod).Length,"zip",1,"VERIFIED","",true);
         jobs.Add(store.Queue(lang,new Node(mod,"Browser "+mod,"",false,false,"",[info],"",true),info));
       }
       await JS("rpc('state').then(s=>{db=s;getAndInstall(s.packs.filter(p=>[818,819].includes(p.mod)))})");
       await Wait("page==='queue'&&watching.size===1&&!transfers&&!dia.open&&!!$('[data-act=stopWatch]')");
       if(launches.Count!=1||!launches.Single().EndsWith("file_id=70818"))throw new Exception("expected exactly one external page");
       await JS("stopWatching();rpc('state').then(s=>{db=s;nav('home')})");
       await Click("flow-focus");
       await Wait("!watching.size&&page==='queue'&&$('button[data-act=flow-resume]')&&$('#scroll').scrollWidth<=$('#scroll').clientWidth+1");
       await CaptureFixture("resume");
       await Click("flow-resume");await Wait("watching.size===1&&!polling&&browserFlow.intent&&!browserFlow.intent.immediate");
       if(launches.Count!=1)throw new Exception("resuming should not open another web page");
       await Task.Delay(100);
       File.WriteAllBytes(Path.Combine(inbox,"Demo 818 1 0.zip"),Archive(818));
       await JS("pollInbox()");
       await Wait("watching.size===1&&db.packs.find(p=>p.mod===818).cached&&!transfers&&!dia.open");
       if(launches.Count!=2||!launches.Last().EndsWith("file_id=70819"))throw new Exception("second page should open after first receipt");
       await Task.Delay(100);
       File.WriteAllBytes(Path.Combine(inbox,"Demo-819-1-0.zip"),Archive(819));
       await JS("pollInbox()");
       await Wait("dia.open&&!!$('#reviewed')&&preview.length===2&&watching.size===0&&!!$('dialog [data-act=install]')");
       if(jobs.Take(2).Any(p=>p.Installed||p.DownloadFolder!=store.Downloads||!File.Exists(store.FileOf(p)))||
          Directory.GetFiles(inbox).Length!=2||Directory.GetFiles(store.Downloads).Length!=2)throw new Exception("unexpected browser receipt or deployment");
       await Click("dismiss");
       await JS("getAndInstall(db.packs.filter(p=>p.mod===820))");
       await Wait("watching.size===1&&!transfers&&!dia.open");
       await Click("stopWatch");
       File.WriteAllBytes(Path.Combine(inbox,"Demo 820 1 0.zip"),Archive(820));
       await JS("pollInbox()");
       await Wait("watching.size===0&&!dia.open&&!browserFlow");
       if(jobs.Last().Cached||calls!=2||launches.Count!=3)throw new Exception("unexpected download after cancellation");
       Console.WriteLine("PASS system browser handoff simulation, serial file IDs, configured location, install continuation and stop");
       if(Environment.GetEnvironmentVariable("MODDECK_TEST_ARCHIVE") is {Length:>0} fixture){
          var fakeLoader=Path.Combine(dir,"dinput8.dll");
          if(File.ReadAllText(fakeLoader)!="fixture"||!fakeLoader.StartsWith(home+Path.DirectorySeparatorChar))throw new Exception("wrong test root");
          File.Delete(fakeLoader);
          var loader=store.Import(target,fixture);
          loader.Mod=0;loader.File=0;loader.Source=Storage.DirectSource;loader.Name=Path.GetFileNameWithoutExtension(fixture);
          store.MatchDownloads();
          await JS("rpc('state').then(s=>{db=s;nav('ai','2054970');thread().draft='帮我装 REFramework';render()})");
          await Wait("page==='ai'&&$('#chatInput').value.includes('REFramework')");
          await Click("chat-send");
          await Wait("dia.open&&preview.length===1&&preview[0].name==='REFramework'&&!preview[0].error&&$('#trust')&&!$('#trust').checked&&$('#reviewed')&&!$('#reviewed').checked&&!!$('dialog [data-act=install]')&&$('dialog .mapping').textContent.includes('dinput8.dll')");
          if(loader.Installed||File.Exists(fakeLoader)||calls!=2)throw new Exception("real archive should only be previewed");
          await Click("dismiss");
          Console.WriteLine("PASS legacy DD2 ZIP via chat, correct DLL preview, both consents unchecked, no execution");
       }
       // Model and catalog replies are fixtures. Real queue state, shell handoff,
       // intake, staged files, approvals, commit and the chat receipt are exercised.
       var nextFiles=new List<Pack>();
       foreach(int mod in new[]{821,822}){
         var info=new NexusFile(70000+mod,"Fixture","1",Archive(mod).Length,"zip",1,"VERIFIED","",true);
         nextFiles.Add(store.Queue(lang,new Node(mod,"Agent "+mod,"",false,false,"",[info],"",mod==822){
             Requires=mod==822?[new Requirement(821,"Agent 821","required",false)]:[]
         },info));
       }
       await JS("""
          const original=rpc, game='2272360', domain=byId(game).rule.nexus
          const pick={modId:822,name:'Agent 822',game,domain,title:'Test',canQueue:true,version:'1'}
          const nodes=[821,822].map(modId=>({modId,main:modId===822,name:'Agent '+modId,files:[{fileId:70000+modId,name:'Fixture',ext:'zip',category:1,scan:'VERIFIED',size:80}]}))
          window.agentCalls=[]
          rpc=async (a,d)=>{
            if(a==='track'){
              const tracked=await original(a,d)
              // Fixture rows are seeded for the mock catalog's queue action.
              // Do not expose them to quick selection before the queue response.
              if(d.phase==='resolve')tracked.state.packs=tracked.state.packs.filter(x=>![821,822].includes(x.mod))
              tracked.state.prefs.hasKey=true
              return tracked
            }
            if(a==='chat'&&d.prepareInstall){
              if(!d.prepareInstall||!d.search)throw Error('missing delegation')
              agentCalls.push('seek')
              return {answer:'适合你的需求',picks:[pick],installMod:822}
            }
            if(a==='resolve'){
              if(d.game!==game||d.mod!==822)throw Error('wrong target')
              agentCalls.push('resolve')
              return {plan:{game,nodes,warnings:[]},ticket:'verified'}
            }
            if(a==='queue'){
              if(d.ticket!=='verified'||d.files.join(',')!=='70821,70822')throw Error('wrong queue')
              agentCalls.push('queue')
              const state=await original('state');state.prefs.hasKey=true;return state
            }
            if(a==='fetch'&&d.allowBrowser){agentCalls.push('authorize');return {browserRequired:true}}
            return original(a,d)
          }
          nav('ai',game);thread().draft='帮我找个能显示时间的模组并下载安装';render()
       """);
       await Click("chat-send");
       await Wait("watching.size===1&&!dia.open&&!transfers&&agentCalls.join(',')==='seek,resolve,queue,authorize'");
       if(launches.Count!=4||!launches.Last().EndsWith("file_id=70821"))throw new Exception("missing required dependency download");
       await Task.Delay(100);
       File.WriteAllBytes(Path.Combine(inbox,"Demo-821-1-0.zip"),Archive(821));
       await JS("pollInbox()");
       await Wait("watching.size===1&&db.packs.find(p=>p.mod===821).cached&&!transfers&&!dia.open");
       if(launches.Count!=5||!launches.Last().EndsWith("file_id=70822"))throw new Exception("missing requested mod download");
       await JS("nav('ai','2272360')");
       await Wait("page==='ai'&&!!$('[data-act=chat-continue]')");
       await Task.Delay(100);
       File.WriteAllBytes(Path.Combine(inbox,"Demo-822-1-0.zip"),Archive(822));
       await JS("pollInbox()");
       await Wait("dia.open&&!!$('#reviewed')&&!$('#reviewed').checked&&preview.length===2&&handoff?.chat==='2272360'");
       if(nextFiles.Any(p=>p.Installed))throw new Exception("automatic install without consent");
       await Wait("$('.depTree')?.textContent.includes('本次安装')&&$('.reviewStrip')?.textContent.includes('2 个包')");
       await JS("$('#reviewed').click()");
       await Click("install");
       await Wait("page==='ai'&&!dia.open&&thread().turns.at(-1).receipt?.includes('Agent 822')");
       if(nextFiles.Any(p=>!p.Installed)||calls!=2)throw new Exception("agent commit failed");
       Console.WriteLine("PASS single message -> selected result -> prerequisite + main -> browser authorization -> local confirmation -> chat receipt");
       var detected=Directory.CreateDirectory(Path.Combine(home,"detected browser")).FullName;
       store.BrowserFolder=detected;
       var fresh=Path.Combine(detected,"New Pack 851 1.0 sample.zip");
       File.WriteAllBytes(fresh,Archive(851));
       File.WriteAllText(fresh+":Zone.Identifier","[ZoneTransfer]\nHostUrl=https://files.nexus-cdn.com/fixture");
       await JS("nav('home');detectRecent(true)");
       await Wait("!!$('.recentFile')&&$('.recentFile').innerText.includes('New Pack')");
       await CaptureFixture("recent");
       await Click("flow-receive");
       await Wait("dia.open&&!!$('.recentGames')");
       await JS("$('.recentGames [data-v=\"2272360\"]').click()");
       await Wait("dia.open&&!!$('dialog .reviewStrip')&&preview.length===1&&preview[0].files.length===1");
       if(!File.Exists(fresh)||!File.Exists(Path.Combine(store.Downloads,Path.GetFileName(fresh)))||File.Exists(Path.Combine(dir,"Lang/fixture851.lang")))throw new Exception("unexpected recent file handling");
       Console.WriteLine("PASS browser download suggestion -> choose game -> receive and preview without picker, no deployment");
       await Click("dismiss");
       await JS("nav('settings');selectSettings('privacy')");
       await Wait("document.querySelector('#idleMinutes')?.value==='30'");
       await JS("$('#idleMinutes').value='60';$('#idleMinutes').dispatchEvent(new Event('change',{bubbles:true}))");
       await Wait("db.prefs.idleMinutes===60");
       if(store.Data.Prefs.IdleMinutes!=60)throw new Exception("idle setting did not persist");
       await JS("nav('home');$('#find').value='fixture search';fire('lock')");
       for(int i=0;i<60&&!curtain.IsVisible;i++)await Task.Delay(60);
       if(!app.IsVisible||web.IsVisible||!curtain.IsVisible)throw new Exception("lock must hide only the WebView");
       var password=(System.Windows.Controls.PasswordBox)curtain.FindName("Entry");
       var unlock=(System.Windows.Controls.Button)curtain.FindName("Go");
       password.Password="wrong-password";unlock.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
       if(web.IsVisible||!curtain.IsVisible)throw new Exception("invalid password unlocked app");
       for(int i=0;i<60&&!unlock.IsEnabled;i++)await Task.Delay(70);
       password.Password="local-test";unlock.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
       if(!web.IsVisible||curtain.IsVisible||password.Password.Length!=0)throw new Exception("unlock did not restore app");
       await Wait("!concealed&&page==='home'&&$('#find').value==='fixture search'");
       Console.WriteLine("PASS privacy timer setting, native lock, password validation and same-page resume");
       if(Environment.GetEnvironmentVariable("MODDECK_PAIR_MAIN") is {Length:>0} mainFile&&
          Environment.GetEnvironmentVariable("MODDECK_PAIR_CORE") is {Length:>0} coreFile){
          var mainMod=store.Import(target,mainFile);
          var coreMod=store.Import(target,coreFile);
          mainMod.Source=coreMod.Source=Storage.BrowserSource;
          await JS("rpc('state').then(state=>{db=state;nav('home')})");
          await Wait("!!$('.libraryActions [data-act=withDeps]')");
          await Click("withDeps");
          await Wait("dia.open&&!!$('.scriptPlan')&&preview.length===2&&$('#trust')&&!$('#trust').checked&&$('#reviewed')&&!$('#reviewed').checked");
          await CaptureFixture("pair");
          if(await JS("return $('dialog').scrollWidth<=$('dialog').clientWidth+1")!="true")throw new Exception("pair preview overflow");
          await Click("install");await Wait("!!$('.modalerror')");
          if(mainMod.Installed||coreMod.Installed)throw new Exception("skipped approval");
          await JS("$('#reviewed').click();$('#trust').click()");
          await Click("install");
          await Wait("!dia.open&&page==='manage'&&installs(G()).some(x=>x.mod===1642)&&installs(G()).some(x=>x.mod===30)");
          if(!mainMod.Enabled||!coreMod.Enabled||!File.Exists(Path.Combine(dir,"reframework/autorun/Hotkeys/Hotkeys.lua"))||
             !File.Exists(Path.Combine(dir,"reframework/autorun/FastTravelAnywhere.lua")))throw new Exception("expected script pair absent");
          await JS("$('.firstRun [data-act=job-usage]').click()");
          await Wait("dia.open&&$$('.keyLine').length===2&&$('.usage').textContent.includes('Delete')&&$('.usage').textContent.includes('Home')");
          await CaptureFixture("usage");
          await Click("job-explainOpen");
          await Wait("!!$('#guideShare')?.open&&$('#guideMaterial').textContent.includes('Warp to Map Icon')");
          if(calls!=2)throw new Exception("reading usage should not contact model");
          await Click("dismiss");
          await JS("nav('ai','2054970');thread().draft='Fast Travel Anywhere 怎么用？';render()");
          await Click("chat-send");
          await Wait("!!thread().turns.at(-1).guide&&thread().turns.at(-1).reply.answer.includes('Delete')");
          if(calls!=2)throw new Exception("local usage follow up should be offline");
          new Installer(store).Change(target,[mainMod,coreMod],"uninstall");
          Console.WriteLine("PASS both local samples from home through explicit consent, deployment and removal in synthetic library");
       }
       var unusual=Path.Combine(home,"Compass.zip");
       using(var zip=System.IO.Compression.ZipFile.Open(unusual,System.IO.Compression.ZipArchiveMode.Create)){
          foreach(var entry in new[]{("Release/autorun/Compass.lua","-- fixture"),("宣传图.jpg","demo"),("README.md","Place Compass.lua in autorun.")}){
              using var w=new StreamWriter(zip.CreateEntry(entry.Item1).Open());w.Write(entry.Item2);
          }
       }
       var compass=store.Import(target,unusual);
       app.Width=1040;app.Height=735;
       await JS("rpc('state').then(s=>{db=s;scope='2054970';nav('queue',scope,'ready');installLocal([db.packs.find(p=>p.name==='Compass')])})");
       await Wait("dia.open&&!!$('dialog [data-act=diagnose]')&&preview[0].error&&!!db.prefs.model");
       await Click("diagnose");await Wait("!!$('#diagnosticQuestion')&&!!$('dialog [data-act=agentRun]')");
       await Wait("!$('#includeNotes').checked&&!$('.agentPayload').textContent.includes('Place Compass')");
       await JS("$('#diagnosticQuestion').value='按说明安装指南针';$('#includeNotes').click()");
       await Wait("$('.agentPayload').textContent.includes('Place Compass')&&$('#diagnosticQuestion').value==='按说明安装指南针'");
       if(calls!=2)throw new Exception("agent sent data before consent");
       await CaptureFixture("agent-start");
       await Wait("!$('#includeInstalled').checked&&!$('.agentPayload').textContent.includes('本机清单')");
       await JS("$('#includeInstalled').click()");
       await Wait("$('.agentPayload').textContent.includes('本机清单')&&$('#includeNotes').checked&&$('#diagnosticQuestion').value==='按说明安装指南针'");
       await Click("agentRun");
       await Wait("dia.open&&!!$('.agentSteps')&&!!$('#reviewed')&&!$('#reviewed').checked&&!!$('#trust')&&!$('#trust').checked");
       await Wait("$('.agentSteps').textContent.includes('第 2 轮通过')&&dia.scrollWidth<=dia.clientWidth+1");
       await CaptureFixture("agent");
       string compassFile=Path.Combine(dir,"reframework/autorun/Compass.lua");
       if(calls!=4||File.Exists(compassFile)||compass.Installed||Directory.EnumerateDirectories(home,"trial-*").Any())throw new Exception("agent trial isolation failed");
       await JS("$('#reviewed').click()");
       await Click("install");await Wait("!!$('.modalerror')");
       if(compass.Installed||File.Exists(compassFile))throw new Exception("agent skipped trust");
       await JS("$('#trust').click()");await Click("install");
       await Wait("!dia.open&&page==='manage'&&installs(G()).some(p=>p.name==='Compass')");
       if(!compass.Enabled||File.ReadAllText(compassFile)!="-- fixture"||compass.Files.Count!=1)throw new Exception("bad agent commit");
       await Wait("!!$('.firstRun [data-act=job-usage]')");
       await JS("$('.firstRun [data-act=job-usage]').click()");
       await Wait("dia.open&&$('.usage')?.textContent.includes('Place Compass.lua in autorun.')");
       await Click("dismiss");
       await JS("$('.managedTools [data-act=job-prefs]').click()");
       await Wait("!!$('#jobNote')");
       await JS("$('#jobNote').value='优先中文';$('#jobSpace').value='1'");
       await Click("job-save");await Wait("!dia.open&&db.preferences[game]?.note==='优先中文'&&!db.preferences[game].share");
       await JS("$('.managedTools [data-act=job-list]').click()");
       await Wait("!!$('dialog [data-act=job-undo]')");
       await CaptureFixture("tasks");
       await Click("job-undo");await Click("confirmed");
       await Wait("!dia.open&&page==='manage'&&!installs(G()).some(p=>p.name==='Compass')");
       if(File.Exists(compassFile))throw new Exception("agent did not uninstall");
       Console.WriteLine("PASS install agent: consent, feedback, isolation, manual trust and reversible deployment");
       var variant=Path.Combine(home,"night.lang");
       File.WriteAllText(variant,"alt-language");
       var replacement=store.Import(lang,variant);
       replacement.Mod=822;replacement.File=97282;replacement.Version="v2";store.Save();
       await JS("rpc('state').then(s=>{db=s;nav('manage','2272360');versions(db.packs.find(p=>p.mod===822&&p.installed))})");
       await Wait("dia.open&&!!$('dialog [data-act=job-swap]')");
       await JS("$('dialog [data-act=job-swap]').click()");
       await Wait("!!$('dialog [data-act=job-apply]')&&!!$('#reviewed')");
       await JS("$('#reviewed').click()");
       await Click("job-apply");await Wait("!dia.open&&db.history[0]?.kind==='replace'&&installs(G()).some(p=>p.file===97282)");
       await JS("$('.managedTools [data-act=job-list]').click()");
       await Wait("!!$('dialog [data-act=job-swap]')");
       await JS("$('dialog [data-act=job-swap]').click()");
       await Wait("!!$('dialog [data-act=job-apply]')&&!!$('#reviewed')");
       await JS("$('#reviewed').click()");
       await Click("job-apply");await Wait("!dia.open&&installs(G()).some(p=>p.file===70822)");
       if(replacement.Enabled||!nextFiles.Last().Enabled)throw new Exception("switch back failed");
       Console.WriteLine("PASS desktop version switch and return from activity history");
       var local=Path.Combine(home,"Puzzle.lang");
       File.WriteAllText(local,"main");
       var waiting=store.Import(lang,local);
       waiting.Requires=[new(823,"Puzzle library","required",false)];
       var dependency=new NexusFile(70823,"Puzzle library","v1",Archive(823).Length,"zip",1,"VERIFIED","",true);
       var linked=store.Queue(lang,new Node(823,"Puzzle library","",false,false,"",[dependency],"",true),dependency);
       await JS("""
           const passthrough=rpc
           rpc=(a,d)=>a==='resolve'&&d.mod===823?Promise.resolve({plan:{game:'2272360',nodes:[{modId:823,main:true,name:'Puzzle library',files:[{fileId:70823,name:'Puzzle library',ext:'zip',category:1,scan:'VERIFIED',size:100}]}],warnings:[]},ticket:'local'}):passthrough(a,d)
           rpc('state').then(s=>{db=s;nav('ai','2272360');thread().turns.push({local:[db.packs.find(p=>p.name==='Puzzle').key],user:'安装 Puzzle',reply:{answer:'好',picks:[]}});render();chatPreview(thread().turns.at(-1),thread().turns.at(-1).local[0])})
       """);
       await Wait("watching.size===1&&db.resume?.mod===823&&db.resume.install.length===2&&!transfers");
       await Task.Delay(100);
       File.WriteAllBytes(Path.Combine(inbox,"Puzzle-823-1-0.zip"),Archive(823));
       await JS("nav('home');pollInbox()");
       await Wait("!watching.size&&!!$('.taskShelf [data-act=job-go]')&&!dia.open&&pack(db.tasks[0].main)?.name==='Puzzle'");
       await CaptureFixture("continue");
       await JS("$('.taskShelf [data-act=job-go]').click()");
       await Wait("dia.open&&preview.length===2&&!!$('#reviewed')&&!$('#reviewed').checked&&!!$('dialog [data-act=install]')");
       if(linked.Installed||waiting.Installed)throw new Exception("implicit approval");
       await JS("$('#reviewed').click()");
       await Click("install");await Wait("!dia.open&&page==='manage'&&installs(G()).some(p=>p.name==='Puzzle')&&!!$('.firstRun')");
       if(!linked.Installed||!waiting.Installed||store.Data.Tasks.Any(x=>x.Main==waiting.Key))throw new Exception("failed continuation");
       Console.WriteLine("PASS local assistant fills newly discovered requirement, resumes both items and requests fresh consent");
       waiting.FileNotes="Usage\r\nPress F8 in the menu.";
       await JS("$('.firstRun [data-act=job-usage]').click()");
       await Wait("dia.open&&!!$('dialog [data-act=job-explainOpen]')");
       await Click("job-explainOpen");
       await Wait("$('#guideShare').open&&$('#guideMaterial').textContent.includes('Press F8')");
       await Click("job-explain");
       await Wait("!$('#guideAnswer').hidden&&$('#guideAnswer').textContent.includes('请按 F8')");
       if(calls!=5)throw new Exception("unexpected explanation call count");
       Console.WriteLine("PASS usage summary after explicit approval with Windows line endings");

       await Click("dismiss");
       await JS("nav('ai','2272360')");
       await Click("chat-clear");
       await Wait("!thread().turns.length");
       await JS("thread().draft='你知道我已经安装了哪些模组吗？';render()");
       await Click("chat-send");
       await Wait("$('.inventoryList')?.textContent.includes('Puzzle library')&&!$('.inventoryList').textContent.includes('休息一下')&&!!$('.inventoryList [data-act=job-usage]')");
       await Wait("$('.compose').scrollWidth<=$('.compose').clientWidth+1&&$('.inventoryList').scrollWidth<=$('.inventoryList').clientWidth+1");
       app.Width=1160;app.Height=835;
       await Task.Delay(300);
       await CaptureFixture("inventory");
       await JS("thread().draft='这些会冲突吗？';render()");
       await Click("chat-send");
       await Wait("dia.open&&!!$('dialog [data-act=chat-inventoryAllow]')&&$('.inventoryPreview').textContent.includes('Puzzle library')");
       if(calls!=5)throw new Exception("inventory must stay local until shared");
       await Click("chat-inventoryAllow");
       await Wait("!dia.open&&thread().turns.at(-1)?.reply?.answer==='已收到本游戏清单'&&inventoryShared(chatId)&&!inventoryShared('general')");
       if(calls!=6)throw new Exception("unexpected model calls after inventory consent");
       await JS("rpc('change',{game:chatId,keys:[db.packs.find(p=>p.name==='Puzzle').key],op:'disable'}).then(s=>{db=s;thread().draft='那停用的呢？';render()})");
       await Wait("thread().draft==='那停用的呢？'");
       await Click("chat-send");
       await Wait("thread().turns.at(-1).inventory?.groups[0]?.rows[0]?.name==='Puzzle'&&thread().turns.at(-1).inventory.groups[0].rows[0].state==='已停用'");
       await Click("chat-inventory");
       await Wait("dia.open&&!!$('dialog [data-act=chat-inventoryStop]')&&$('.inventoryPreview').textContent.includes('已停用')");
       await Click("chat-inventoryStop");
       await Wait("!dia.open&&!inventoryShared(chatId)");
       await JS("thread().draft='聊点别的吧';render()");
       await Click("chat-send");
       await Wait("thread().turns.at(-1)?.reply?.answer==='无清单'");
       await Click("chat-inventory");await Click("chat-inventoryAllow");
       await Wait("!dia.open&&inventoryShared(chatId)");
       await Click("chat-clear");await Wait("!thread().turns.length&&!inventoryShared(chatId)");
       await JS("chatId='general';db.prefs.model='';thread().draft='我装了哪些mod？';render()");
       await Click("chat-send");await Wait("$('.inventoryList')?.textContent.includes('Puzzle')&&$('.inventoryList').textContent.includes('休息一下')&&!$('.inventoryList').textContent.includes('Compass')");
       if(calls!=7)throw new Exception("unexpected call from offline query");
       Console.WriteLine("PASS inventory local query, isolated game scope, model consent, revocation, clear and offline library");
       result=0;
     }catch(Exception ex){Console.WriteLine("ERROR: local calls="+calls+" server="+server.Status+" "+server.Exception+" "+ex.Message);}
     desktop.Shutdown();
    };
    desktop.Run(app);
    return result;
   }finally{
    if(Path.GetFullPath(home).StartsWith(Path.GetFullPath(Path.GetTempPath()))&&Path.GetFileName(home).StartsWith("CreatorTest-"))
      for(int i=0;i<15&&Directory.Exists(home);i++){Thread.Sleep(350);try{Directory.Delete(home,true);}catch(IOException){}}
   }
 }
}
