const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const db={packs:[]}
const ctx=vm.createContext({db,byId:id=>id==='unsupported'?null:{rule:{folder:'example'}},pack:key=>db.packs.find(p=>p.key===key)})
vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../src/ui/chat-install.js'),'utf8'),ctx)
let count=0
function check(ok,label){assert.ok(ok,label);console.log('PASS',label);count++}
const game='2054970'
const cached={game,name:'REFramework',mod:8,key:'dd',cached:true}
const other={game:'other',name:'Other',key:'etc',cached:true}
db.packs=[cached]
function select(text,previous,id='general'){
 const req=ctx.localRequest(text,previous)
 if(!req)return {}
 return ctx.selectLocal(req,{turns:previous?[previous]:[]},id)
}
for(const text of ['帮我安装刚下载的模组','帮我装一下','给我装','我已经下好一个了，帮我安装','能不能帮我装一下','直接安装 REFramework','install this','帮我把它装上','帮我装 #8','把刚才下载的装上']){
 const result=select(text)
 check(!result.uncertain&&result.items?.length===1&&result.items[0]===cached,text)
}
for(const text of ['怎么安装？','先不要帮我装','别安装这个','安装之后卡顿吗','安装报错了','已安装的模组如何更新','卸载这个','装备好看吗','装的模组越多就越好玩吗？','do not install it','why does it fail to install','第一个挺好看']){
 check(!ctx.localRequest(text),text)
}
check(select('帮我装SomethingElse').uncertain,'unknown name cannot auto-select a different file')
const picks=[{game,name:'New Mod',modId:99},{game,name:'More Items',modId:101}]
check(select('帮我安装第二个',{reply:{picks}}).card===picks[1],'ordinal refers to recommendations')
check(select('帮我装这个',{reply:{picks}}).cards===picks,'ambiguous previous suggestions')
check(select('安装New Mod',{reply:{picks}}).card===picks[0],'explicit recommendation by name')
db.packs=[cached,other]
check(select('帮我装').items.length===2,'open choice in general chat')
check(select('帮我装',null,game).items.length===1,'respect game scope')
check(select('帮我装',null,'unsupported').items.length===0,'unsupported game excluded')
check(select('第二个',{local:['dd','etc']}).items[0]===other,'follow-up maps to displayed order')
db.packs=[other]
check(select('第一个',{local:['dd','etc']}).items.length===0,'stale choice cannot switch to another file')
console.log(count+' checks passed')
