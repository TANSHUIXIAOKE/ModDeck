const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const game='2054970',domain='dragonsdogma2'
const db={packs:[{name:'Clock',game,cached:true,key:'old',mod:150}],prefs:{model:'test',rating:'all'}}
const installed=[{id:game,rule:{nexus:domain,folder:'reframework'}}]
const ctx=vm.createContext({db,games:()=>installed,byId:id=>installed.find(g=>g.id===id),watching:new Map(),transfers:false,pack:key=>db.packs.find(p=>p.key===key)})
for(const file of ['chat-install','chat-download'])vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../src/ui/'+file+'.js'),'utf8'),ctx)
let count=0
const route=(s,turns=[],id=game,search=true)=>ctx.assistantRoute(s,{turns,search},id)
function check(ok,label){assert.ok(ok,label);console.log('PASS',label);count++}
for(const s of ['帮我下载安装自动拾取的模组','帮我下载安装一个显示时间的模组，不要改变时间流速','帮我装个时钟，别改变游戏速度','能不能帮我下载安装一个提高背包容量的模组','帮我给龙信2找个显示时间的mod并安装','下载并安装 REFramework','请给我装个能看血量的mod','帮我找一个只显示时间的mod并装上','please download and install Fancy Map','帮我安装 REFramework']){
 check(route(s)?.seek,s)
}
for(const s of ['先别帮我下载安装','不要给我下载和安装','只想了解如何安装','帮我查一下能否下载安装','不要安装 #8','不要帮我装 #8','安装后闪退怎么办','帮我找能看血量的mod','推荐几个可以下载安装的模组','我想了解怎么下载安装','只下载不安装','帮我装一下本地下载好的文件','安装我刚下载的那个','你觉得哪个更好？','别装第二个','不要帮我下载这个模组','安装后报错了']){
 const r=route(s);check(!r?.seek&&!r?.target,s)
}
const cards=[{name:'Fancy',modId:708,game,domain},{name:'New HUD',modId:709,game,domain}]
const prior={seeking:true,reply:{picks:cards}}
check(route('帮我下载安装第二个',[prior]).target===cards[1],'explicit ordinal')
check(route('第二个',[prior]).target===cards[1],'follow-up ordinal')
check(route('帮我下载安装这个',[prior]).choices===cards,'ambiguous reference asks for selection')
check(route('帮我装 New HUD',[prior]).target===cards[1],'previously grounded card by name')
check(route('给我下载并安装 #8').target.modId===8,'explicit ID resolves without model')
check(route('帮我下载并安装这个 https://www.nexusmods.com/dragonsdogma2/mods/8?tab=files',[],'general').target.modId===8,'public URL resolves to installed game')
check(route('下载并安装 #8',[],'general').notice,'no guessing game from bare number')
check(route('帮我安装 #8 和 #150').notice,'reject ambiguous ID list')
check(route('帮我安装 Clock').local,'named local file stays local')
check(route('帮我下载安装天气模组',[],game,false).notice,'lookup disabled')
check(ctx.assistantTarget({...cards[0],domain:'other'},game),'cross-game block')
check(ctx.assistantTarget({...cards[0],canQueue:false},game),'unavailable file block')
db.prefs.rating='standard'
check(ctx.assistantTarget({...cards[0],adultContent:true},game),'rating recheck')
db.prefs.model=''
check(route('帮我下载并安装地图插件').notice,'model configuration disclosed')
check(route('帮我安装第二个',[prior]).target===cards[1],'previously selected result available offline')
console.log(count+' checks passed')
