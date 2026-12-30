'use strict'
const tasksFor=id=>(db.tasks||[]).filter(t=>!id||t.game===id)
const taskNames={resolve:'待核对版本',download:'待接收文件',review:'待确认安装',repair:'需要处理'}
const opNames={install:'安装',replace:'切换版本',uninstall:'卸载',enable:'启用',disable:'停用',switch:'切换方案',undoSwitch:'撤回切换'}
const journeyBtn=(a,label,i='',style='',v='',tip='')=>btn('job-'+a,label,i,style,v,tip)
const localDate=at=>new Date(at).toLocaleString('zh-CN',{month:'short',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false})
const jobTitle=t=>pack(t.main)?.name||'Nexus #'+t.mod
const activeJob=t=>db.resume?.game===t.game&&(db.resume.install.includes(t.main)||t.items.some(f=>f.key===db.resume.ticket))
function taskCard(t,compact=false){
 const main=pack(t.main),g=byId(t.game)
 const received=t.items.filter(f=>pack(f.key)?.cached).length
 const total=t.items.length,waiting=activeJob(t)
 const stage=!total?0:received<total?1:2
 const label=waiting?'等待浏览器':stage===1?taskNames.download:stage===2&&t.phase==='download'?taskNames.review:taskNames[t.phase]
 const status=total?'已下载 '+received+' / '+total+' 项':'尚未选择文件'
 const cost=countBytes(t.items.map(f=>pack(f.key)).filter(p=>p&&!p.cached))
 return `<section class="journeyCard" data-task="${esc(t.id)}">
 <div class="row wrap"><span class="taskSymbol">${icon(stage===2?'PackagePlus':'ArrowDownToLine',20)}</span>
 <div class="grow"><b>${esc(jobTitle(t))}</b><p>${esc(g?.rule.title||'游戏已移出')} · ${label} · ${status}${cost?' · 待下载 '+bytes(cost):''}</p></div>
 ${!compact&&!waiting?journeyBtn('drop','移除任务','X','ghost',t.id):''}
 ${g?journeyBtn('go',waiting?'查看下载':stage===0?'继续解析':stage===1?'继续下载':t.phase==='repair'?'继续排查':'继续安装','ArrowRight','tinted',t.id):''}</div>
 ${!compact?`<div class="milestones">${['核对版本','接收文件','检查安装','完成'].map((s,i)=>`<span class="${i<stage?'done':i===stage?'now':''}">${s}</span>`).join('')}</div>
 <details><summary>任务详情 · ${esc(localDate(t.at))}</summary>${t.items.map(f=>`<p>${esc(pack(f.key)?.name||'文件已移除')} · ${pack(f.key)?.cached?'已下载':'待下载'}</p>`).join('')}
 <p>只恢复目标和文件选择。重新核对游戏、文件及前置后，再由你确认安装。</p></details>`:''}</section>`
}
function taskShelf(id){
 const all=tasksFor(id)
 if(!all.length)return ''
 const pending=all.find(t=>!activeJob(t))
 if(!pending)return ''
 return `<div class="taskShelf">${taskCard(pending,true)}${journeyBtn('list','安装任务 · '+all.length,'History','ghost',id||'')}</div>`
}
function showTasks(id=''){
 const list=tasksFor(id)
 const history=(db.history||[]).filter(h=>!id||h.game===id)
 const recent=history.map((h,index)=>{
    const installed=h.keys.map(pack).filter(p=>p?.installed)
    const latest=history.find(x=>x.game===h.game)===h
    const undo=byId(h.game)&&latest&&h.kind==='install'&&installed.length===h.keys.length&&installed.every(p=>p.enabled)
    const back=byId(h.game)&&latest&&h.kind==='replace'&&pack(h.keys[0])?.cached&&pack(h.keys[1])?.enabled
    return `<div class="opEntry row wrap"><div class="grow"><b>${opNames[h.kind]} · ${h.names.map(esc).join(h.kind==='replace'?' → ':'、')}</b>
    <p>${esc(byId(h.game)?.rule.title||'已移出的游戏')} · ${esc(localDate(h.at))}</p></div>
    ${undo?journeyBtn('undo','撤回安装','History','',h.id):back?journeyBtn('swap','切回上一版','History','',h.keys[1]+'/'+h.keys[0]):''}</div>`
 }).join('')
 modal(id?'安装任务 · '+byId(id).rule.title:'安装任务与记录',
  `<div class="jobLog">${list.map(t=>taskCard(t)).join('')||'<p>没有待继续的安装任务。</p>'}
  <div class="row between"><h3>操作记录</h3>${history.length?journeyBtn('clear','清空记录','Trash2','ghost',id):''}</div>
  ${recent||'<p>安装、停用和切换版本后，会在这里留下记录。</p>'}</div>`,
  (id?journeyBtn('prefs','游戏偏好','SlidersHorizontal','',id):'')+btn('dismiss','关闭'),true)
}
async function trackTask(sel,items,phase,mod=0){
 const main=items.at(-1)
 const {journey,state}=await rpc('track',{game:sel,phase,mod:main?main.mod:mod,main:main?.key||'',keys:items.map(p=>p.key)})
 db=state
 return journey
}
async function continueTask(id){
 const task=db.tasks.find(t=>t.id===id)
 if(!task)throw Error('任务已结束。')
 if(activeJob(task))return showBrowserTask()
 if(transfers||db.resume)throw Error('请先完成或结束当前网页接收。')
 const op=dia.open?$('dialog .modalbody'):null
 const {journey,state}=await rpc('resumeTask',{game:task.game,key:id})
 if(op&&(!op.isConnected||!dia.open))return
 db=state
 const items=journey.items.map(f=>pack(f.key)).filter(p=>!p.installed)
 if(!items.length)return resolve(journey.mod,'',task.game,false)
 if(items.some(p=>!p.cached))return getAndInstall(items,false)
 return installLocal(items,false)
}
function primaryOf(items){
 const required=new Set(items.flatMap(p=>p.requires.filter(d=>!d.optional&&d.id>0).map(d=>d.id)))
 return items.findLast(p=>!required.has(p.mod)&&!(p.game==='2054970'&&[8,30].includes(p.mod)))||items.at(-1)
}
function withMainLast(items,main=primaryOf(items)){
 return [...new Map(items.filter(p=>p.key!==main.key).map(p=>[p.key,p])).values(),main]
}
function setupPreference(id){
 const saved=db.preferences?.[id]||{}
 modal('游戏偏好 · '+byId(id).rule.title,`<p>只对这款游戏生效。记录加密保存在本机，可随时清除。</p>
 <label class="field">安装偏好（可选）<input id="jobNote" maxlength="200" value="${esc(saved.note||'')}" placeholder="例如，优先中文，保留原版按键"></label>
 <label class="row consent"><input type="checkbox" id="jobShare" ${saved.share?'checked':''}>在这款游戏的模型对话中自动附上这条偏好</label>
 <p>试装前会把偏好填入补充框，可以修改或删除。普通本地安装不会联系模型。</p>
 <label class="field">每个相关磁盘至少保留多少 GiB<input type="number" min="0" max="4096" id="jobSpace" value="${saved.reserve||0}"></label>
 <p>0 表示不设预留。按已知大小检查下载、暂存和安装，系统浏览器自己保存的文件不受控制。</p>`,
 journeyBtn('reset','清除偏好','Trash2','ghost',id)+btn('dismiss','取消')+journeyBtn('save','保存','Check','primary',id))
}
function versionChoices(p){
 return db.packs.filter(other=>other.game===p.game&&other.key!==p.key&&other.cached&&!other.installed&&other.hash!==p.hash&&(
   p.mod>0&&other.mod===p.mod&&p.file>0&&other.file>0&&p.file!==other.file||
   p.projectId&&p.projectId===other.projectId))
}
function versions(p){
 const choices=versionChoices(p)
 modal('切换版本 · '+p.name,`<div class="row wrap">${pill('当前版本 · '+(p.version||p.filename),'green')}</div>
 <p>可换到同一模组或创作项目的已下载版本。会先核对原文件，在临时目录试装，再显示差异。原安装包会保留。</p>
 ${choices.map(next=>`<div class="opEntry row wrap"><div class="grow"><b>${esc(next.version||next.name)}</b><p>${esc(next.filename)} · ${bytes(next.size)}</p></div>
 ${journeyBtn('swap','预览切换','GitBranch','tinted',p.key+'/'+next.key)}</div>`).join('')||'<p>没有其他已下载版本。可以从“前置与版本”选择另一个主文件，点“依次下载”，完成后回到这里。</p>'}`,
 btn('dismiss','关闭')+(p.mod&&byId(p.game).rule.nexus?btn('resolveAt','前置与版本','Download','',p.game+'/'+p.mod):''),true)
}
async function previewVersion(value){
 const [before,after]=value.split('/'),old=pack(before),next=pack(after)
 const op=$('dialog .modalbody')
 const result=await rpc('previewVersion',{game:old.game,key:before,next:after})
 if(!dia.open||!op.isConnected)return
 const pathSet=new Set(result.files.map(f=>f.path.toLowerCase()))
 const removed=old.files.filter(f=>!pathSet.has(f.path.toLowerCase()))
 modal('切换版本 · '+old.name,`<div class="reviewStrip">${icon('CheckCheck')} <b>试装通过</b> ${esc(old.version||old.filename)} → ${esc(next.version||next.filename)}</div>
 <p>撤下当前版本的 ${old.files.length} 个文件，部署所选版本的 ${result.files.length} 个文件。两个安装包都将保留。原有配置方案仍引用原版本。</p>
 ${removed.length?`<details><summary>新版本不再提供的文件 · ${removed.length}</summary><div class="path">${removed.map(f=>esc(f.path)).join('<br>')}</div></details>`:''}
 ${renderPreview(result)}
 <label class="row consent"><input type="checkbox" id="reviewed">已核对版本、依赖和文件差异，游戏已退出</label>
 ${result.code?'<label class="row consent"><input type="checkbox" id="trust">我信任所选版本的脚本和插件</label>':''}`,
 btn('dismiss','取消')+journeyBtn('apply','确认切换','Check','primary',old.game+'/'+result.ticket),true)
}

