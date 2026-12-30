'use strict'
const flowBtn=(a,label,i='',style='',v='',tip='')=>btn('flow-'+a,label,i,style,v,tip)
const countBytes=items=>items.reduce((s,p)=>s+(Number(p.size)||0),0)
function localState(id,mod){
 const matches=mod?db.packs.filter(p=>p.game===id&&p.mod===mod):[]
 const found=matches.some(p=>p.cached||p.installed)?matches.filter(p=>p.cached||p.installed):matches
 const live=found.find(p=>p.enabled),off=found.find(p=>p.installed)
 if(live)return {text:'已启用',tone:'green',installed:live}
 if(off)return {text:'已停用',tone:'gold',installed:off}
 if(id==='2054970'&&mod===8&&byId(id)?.ready)return {text:'检测到框架',tone:'green',detected:true}
 if(id==='2054970'&&mod===1)return {text:'独立工具',tone:'gold'}
 if(found.length>1)return {text:'多个版本',tone:'gold'}
 if(found[0]?.cached)return {text:'已下载',tone:'purple',pending:found[0]}
 if(found[0])return {text:'待下载',tone:'',pending:found[0]}
 return null
}
function catalogBadge(g,m){
 const s=localState(g.id,m.modId)
 const label=s?.text||(!g.rule.folder?'仅查看':m.canQueue===false?'需看原页':'')
 return label?`<span class="catalogBadge">${pill(label,s?.tone||'')}</span>`:''
}
function localBundle(items){
 for(const p of items){
   if(p.game!=='2054970'||p.installed||!p.cached||!p.usesHotkeys||!byId(p.game)?.ready)continue
   const bases=db.packs.filter(x=>x.game===p.game&&x.mod===30&&(x.cached||x.installed))
   if(bases.length===1&&!bases[0].installed)return p
 }
}
function homeTasks(){
 const bundle=localBundle(db.packs)
 const missing=missingItems(db.packs),ready=readyItems(db.packs)
 const tile=(a,v,i,title,detail,style='')=>`<button data-act="${a}" data-v="${esc(v)}" class="shortcut ${style}"><span>${icon(i,19)}</span><span><b>${esc(title)}</b><small>${esc(detail)}</small></span>${icon('ChevronRight',15)}</button>`
 return `<section class="libraryActions" aria-label="常用操作">
 ${db.resume?tile('flow-focus','',watching.size?'Clock3':'History',watching.size?'等待浏览器':'继续上次下载',matchName(db.resume),'waiting'):
   missing.length?tile('allTasks','downloads','ArrowDownToLine',missing.length+' 项待下载',bytes(countBytes(missing))+' · 查看清单'):
   tile('flow-talk','','Sparkles','让助手找模组','说说想实现的效果')}
 ${bundle?tile('withDeps',bundle.key,'Layers','连同前置安装',bundle.name,'readyTile'):
    ready.length?tile('allTasks','ready','PackagePlus',ready.length+' 项待安装','查看文件和前置','readyTile'):
    tile('discover',heroGames()[heroIndex]?.id||game,'Compass','浏览模组','查看热门和最新模组')}
 ${tile('importAsk','','FolderInput','导入安装包','选择游戏和本地文件')}
 </section>`
}
function matchName(r){
 return pack(r.ticket)?.name||((byId(r.game)?.rule.title||'Nexus Mods')+' · #'+r.mod)
}
function browserPanel(){
 const r=db.resume
 if(!r)return ''
 const live=watching.has(r.ticket),canResume=!r.expired&&byId(r.game)
 const state=live?'等待浏览器下载':!canResume?'需要手动核对':'网页文件匹配已暂停'
 const subtitle=live?'在默认浏览器里确认网页下载。完成后会自动接收。':!canResume?
  '任务已过期或游戏不可用。请结束匹配后手动导入。':'继续查找浏览器已保存的文件。若还有其他项，将依次打开下载页。'
 const done=r.received.length,total=done+r.remaining.length+1
 return `<section class="resumeCard">
 <div class="row wrap"><div class="taskSymbol">${icon(live?'Clock3':'History',21)}</div><div class="grow"><div class="hintLabel">${state}　·　第 ${done+1} / ${total} 项</div><strong>${esc(matchName(r))}</strong></div>
 ${btn('stopWatch',live?'停止匹配':'结束任务','X','ghost')}
 ${!live&&canResume?flowBtn('resume','继续匹配','Play','primary'):''}</div>
 <p>${subtitle}${canResume&&r.install.length?' 文件齐备后打开安装预览。':''}</p>
 <details><summary>接收位置与匹配规则</summary><p>浏览器目录　${browserFolders()}<br>最终目录　${esc(db.downloads)}<br>只匹配任务发起后创建的唯一压缩包，已选版本还需核对大小和格式。每次等待 15 分钟，可在原请求后 24 小时内恢复。</p></details></section>`
}
function showBrowserTask(){
 const r=db.resume
 scope=byId(r?.game)?r.game:'all'
 nav('queue',scope,'downloads')
}
async function resumeBrowser(){
 if(transfers||watching.size||!db.resume||polling)throw Error('请先完成当前接收任务。')
 const r=await rpc('resumeMatch',{key:db.resume.ticket})
 db.resume=r
 // Do not restore a conversation, a consent or fast deployment.
 const intent=r.install.length?{keys:r.install,immediate:false,webOnly:true}:null
 watching.set(r.ticket,Date.now()+900000)
 browserFlow={key:r.ticket,remaining:r.remaining,received:r.received,intent,onlyDownload:r.downloadOnly}
 showBrowserTask()
 await pollInbox()
}
async function endBrowserMatch(){
 const key=db.resume?.ticket||browserFlow?.key
 stopWatching()
 if(pendingPoll)await pendingPoll.catch(()=>{})
 if(key)db=await rpc('stopMatch',{key})
 render()
 toast('已结束匹配。浏览器中的下载和已收到的文件都会保留。')
}
function dependencyTree(game,roots,nodes=[],selected=[]){
 const byMod=new Map(nodes.filter(n=>n.modId).map(n=>[n.modId,n]))
 const included=new Set(selected.filter(p=>p.mod).map(p=>p.mod))
 const expanded=new Set()
 let count=0,unresolved=0,truncated=false
 function branch(deps,ancestors,level){
  if(!deps?.length)return ''
  if(level>8){truncated=true;return ''}
  let lines=''
  for(const d of deps){
   if(count>=60){truncated=true;break}
   count++
   const id=d.id,state=localState(game,id),cycle=id&&ancestors.has(id),shared=id&&expanded.has(id)
   const present=state?.installed?.enabled||state?.detected
   const planned=id&&included.has(id)
   const text=cycle?'循环依赖':!id?'站外核实':planned?'本次安装':state?.text||(byMod.get(id)?.files?.length?'可选文件':'待核实')
   const tone=cycle?'gold':planned?'purple':present?'green':state?.tone||(!d.optional?'gold':'')
   if(!d.optional&&(!planned&&!present||cycle))unresolved++
   if(id)expanded.add(id)
   const more=byMod.get(id)?.requires||state?.pending?.requires||state?.installed?.requires
   lines+=`<li><div><span>${esc(d.name||('Nexus #'+id))}${d.optional?' <small>可选</small>':''}</span>${pill(text,tone)}</div>
    ${d.notes&&!/^required$/i.test(d.notes)?`<small>${esc(d.notes)}</small>`:''}
    ${id&&!cycle&&!shared?branch(more,new Set([...ancestors,id]),level+1):''}</li>`
  }
  return lines?'<ul>'+lines+'</ul>':''
 }
 const trees=roots.filter(r=>r.requires?.length).map(r=>`<div class="treeRoot"><b>${esc(r.name)}</b>${branch(r.requires,new Set([r.modId||r.mod]),1)}</div>`).join('')
 if(!trees)return ''
 return `<details class="depTree" ${unresolved&&count<=5?'open':''}><summary>${icon('GitBranch',16)}前置关系 · ${count}${truncated?'+':''} 项${unresolved?`<small>${unresolved} 项需要核对</small>`:''}${icon('ChevronDown',15)}</summary>${trees}${truncated?'<p>依赖层级较多，请到作者原页核查其余条件。</p>':''}</details>`
}
function dependencyHint(p){
 const deps=p.requires.filter(d=>!d.optional)
 const missing=deps.filter(d=>{const s=localState(p.game,d.id);return !s?.installed?.enabled&&!s?.detected})
 const game=byId(p.game)
 if(p.error&&!p.cached)return ['下载失败','gold']
 if(!game)return ['找不到游戏','gold']
 if(!game.rule.folder)return ['仅查看','']
 if(!p.cached)return [db.resume?.ticket===p.key?(watching.size?'等待网页':'已暂停'):'待下载','']
 if(game.updating)return ['游戏更新中','gold']
 if(missing.length){
    const cached=missing.every(d=>localState(p.game,d.id)?.pending?.cached)
    return [cached?'可合并前置':missing.length+' 项前置待核对',cached?'purple':'gold']
 }
 if(game.id==='2054970'&&p.mod!==8&&!game.ready)return ['需核对框架','gold']
 if(game.rule.method==='smapi'&&!game.ready)return ['需 SMAPI','gold']
 if(deps.length)return ['前置已检测','green']
 return [p.source==='本地导入'?'已导入':'已下载','green']
}
function previewTop(list){
 const rows=list.map(v=>pack(v.key)).filter(Boolean)
 const blocked=list.filter(v=>v.error).length,added=list.reduce((s,v)=>s+v.files.length,0)
 const issues=list.filter(v=>v.review?.length||v.code).length
 const size=list.reduce((n,v)=>n+(v.installedBytes||0),0)
 const text=blocked?blocked+' 项需要处理':issues?'需要你确认':'检查通过'
 const required=new Set(rows.flatMap(p=>p.requires.filter(r=>r.id&&!r.optional).map(r=>r.id)))
 const roots=rows.filter(p=>!required.has(p.mod))
 return `<div class="reviewStrip ${blocked||issues?'caution':''}">${icon(blocked?'CircleAlert':issues?'ShieldAlert':'CircleCheck',21)}<b>${text}</b><span>${list.length} 个包　·　拟新增 ${added} 个文件${size?' · '+bytes(size):''}</span></div>`+
  dependencyTree(rows[0]?.game,roots.length?roots:rows,[],rows)
}
function conflictHelp(view){
 if(!view.conflictPath)return ''
 const owner=pack(view.conflictKey)
 return `<div class="collisionHelp">${owner?.installed?'停用后仍保留目标路径。核对旧版后，可从已安装页卸载。':owner?'同批安装包使用相同路径，请分别预览，只选其一。':'该路径不属于 ModDeck 管理，请通过原管理器核对来源。'}
 ${owner?.installed?btn('manage','查看已安装','Boxes','tinted',owner.game):!owner?btn('show','打开游戏目录','FolderOpen','ghost',pack(view.key).game):''}</div>`
}
