'use strict'
// Determine the required files before queuing anything. Never pick between
// multiple versions or silently install an optional file.
function quickSelection(plan,packs,ready,manual=null){
 const files=[],missing=[]
 const required=plan.nodes.filter(n=>!n.optional)
 const main=required.find(n=>n.main)
 if(!main)return {reason:'没有可安装的主模组，请核对分级、发布状态和原页。'}
 if(!manual&&plan.warnings.length)return {reason:'有关联条件需要核对，请确认下方说明和版本。'}
 for(const n of plan.nodes){
   const chosen=manual?.get(n.modId)
   if(n.optional&&!chosen)continue
   if(n.external){
     if(!manual)return {reason:'有站外依赖，请先按作者要求核对。'}
     continue
   }
   const existing=packs.filter(p=>p.game===plan.game&&p.mod===n.modId)
   const installed=existing.find(p=>p.installed)
   const loader=plan.game==='2054970'&&n.modId===8&&ready
   if(installed||loader){
     if(n.main||installed&&!installed.enabled)return {manage:true,reason:n.name+(installed&&!installed.enabled?' 已停用，请在管理页启用。':' 已安装或已检测到框架文件。')}
     continue
   }
   if(plan.game==='2054970'&&n.modId===1)return {reason:'Fluffy 是独立管理工具，需先按作者说明配置。'}
   const options=n.files.filter(f=>f.category===1)
   const cached=existing.filter(p=>p.cached)
   const reusable=cached.length===1?n.files.find(f=>f.fileId===cached[0].file&&f.category===1):null
   let file=chosen?n.files.find(f=>f.fileId===chosen):reusable
   if(!file&&!manual&&options.length===1&&cached.length===0)file=options[0]
   if(!file){
     if(manual&&!n.main&&!n.files.length)continue
     return {reason:'请勾选「'+n.name+'」并选择要安装的版本。'}
   }
   if(!manual&&(n.warning||n.notes&&n.notes.toLowerCase()!=='required'))return {reason:'请核对「'+n.name+'」的版本要求。'}
   if(!['VERIFIED','SCAN_PASSED','MANUAL_VERIFICATION','PASSED'].includes(file.scan)||file.size<=0||file.size>1073741824)
     return {reason:'「'+n.name+'」的扫描状态或文件大小不符合要求，请查看作者原页。'}
   if(!/^(zip|rar|7z)$/i.test(file.ext)&&!existing.some(p=>p.cached&&p.file===file.fileId))
     return {reason:'该文件暂不能网页自动接收，请用原下载入口选择文件。'}
   files.push(file.fileId)
   if(!existing.some(p=>p.file===file.fileId))missing.push(file.fileId)
 }
 return {files,missing}
}
function quickButton(sel,id){
 const state=localState(sel,Number(id))
 if(sel==='2054970'&&state?.pending?.cached&&[30,1642].includes(Number(id)))
   return btn('quickPack','安装已下载版本','PackagePlus','primary',state.pending.key)
 if(state?.installed)return btn('manage','查看已安装','Boxes','tinted',sel)
 return byId(sel)?.rule.folder&&!(sel==='2054970'&&Number(id)===1)?btn('quickMod','一键安装','PackagePlus','primary',sel+'/'+id,'自动检查主文件和必需前置，按需下载和安装'):''
}
async function installPlan(requested,manual=null){
 const {plan,ticket,origin=null}=requested,sel=plan.game
 if(!byId(sel)?.rule.folder)throw Error('该游戏未适配本地安装。')
 const selected=quickSelection(plan,db.packs,byId(sel).ready,manual)
 if(selected.manage){nav('manage',sel);toast(selected.reason);return}
 if(selected.reason)throw Error(selected.reason)
 const {files,missing}=selected
 modal('一键安装',empty('LoaderCircle','正在核对清单和已下载的前置…','关闭此窗口可停止后续步骤。'))
 const op=$('dialog .modalbody')
 try{
   if(missing.length)db=await rpc('queue',{ticket,files:missing})
   if(!dia.open||!op.isConnected){sidebar();return}
   const items=files.map(file=>db.packs.find(p=>p.game===sel&&p.file===file))
   if(items.some(p=>!p||p.installed))throw Error('文件状态已变化，请重新检查模组中心。')
   const carry=(requested.carry||[]).map(x=>pack(x.key))
   if(carry.some(x=>!x||x.game!==sel||x.installed))throw Error('原安装任务已改变，请重新核对。')
   const mainId=plan.nodes.find(n=>n.main)?.modId
   const main=carry.at(-1)||items.find(x=>x.mod===mainId)||items.at(-1)
   return await getAndInstall(withMainLast([...items,...carry],main),!carry.length&&!manual&&!origin,origin)
 }catch(e){
   if(dia.open&&op.isConnected)modal('一键安装已暂停',`<p class="amber">${esc(e.message)}</p>`,btn('dismiss','返回')+btn('toqueue','模组中心','Download','primary',sel))
   else toast(e.message)
 }
}
async function getAndInstall(items,immediate=true,origin=null){
 if(transfers)throw Error('请先完成正在进行的下载。')
 const todo=items.filter(x=>!x.cached)
 if(!todo.length)return installLocal(items,immediate,null,origin)
 if(!db.resume){
   const op=dia.open?$('dialog .modalbody'):null
   await trackTask(items[0].game,items,'download')
   if(op&&(!dia.open||!op.isConnected))return
 }
 const keys=items.map(x=>x.key)
 if(todo.length===1&&todo[0].source==='GitHub'){
   scope=items[0].game;nav('queue',scope)
   await transfer(todo)
   if(page!=='queue'||!pack(todo[0].key)?.cached)return
   return installLocal(keys.map(pack),immediate,null,origin)
 }
 return runDirect(todo,{keys,immediate,origin})
}
function queueRequirements(item){
 const result=[],seen=new Set(),pool=db.packs.filter(x=>x.game===item.game&&(x.source==='Nexus Mods'||x.cached&&x.mod>0))
 function add(p){
   if(seen.has(p.key))return
   seen.add(p.key)
   if(seen.size>20)throw Error('前置过多，请在前置与下载页核对。')
   for(const dep of p.requires.filter(d=>d.id>0&&!d.optional)){
     if(p.game==='2054970'&&dep.id===8&&byId(p.game)?.ready)continue
     const candidates=pool.filter(x=>x.mod===dep.id)
     if(candidates.length===1&&!candidates[0].installed)add(candidates[0])
   }
   result.push(p)
 }
 add(item)
 return result
}
async function installLocal(items,immediate=true,branch=null,origin=branch?.origin||null){
 if(!items.length||items.some(p=>!p||p.installed||!p.cached||p.game!==items[0].game))throw Error('安装包状态已变化，请返回模组中心重新选择。')
 const sel=items[0].game
 const keys=items.map(p=>p.key)
 handoff=origin
 modal('一键安装',empty('LoaderCircle','正在检查安装路径、前置和文件冲突…','仅使用本机安装规则，不向模型发送消息。'))
 const op=$('dialog .modalbody')
 let r
 try{
   r=branch?{items:await rpc('recheck',{game:sel,ticket:branch.ticket,plan:branch.plan}),versions:branch.versions}:
     await rpc('quickPreview',{game:sel,keys})
   if(!op.isConnected||!dia.open)return
   preview=r.items
   if(!origin&&immediate&&r.immediate){
     db=await rpc('change',{op:'quick',game:sel,keys,ticket:preview[0].ticket})
     nav('manage',sel);toast('已安装「'+items[0].name+'」，可在这里停用或卸载。');return
   }
   const batch=withMainLast(preview.map(v=>pack(v.key)),items.at(-1))
   await trackTask(sel,batch,r.items.some(v=>v.error)||r.needs?.length?'repair':'review')
   if(!op.isConnected||!dia.open)return
   const missing=r.needs?.find(d=>!db.packs.some(x=>x.game===sel&&x.mod===d.id&&(x.installed||x.cached)))
   if(missing&&origin?.chat&&thread(origin.chat).search&&byId(sel).rule.nexus&&batch.length<20&&
       !preview.some(p=>p.conflictPath||p.error&&!/缺少 _ScriptCore|需要 REFramework/.test(p.error))){
     return await fillDependency(sel,missing.id,batch,origin)
   }
 }catch(e){
   if(op.isConnected&&dia.open)modal('安装已停止',`<p class="amber">${esc(e.message)}</p>`,btn('dismiss','关闭')+btn('preview','重新预览','RefreshCw','primary',keys[0]))
   else toast(e.message)
   return
 }
 const extras=r.items.filter(x=>!keys.includes(x.key))
 const failures=r.items.some(x=>x.error)
 let intro=extras.length?`<p class="verified">已合并缓存前置 · ${extras.map(x=>esc(x.name)).join('、')}</p>`:''
 if(r.versions.length){
   intro+=`<div class="localChoice"><b>请选择一个版本</b><div class="row wrap">${r.versions.map((name,i)=>btn('localVersion',name,'GitBranch',i+1===branch?.plan?'tinted':'',i+1)).join('')}</div></div>`
 }
 currentQuick={keys,versions:r.versions,ticket:preview[0].ticket,origin}
 showInstall(sel,null,intro,(origin?'助手安装':'一键安装')+(failures?' · 需要处理':' · 请确认'))
}
let currentQuick=null
function showScriptPlan(sel,html,code){
 const needReview=preview.some(p=>p.review?.length)
 const lines=preview.map(v=>{
   const item=pack(v.key)
   return `<div class="row planPart">${pill(item.mod===30?'前置':'模组',item.mod===30?'purple':'green')}
   <span class="grow">${esc(item.name)} ${item.version?' · '+esc(item.version):''}</span>
   <small>${v.files.length} 个文件</small>${item.mod?link(nxLink(byId(sel),item.mod),'原页'):''}</div>`
 }).join('')
 const all=preview.reduce((n,p)=>n+p.files.length,0)
 const size=preview.reduce((n,p)=>n+(p.installedBytes||0),0)
 const warnings=[...new Set(preview.flatMap(p=>p.review||[]))]
 modal('安装确认 · '+byId(sel).rule.title,`<div class="scriptPlan">
 <div class="reviewStrip">${icon('CheckCheck',20)}<b>已找到 REFramework 和 Hotkeys</b><span>将新增 ${all} 个文件 · ${bytes(size)}</span></div>
 ${lines}
 <details class="planDetails"><summary>查看文件去向、前置和作者说明</summary><div class="path">${esc(byId(sel).root)}</div>${html}</details>
 <p>请先退出游戏并备份存档。只新增清单内的文件，已有文件不会被覆盖。</p>
 ${warnings.map(t=>`<p class="amber">${esc(t)}</p>`).join('')}
 ${needReview?'<label class="row consent"><input type="checkbox" id="reviewed">已核对游戏、版本和前置要求</label>':''}
 ${code?'<label class="row consent"><input type="checkbox" id="trust">这些脚本会在游戏中运行，我已核实来源并信任它们</label>':''}
 </div>`,btn('dismiss','返回')+btn('diagnose','智能体试装','Sparkles','ghost',sel)+btn('install','确认安装 '+preview.length+' 项','Check','primary',sel),true)
}
function neededFiles(sel,extra=[]){
 const needed=new Map(),list=preview.map(x=>pack(x.key)).filter(Boolean)
 for(const gap of extra)needed.set(gap.id,gap.name)
 if(sel==='2054970'&&preview.some(x=>x.error.includes('需要 REFramework')))needed.set(8,'REFramework')
 if(sel==='2054970'&&preview.some(x=>x.error.includes('缺少 _ScriptCore')))needed.set(30,'_ScriptCore')
 for(const p of list)for(const d of p.requires)if(d.id>0&&!d.optional&&!list.some(x=>x.mod===d.id)&&
   !(sel==='2054970'&&d.id===8&&byId(sel).ready)&&!db.packs.some(x=>x.game===sel&&x.mod===d.id&&x.enabled))needed.set(d.id,d.name)
 if(!needed.size)return ''
 return `<div class="localChoice"><b>需要核对前置</b><div class="row wrap">${[...needed].map(([id,name])=>{
   const installed=db.packs.find(x=>x.game===sel&&x.mod===id&&x.installed)
   const ready=db.packs.filter(x=>x.game===sel&&x.mod===id&&!x.installed&&x.cached)
   if(!installed&&ready.length===1&&!list.some(x=>x.key===ready[0].key))return btn('quickHere','合并已下载的 '+name,'Layers','tinted')
   return installed?btn('manage','管理 '+name,'Boxes','tinted',sel):journeyBtn('fill','补齐 '+name+' 并继续','Download','tinted',sel+'/'+id)
 }).join('')}</div><p>将核对 N 站版本，接收后连同原来的包一起检查。网页授权仍由你完成。</p></div>`
}

