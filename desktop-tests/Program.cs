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
       if(req.EndsWith("\r\n0\r\n\r\n")||req.EndsWith("]}"))break;
      }
      calls++;
      var content=JsonSerializer.Serialize(new {name="休息一下",reply="显示提醒，可在面板验证。",summary="显示新文字",verify="看看有没有 Hello",steps=new[]{new{expect="Hello"}},changes=new[]{new{path="reframework/autorun/Test.lua",text=calls==1?"re.on_draw_ui(function() imgui.text('Wrong') end)":"re.on_draw_ui(function() imgui.text('Hello') end)"}}});
      var payload=JsonSerializer.Serialize(new{choices=new[]{new{message=new{content}}}});
      var response=Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: "+Encoding.UTF8.GetByteCount(payload)+"\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n"+payload);
      await io.WriteAsync(response);
     }
    });
    var desktop=new Application();
    var launches=new List<string>();
    var app=new App(store,()=>library,launches.Add){Width=1140,Height=765,ShowInTaskbar=false};
    var web=(WebView2)app.Content;
    int result=1;
    app.ContentRendered+=async(_,_)=>{
     try{
       async Task<string> JS(string s)=>await web.ExecuteScriptAsync("(()=>{"+s+"})()");
       async Task CaptureFixture(string name){
         if(Environment.GetEnvironmentVariable("MODDECK_FIXTURES")!="1")return;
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
       await Wait("$('#hub').scrollWidth<=$('#hub').clientWidth+1&&$('header').scrollWidth<=$('header').clientWidth+1&&$('#scroll').scrollWidth<=$('#scroll').clientWidth+1");
       await Click("quickPack");
       await Wait("page==='manage'&&game==='2272360'&&installs(G()).length===1");
       string deployed=Path.Combine(dir,"Lang/hello.lang");
       if(!File.Exists(deployed)||File.ReadAllText(deployed)!="one click"||calls!=2)throw new Exception("expected local deployment");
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
         nextFiles.Add(store.Queue(lang,new Node(mod,"Agent "+mod,"",false,false,"",[info],"",mod==822),info));
       }
       await JS("""
          const original=rpc, game='2272360', domain=byId(game).rule.nexus
          const pick={modId:822,name:'Agent 822',game,domain,title:'Test',canQueue:true,version:'1'}
          const nodes=[821,822].map(modId=>({modId,main:modId===822,name:'Agent '+modId,files:[{fileId:70000+modId,name:'Fixture',ext:'zip',category:1,scan:'VERIFIED',size:80}]}))
          window.agentCalls=[]
          rpc=async (a,d)=>{
            if(a==='chat'){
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
       await JS("$('#reviewed').click()");
       await Click("install");
       await Wait("page==='ai'&&!dia.open&&thread().turns.at(-1).receipt?.includes('Agent 822')");
       if(nextFiles.Any(p=>!p.Installed)||calls!=2)throw new Exception("agent commit failed");
       Console.WriteLine("PASS single message -> selected result -> prerequisite + main -> browser authorization -> local confirmation -> chat receipt");
       result=0;
     }catch(Exception ex){Console.WriteLine("ERROR: "+ex.Message);}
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