const howButton=(p,style='ghost',label='怎么用')=>journeyBtn('usage',label,'CircleHelp',style,p.key)
function receiptButtons(keys){
 const list=keys.map(pack).filter(p=>p?.installed)
 if(!list.length)return ''
 const p=primaryOf(list)
 return howButton(p,'tinted tinyHow','查看用法')
}
function newestInstall(g){
 const entry=db.history?.find(h=>h.game===g.id)
 if(!entry||!['install','replace'].includes(entry.kind))return ''
 const items=entry.keys.map(pack).filter(p=>p?.installed&&p.enabled)
 const p=primaryOf(items)
 if(!p)return ''
 return `<div class="firstRun row wrap"><span>${icon('CheckCheck',21)}</span><div class="grow"><strong>${esc(p.name)} 已安装</strong>
 <p>${items.length>1?'含前置共 '+items.length+' 项 · ':''}查看启用步骤、按键和作者说明</p></div>${howButton(p,'tinted','查看用法')}</div>`
}
const translations={'Warp to Map Icon':'传送到地图图标','Warp to Active Quest':'传送到当前任务目标'}
function bindingText(b,data){
 if(b.action==='Warp to Map Icon'&&/hovered map icon/i.test(data.packageDescription))return '打开地图，将光标移到目标图标上，再按键传送'
 return Object.hasOwn(translations,b.action)?translations[b.action]:b.action
}
function usageBody(p,data){
 const g=byId(p.game)
 const excerpt=(label,text,open=false)=>text?`<details class="sourceNotes" ${open?'open':''}><summary>${esc(label)}</summary><pre>${esc(text)}</pre></details>`:''
 const linked=p.mod>0&&g.rule.nexus
 const controls=data.controls.filter(x=>x&&!x.startsWith('##'))
 return `<section class="usage">
 <div class="row wrap">${pill(p.enabled?'已启用':'已停用',p.enabled?'green':'gold')}${pill(g.rule.label,'purple')}<small>${esc(p.version)}</small></div>
 <div class="row between howHeading"><h3>开始使用</h3>
 ${db.prefs.model&&(data.readme||data.author||data.notes||data.packageDescription||controls.length)?journeyBtn('explainOpen','用中文解释','Sparkles','tinted'):''}</div>
 <details class="sourceNotes" id="guideShare" hidden><summary>核对将发送的资料</summary>
 <p class="usageHint">只把下方资料发给 ${esc(db.prefs.model)}，可能产生费用。中文解释仅供参考，请核对作者原文。</p>
 <pre id="guideMaterial">${esc(data.material)}</pre>${journeyBtn('explain','发送并整理','Sparkles','primary',p.key)}</details>
 <pre id="guideAnswer" hidden></pre>
 ${data.steps.map(step=>`<p>${esc(step)}</p>`).join('')}
 ${data.panel?`<p>在 REFramework 的脚本界面中找 <strong>${esc(data.panel)}</strong>，可在该面板核对设置。</p>`:''}
 ${data.changed?'<p class="amber">部分已安装脚本发生变化，已跳过这些文件。请先检查文件。</p>':''}
 ${data.bindings.length?`<div class="keyPanel"><div class="row between"><b>默认按键</b><small>来自包内脚本文本</small></div>
 ${data.bindings.map(b=>`<div class="row keyLine"><kbd>${esc(b.key)}</kbd><div class="grow"><b>${esc(bindingText(b,data))}</b>${Object.hasOwn(translations,b.action)?`<small>${esc(b.action)}</small>`:''}</div></div>`).join('')}
 <p>这是脚本里的默认值。已改键时以游戏内设置为准。</p></div>`:''}
 ${controls.length?`<details><summary>脚本中的菜单和设置名称</summary><div class="row wrap">${controls.map(c=>pill(c)).join('')}</div></details>`:''}
 ${!data.readme&&!data.author&&!data.notes&&!data.bindings.length?'<p class="usageHint">没有找到明确的操作说明或默认按键。请核对作者原文与当前版本。</p>':''}
 ${excerpt('包内说明 · README',data.readme,true)}
 ${excerpt('N 站作者说明摘录 · 可能对应其他版本',data.author,!data.readme)}
 ${excerpt('当前文件的版本备注',data.notes)}
 ${excerpt('包内简介 · modinfo.ini',data.packageDescription,!data.readme&&!data.author)}
 <p class="usageHint">以上资料来自游戏规则和本机可用的模组文本。查看说明不会执行脚本。${linked?'点“更新作者说明”会按游戏和模组编号查询 N 站公开页面。':''}</p>
 </section>`
}
async function showUsage(key,refresh=false){
 const p=pack(key),g=byId(p.game)
 if(!p.installed||!g)throw Error('该模组已卸载或游戏已移出。')
 if(!refresh)modal('怎么用 · '+p.name,empty('LoaderCircle','正在读取本机说明…','不会执行模组'))
 const op=$('dialog .modalbody')
 if(refresh)db=await rpc('refreshUsage',{game:p.game,key})
 const data=await rpc('usage',{game:p.game,key})
 if(!op.isConnected||!dia.open)return
 modal('怎么用 · '+p.name,usageBody(p,data),
 (p.mod>0&&g.rule.nexus?link(nxLink(g,p.mod),'作者原页')+journeyBtn('refresh','更新作者说明','RefreshCw','',key):'')+
 (p.mod||p.projectId?journeyBtn('versions','切换版本','GitBranch','ghost',key):'')+btn('dismiss','知道了','Check','primary'),true)
}
function usageQuestion(t,id,msg){
 if(!/(怎么用|怎么(使)?用|如何使用|用法|使用方法|使用说明|怎么看按键|按什么键|快捷键|热键|按哪个键|怎么打开|how (do i|to) use|hotkeys?)/i.test(msg))return null
 if(/下载|找个|推荐|卸载|报错|失效|不生效|不要|不用|为什么|找不到|不能|不想|怎么改|修改|冲突/.test(msg))return null
 const list=db.packs.filter(p=>p.installed&&byId(p.game)&&(id==='general'||id===p.game))
 const named=list.filter(p=>p.name.length>=3&&msg.toLowerCase().includes(p.name.toLowerCase()))
 if(named.length===1)return named[0]
 const last=t.turns.at(-1)
 if(!/^(?:请问|请|那|所以|刚才|刚刚|这个|它|装好|装完|安装好|安装完|怎么用|如何使用|查看用法|快捷键|热键|按什么键|按哪个键|默认按键|使用说明|how (do i|to) use (it|this))/i.test(msg))return null
 const found=last?.inventory?.groups?.flatMap(g=>g.rows.filter(r=>r.key))
 const keys=last?.receiptKeys||(last?.guide?[last.guide]:found?.length===1?[found[0].key]:null)
 if(keys)return primaryOf(list.filter(p=>keys.includes(p.key)))
 if(!last&&/刚才|刚刚|装好|装完|安装好|安装完/.test(msg)){
    const entry=db.history?.find(h=>(id==='general'||h.game===id)&&['install','replace'].includes(h.kind))
    if(entry)return primaryOf(list.filter(p=>entry.keys.includes(p.key)))
 }
 return null
}
async function answerUsage(t,id,msg,p){
 const data=await rpc('usage',{game:p.game,key:p.key})
 const lines=['「'+p.name+'」的本机使用说明',...data.steps]
 if(p.enabled&&data.panel)lines.push('在 REFramework 的脚本界面找「'+data.panel+'」。')
 if(p.enabled&&data.bindings.length){
   lines.push('脚本里的默认按键如下。改过键的话，以游戏内设置为准。')
   for(const b of data.bindings)lines.push(b.key+'　'+bindingText(b,data))
 }else if(p.enabled){
   const snippet=data.readme||data.author||data.notes
   lines.push(snippet?'可以展开下面的完整用法，查看作者说明。':'暂未找到明确的按键说明。')
 }
 t.turns.push({user:msg,guide:p.key,reply:{answer:lines.join('\n'),picks:[]}})
 t.draft='';t.error=''
 if(page==='ai'&&chatId===id)render()
}
async function journeyAction(action,value){
 switch(action){
 case 'list':return showTasks(value)
 case 'go':return continueTask(value)
 case 'drop':db=await rpc('forgetTask',{key:value});render();return showTasks()
 case 'prefs':return setupPreference(value)
 case 'save':case 'reset':{
   const reset=action==='reset',reserve=reset?0:Number($('#jobSpace').value)
   if(!Number.isInteger(reserve)||reserve<0||reserve>4096)throw Error('请填写 0 到 4096 之间的整数。')
   db=await rpc('remember',{game:value,note:reset?'':$('#jobNote').value,reserve,share:!reset&&$('#jobShare').checked})
   dia.close();render();toast(reset?'偏好已清除':'已保存本游戏偏好');return
 }
 case 'clear':return confirmDialog('清空操作记录','只清除所选范围内的记录，已安装的文件不变。清空后，无法从记录撤回安装。','清空',async()=>{db=await rpc('clearHistory',{game:value});render();showTasks(value)})
 case 'undo':{
   const op=db.history.find(x=>x.id===value)
   return confirmDialog('撤回安装','将卸载本次新增的「'+op.names.join('、')+'」。保留原安装包，已修改的文件会阻止撤回。','确认撤回',async()=>{
      db=await rpc('undoInstall',{game:op.game,key:value});nav('manage',op.game);toast('已撤回安装，原包仍在待安装列表。')
   })
 }
 case 'usage':return showUsage(value)
 case 'explainOpen':{
   const box=$('#guideShare')
   box.hidden=false;box.open=true
   box.scrollIntoView({block:'nearest'});return
 }
 case 'explain':{
   const op=$('dialog .modalbody')
   const material=$('#guideMaterial').textContent
   let answer
   try{answer=await rpc('explainUsage',{game:pack(value).game,key:value,material})}
   catch(e){if(!op.isConnected||!dia.open)return;throw e}
   if(op.isConnected&&dia.open){
     $('#guideAnswer').textContent=answer
     $('#guideAnswer').hidden=false
     $('#guideShare').open=false
     $('#guideAnswer').scrollIntoView({block:'nearest'})
   }
   return
 }
 case 'refresh':return showUsage(value,true)
 case 'versions':return versions(pack(value))
 case 'swap':return previewVersion(value)
 case 'apply':{
   const [sel,ticket]=value.split('/')
   db=await rpc('applyVersion',{game:sel,ticket,reviewed:$('#reviewed').checked,trusted:!!$('#trust')?.checked})
   nav('manage',sel);toast('版本已切换，可在操作记录中切回。');return
 }
 case 'fill':{
   const [sel,id]=value.split('/')
   return fillDependency(sel,Number(id),preview.map(x=>pack(x.key)),handoff)
 }
 }
}
async function fillDependency(sel,id,items,origin){
 if(!items.length||items.some(p=>!p||!p.cached||p.installed||p.game!==sel)||!Number.isSafeInteger(id)||id<1)throw Error('安装内容已变化，请重新检查。')
 if(items.length>=20)throw Error('这组安装包较多，请分批核对前置。')
 const carry=withMainLast(items)
 await trackTask(sel,carry,'repair')
 return resolve(id,'',sel,true,origin,carry)
}
