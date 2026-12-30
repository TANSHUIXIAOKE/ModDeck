const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const dd='2054970',other='2272360'
const db={inventory:[
 {game:dd,title:'龙之信条 2',loader:'REFramework 文件已检测到',rows:[
   {key:'a',name:'FastTravelAnywhere',mod:1642,version:'2.6',state:'已启用'},
   {key:'b',name:'_ScriptCore',mod:30,state:'已停用'},
   {key:'',name:'Manual.lua',state:'外部文件'}]},
 {game:other,title:'战争黎明 IV',loader:'',rows:[{key:'c',name:'Text',mod:30,state:'已启用'}]}
]}
const ctx=vm.createContext({db,byId:id=>({name:db.inventory.find(g=>g.game===id).title})})
vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../src/ui/inventory.js'),'utf8'),ctx)
let n=0
function check(ok,label){assert.ok(ok,label);n++}
const ask=(s,id='general',last)=>ctx.inventoryQuestion(s,{turns:last?[{inventory:last}]:[]},id)
const rows=q=>ctx.inventoryView(q).groups.flatMap(g=>g.rows)
for(const s of ['你知道我已经安装了什么模组吗','你能看见我装了哪些mod吗','已经装了多少个？','我都装了啥模组','我装的是哪些','看看我的模组','帮我列一下已安装的MOD','已安装清单','你能读到我现在的mod吗','What mods do I have installed?','我装的mod你能看到吗','你知道我的模组吗']){
 const q=ask(s)
 check(q&&rows(q).length===4,s)
}
for(const s of ['帮我装一下','我安装的模组有冲突吗','根据我装的模组推荐几个','怎么安装','帮我下载安装一个显示游戏时间的模组','帮我找一个显示时间的mod','有什么mod能让我飞吗','我想装什么比较好','我应该装哪些mod','只想知道怎么用','这个mod可以安装吗','我装的模组是干什么的','我安装了一个，为什么没生效','想知道这个模组有什么功能','你可以帮我安装吗','帮我把它装上','下载了但没安装怎么办','REFramework 要如何卸载']){
 check(!ask(s),s)
}
check(rows(ask('我有没有装 FastTravelAnywhere',dd))[0]?.key==='a','informal name lookup')
check(!rows(ask('龙信2我有没有装 OtherMod')).length,'named absent')
check(rows(ask('我装了的模组你看得到吗')).length===4,'visibility question')
check(rows(ctx.inventoryQuestion('这个我安装了吗？',{turns:[],focus:{game:dd,modId:30}},'general'))[0]?.key==='b','pinned recommendation lookup')
const q=ask('龙信2我装了哪些模组？')
check(q.scope===dd&&rows(q).length===3,'game alias')
check(rows(ask('那停用的呢？','general',q)).map(r=>r.key).join()==='b','follow-up retains scope')
check(rows(ask('我已启用哪些模组？',dd)).length===1,'enabled only')
check(ask('龙信2我装了什么？',other).mismatch,'wrong game')
check(rows(ask('我有没有安装 Fast Travel Anywhere？',dd))[0]?.version==='2.6','normalized name')
check(rows(ask('我装了 #30 吗？',dd))[0]?.state==='已停用','ID')
check(rows(ask('我装了 #30 吗？')).length===2,'same ID on multiple games')
check(!rows(ask('我装了 #999 吗？',dd)).length,'unknown ID')
check(!rows(ask('我安装了 MissingPack 吗？',dd)).length,'absent pack')
check(rows(ask('ScriptCore 已经启用了吗？',dd))[0]?.state==='已停用','named item shows actual state')
check(ctx.needsInventory('我装的模组互相冲突吗？',{turns:[]})&&ctx.needsInventory('这些能一起用吗？',{turns:[{inventory:q}]}),'model follow-up preview')
check(!ctx.needsInventory('你好',{turns:[]})&&!ctx.needsInventory('帮我装一下',{turns:[]}), 'normal turns')
console.log(n+' inventory checks passed')
