'use strict'
// Keep candidate IDs in memory only. A web page can never supply a filesystem path.
let recentFiles=[],recentBusy=false,receiving=false,seenAt=0
const dismissedFiles=new Set()
const browserFolders=()=>[...new Set([db.autoInbox,db.prefs.inbox].filter(Boolean))].map(esc).join('<br>')
function recentPanel(){
 if(!db||watching.size||transfers||receiving)return ''
 const items=recentFiles.filter(f=>!dismissedFiles.has(f.id)&&(!f.resume||db.resume)&&(!f.job||!pack(f.job)?.cached))
 if(!items.length||!games().some(g=>g.rule.nexus))return ''
 function row(f){
    const target=f.game&&byId(f.game)
    const action=f.resume?'继续接收':target?'接收并预览':'选择游戏'
    return `<div class="recentFile row wrap"><span class="taskSymbol">${icon('FileArchive',20)}</span>
    <div class="grow"><div class="hintLabel">发现最近下载　·　${esc(bytes(f.size))}${target?'　·　'+esc(title(target)):''}</div>
    <strong title="${esc(f.name)}">${esc(f.name)}</strong></div>
    ${flowBtn('receive',action,'PackagePlus','primary',f.id)}
    ${flowBtn('ignore','','X','bare',f.id,'本次不再提示，不删除文件')}</div>`
 }
 return row(items[0])+(items.length>1?`<details class="moreRecent"><summary>另外 ${items.length-1} 个文件</summary>${items.slice(1).map(row).join('')}</details>`:'')
}
function paintRecent(){
 const slot=$('#recentDownloads')
 if(slot)slot.innerHTML=recentPanel()
}
async function detectRecent(force=false){
 if(concealed||!db||!$('#recentDownloads')||dia.open||watching.size||transfers||polling||receiving||recentBusy||(!force&&Date.now()-seenAt<8000))return
 recentBusy=true
 try{
   const list=await rpc('recentDownloads')
   if(!Array.isArray(list))return
   seenAt=Date.now()
   if(JSON.stringify(list)!==JSON.stringify(recentFiles)){recentFiles=list;paintRecent()}
 }catch(e){if(force&&!e.message.includes('上一项操作'))toast(e.message)}
 finally{recentBusy=false}
}
function renderRecent(){
 const view=$('#view')
 if(!['home','queue','discover','manage'].includes(page)||!games().length)return
 let slot=$('#recentDownloads')
 if(!slot){
   slot=document.createElement('section')
   slot.id='recentDownloads'
   slot.setAttribute('aria-live','polite')
   const hero=$('#featured')
   if(hero)hero.after(slot)
   else view.prepend(slot)
 }
 paintRecent()
 queueMicrotask(()=>detectRecent())
}
async function receiveRecent(id,selected=''){
 const f=recentFiles.find(x=>x.id===id)
 if(!f||receiving||transfers||watching.size)throw Error('请等待当前任务完成，或刷新下载清单。')
 if(f.resume&&db.resume)return resumeBrowser()
 const target=byId(f.game||selected)
 if(!target){
   const choices=games().filter(g=>g.rule.nexus&&g.rule.folder)
   if(f.game||!choices.length)throw Error('请先添加对应游戏，或检查游戏是否已安装。')
   const priority=page==='home'?heroGames()[heroIndex]?.id:game
   choices.sort((a,b)=>Number(b.id===priority)-Number(a.id===priority))
   modal('这个文件要装到哪款游戏？',`<div class="recentName">${icon('FileArchive',18)}<b>${esc(f.name)}</b></div>
   <p>没有唯一匹配的下载任务。选择对应游戏后，文件会接收到下方目录并打开预览，不会直接安装。</p>
   <div class="path">${esc(db.downloads)}</div><div class="recentGames">${choices.map(g=>flowBtn('receiveFor',title(g),'Gamepad2','',g.id)).join('')}</div>`,btn('dismiss','取消'))
   dia.dataset.recent=id
   return
 }
 receiving=true
 modal('正在接收文件',empty('LoaderCircle','正在检查压缩包…','保留浏览器原件，接收完成后核对安装条件。'))
 const op=$('dialog .modalbody')
 try{
   const result=await rpc('takeRecent',{ticket:id,game:target.id,job:f.job})
   db=result.state
   recentFiles=recentFiles.filter(x=>x.id!==id)
   seenAt=0
   const item=pack(result.key)
   if(!dia.open||!op.isConnected){paintRecent();sidebar();return}
   scope=target.id
   if(item?.installed){nav('manage',scope);toast('这个文件已经安装。');return}
   nav('queue',scope,'ready')
   if(item&&target.rule.folder)return await installLocal([item],false)
 }catch(e){
   seenAt=0
   if(op.isConnected&&dia.open)modal('接收未完成','<p class="amber">'+esc(e.message)+'</p>',btn('dismiss','返回'))
   else toast(e.message)
 }finally{receiving=false;paintRecent()}
}
window.addEventListener('focus',()=>detectRecent(true))
setInterval(()=>{if(!document.hidden&&document.hasFocus())detectRecent()},8500)
