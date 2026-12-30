const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict')
const game='2054970',other='413150'
const library=[{id:game,ready:true,rule:{folder:'reframework',title:'Fixture'}},{id:other,ready:false,rule:{folder:'Mods',method:'smapi'}}]
const db={packs:[],prefs:{},resume:null}
const ctx=vm.createContext({
 db,byId:id=>library.find(g=>g.id===id),pack:k=>db.packs.find(p=>p.key===k),
 esc:s=>String(s??'').replaceAll('<','&lt;').replaceAll('>','&gt;'),
 icon:n=>n,pill:s=>s,btn:(a,t)=>a+' '+t,watching:new Map(),browserFolders:()=>'browser'
})
for(const file of ['flow','profiles','art'])vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../src/ui/'+file+'.js'),'utf8'),ctx)
let n=0
const check=(value,why)=>{assert.ok(value,why);n++}
const req=(id,optional=false)=>({id,name:'<img> dependency '+id,notes:'required',optional})
const main={key:'main',game,mod:11,name:'<script>',requires:[req(12),req(13,true)],cached:true}
const base={key:'base',game,mod:12,requires:[],cached:true}
db.packs.push(main,{...base,game:other,enabled:true,installed:true})
check(ctx.localState(game,12)===null&&ctx.dependencyHint(main)[0].includes('1 项'),'never borrow prerequisites across games')
check(ctx.localState(game,8).detected,'independent framework')
check(ctx.dependencyHint({...main,game:other,requires:[]})[0].includes('SMAPI'),'unavailable game loader')
check(ctx.dependencyHint({...main,game:'missing'})[0].includes('找不到游戏'),'missing game')
db.packs.push(base)
check(ctx.dependencyHint(main)[0]==='可合并前置','single local prerequisite')
const html=ctx.dependencyTree(game,[main],[],[base,main])
check(html.includes('本次安装')&&html.includes('可选')&&!html.includes('需要核对'),'ignore optional dependency in warning count')
check(!html.includes('<script>')&&!html.includes('<img>'),'escapes all remote labels')
base.requires=[req(11)]
check(ctx.dependencyTree(game,[main]).includes('循环依赖'),'cycle terminates')
check(ctx.dependencyTree(game,[{...main,requires:[req(0)]}]).includes('站外核实'),'external requirement')
check(ctx.dependencyTree(game,[{...main,requires:Array.from({length:90},(_,i)=>req(i+80))}]).includes('60+'),'limit visible branches')
db.packs.push({...base,key:'second'})
check(ctx.dependencyHint(main)[0].includes('核对'),'multiple available versions require choice')
base.installed=true
check(ctx.localState(game,12).text==='已停用','disabled state')
base.enabled=true
check(ctx.dependencyHint(main)[0]==='前置已检测','active local dependency')
check(ctx.conflictHelp({conflictPath:'abc',key:'main',conflictKey:'base'}).includes('查看已安装'),'managed file recovery path')
check(ctx.conflictHelp({conflictPath:'abc',key:'main'}).includes('打开游戏目录'),'external conflict guidance')
check(ctx.previewTop([{key:'main',files:[],error:'blocked'}]).includes('需要处理'),'unambiguous failed status')
db.resume={ticket:'main',game,mod:11,received:[],remaining:[],install:[],expired:false}
check(ctx.browserPanel().includes('继续匹配')&&!ctx.browserPanel().includes('<script>'),'paused transaction')
db.resume.expired=true
check(!ctx.browserPanel().includes('继续匹配')&&ctx.browserPanel().includes('结束任务'),'expired request')
check(ctx.gameArtwork(library[0],'cover')!==ctx.gameArtwork(library[1],'cover'),'distinct offline covers')
check(!ctx.gameArtwork({id:'<img>'},'hero').includes('<img>'),'no user markup in generated art')
console.log(n+' flow checks passed')
