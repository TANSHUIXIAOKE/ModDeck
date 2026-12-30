'use strict'
const presetsFor=id=>(db.loadouts||[]).filter(x=>x.game===id)
function managedTools(g,list){
 if(!g.rule.folder)return ''
 if(!list.length)return `<div class="row wrap">${journeyBtn('list','安装任务与记录','History','',g.id)}${journeyBtn('prefs','游戏偏好','SlidersHorizontal','ghost',g.id)}${presetsFor(g.id).length?flowBtn('profiles','配置方案','SlidersHorizontal','tinted',g.id):''}</div>`
 const active=new Set(list.filter(p=>p.enabled).map(p=>p.key))
 const saved=presetsFor(g.id).find(x=>x.enabled.length===active.size&&x.enabled.every(k=>active.has(k)))
 const obsolete=list.some(p=>p.build!==g.build)
 return `<div class="managedTools row wrap"><span class="taskSymbol">${icon('Layers',20)}</span>
 <div class="grow"><strong>${esc(saved?'方案 · '+saved.name:active.size?'当前组合':'全部停用')}</strong>
 <p>已启用 ${active.size} / ${list.length} 项${obsolete?'　<span class="amber">游戏已更新，建议检查</span>':''}</p></div>
 ${journeyBtn('list','任务与记录','History','ghost',g.id)}${journeyBtn('prefs','偏好','SlidersHorizontal','ghost',g.id)}${flowBtn('health','检查文件','ShieldCheck','',g.id)}${flowBtn('profiles','配置方案','SlidersHorizontal','tinted',g.id)}</div>`
}
function profileList(id){
 const list=presetsFor(id),active=installs(byId(id)).filter(x=>x.enabled)
 const line=(key,name,detail,action,allowDelete=false)=>`<div class="row flowLine"><div class="grow"><b>${esc(name)}</b><p>${esc(detail)}</p></div>
 ${allowDelete?flowBtn('delete','','Trash2','bare',key,'删除方案'):''}${flowBtn('switch',action,'ChevronRight','',key)}</div>`
 const entries=list.map(p=>{
   const missing=p.enabled.filter(k=>!pack(k)?.installed).length
   const match=!missing&&active.length===p.enabled.length&&active.every(x=>p.enabled.includes(x.key))
   return line(p.id,p.name,missing?missing+' 项已卸载，请重新建方案':'启用 '+p.enabled.length+' 项'+(match?' · 正在使用':''),'预览切换',true)
 }).join('')
 modal('配置方案 · '+title(byId(id)),`<p>按玩法保存启用组合，不复制模组文件。切换前会检查前置和冲突。</p>
 ${entries||'<div class="profileTip">还没有方案。可以先把当前组合保存为「日常游玩」。</div>'}
 ${active.length?line('off','全部停用','仅停用 ModDeck 管理的模组','预览停用'):''}
 ${db.undoGames?.includes(id)?line('undo','撤回上次切换','恢复上一次的启用组合，不改变存档','预览撤回'):''}`,
 btn('dismiss','完成')+(installs(byId(id)).length?flowBtn('new','新建方案','Plus','primary',id):''))
}
function newProfile(id){
 modal('新建方案',`<label class="presetName">方案名称<input id="presetName" maxlength="32" autocomplete="off" placeholder="例如　日常游玩"></label>
 <p>勾选这套方案要启用的模组和前置。保存后不会立即切换。</p>
 ${installs(byId(id)).map(p=>`<label class="row flowLine"><input type="checkbox" name="presetItem" value="${esc(p.key)}" ${p.enabled?'checked':''}><span class="grow">${esc(p.name)} <small>${esc(p.version)}</small></span>${p.requires.some(r=>!r.optional)?pill('有前置','purple'):''}</label>`).join('')}`,
 flowBtn('profiles','返回','','',id)+flowBtn('save','保存方案','Check','primary',id))
 $('#presetName').focus()
}
async function profilePreview(preset){
 const id=game
 modal('检查切换条件',empty('LoaderCircle','正在核对文件和前置…','此操作不会修改游戏文件。'))
 const body=$('dialog .modalbody')
 const back=flowBtn('profiles','返回方案','','',id)
 let view
 try{view=await rpc('previewSwitch',{game:id,preset})}
 catch(e){
   if(dia.open&&body.isConnected)modal('暂时无法切换',`<p class="amber">${esc(e.message)}</p>`,back+flowBtn('health','检查文件','ShieldCheck','tinted',id))
   return
 }
 if(!dia.open||!body.isConnected)return
 const group=(keys,on)=>keys.map(k=>`<div class="row flowLine">${pill(on?'启用':'停用',on?'green':'gold')}<b class="grow">${esc(pack(k)?.name)}</b></div>`).join('')
 const changed=view.enable.length+view.disable.length
 modal('切换预览 · '+view.name,changed?`<p>请先退出游戏并备份存档。仅移动下列已管理的文件。</p>
 ${group(view.disable,false)}${group(view.enable,true)}
 ${view.notes.map(t=>`<p class="amber">${esc(t)}</p>`).join('')}
 ${view.notes.length?'<label class="row consent"><input type="checkbox" id="reviewed">已核对前置条件和版本。</label>':''}
 ${view.code?'<label class="row consent"><input type="checkbox" id="trust">将启用可执行代码。我已核实来源、兼容性并信任这些文件。</label>':''}`:'<p>当前启用组合与这套方案相同，无需切换。</p>',
 back+(changed?flowBtn('apply','确认切换 '+changed+' 项','Check','primary',view.ticket):''))
}
async function verifyFiles(id){
 modal('检查文件',empty('LoaderCircle','正在核对文件…','只读取已管理的文件并核对前置条件。'))
 const body=$('dialog .modalbody')
 let report
 try{report=await rpc('health',{game:id})}
 catch(e){if(body.isConnected&&dia.open)modal('检查未完成','<p class="amber">'+esc(e.message)+'</p>',btn('dismiss','返回'));return}
 if(!dia.open||!body.isConnected)return
 db=report.state
 render()
 const rows=report.rows.sort((a,b)=>b.issues.length-a.issues.length)
 const n=rows.filter(r=>r.issues.length).length
 modal('检查结果 · '+title(byId(id)),`<div class="reviewStrip ${n?'caution':''}" id="healthResult">${icon(n?'CircleAlert':'CircleCheck',20)}
 <b>${n?n+' 项需要核对':'未发现异常'}</b><span>${rows.length} 个模组　·　清单共 ${rows.reduce((t,r)=>t+r.files,0)} 个文件</span></div>
 <p>本次仅检查文件、游戏版本和已知前置。游戏内效果仍需实际验证。</p>
 ${rows.map(r=>`<div class="row flowLine">${icon(r.issues.length?'TriangleAlert':'FileCheck')}<div class="grow"><b>${esc(r.name)}</b>${r.issues.map(t=>`<p class="amber">${esc(t)}</p>`).join('')}</div>${btn('packMenu','详情','ChevronRight','ghost',r.key)}</div>`).join('')}`,
 btn('show','游戏目录','FolderOpen','ghost',id)+btn('dismiss','完成','','primary'))
}
async function flowAction(a,v){
 switch(a){
 case 'ignore':dismissedFiles.add(v);paintRecent();return
 case 'receive':return receiveRecent(v)
 case 'receiveFor':return receiveRecent(dia.dataset.recent,v)
 case 'autoInbox':db=await rpc('autoInbox');seenAt=0;render();return
 case 'focus':return showBrowserTask()
 case 'talk':chatId='general';return nav('ai')
 case 'resume':return resumeBrowser()
 case 'health':return verifyFiles(v)
 case 'profiles':return profileList(v)
 case 'new':return newProfile(v)
 case 'save':{
   const name=$('#presetName').value.trim()
   if(!name)throw Error('请填写方案名称。')
   db=await rpc('saveLoadout',{game:v,name,enabled:$$('input[name=presetItem]:checked').map(i=>i.value)})
   render();return profileList(v)
 }
 case 'delete':return confirmDialog('删除方案','将删除这套方案，当前启用状态和文件都会保留。','删除',async()=>{
   db=await rpc('deleteLoadout',{game,preset:v});render();profileList(game)
 })
 case 'switch':return profilePreview(v)
 case 'apply':{
   if($('#reviewed')&&!$('#reviewed').checked)throw Error('请先核对前置条件和版本。')
   if($('#trust')&&!$('#trust').checked)throw Error('请先核实并确认文件来源。')
   const data={game,ticket:v,reviewed:!!$('#reviewed')?.checked,trusted:!!$('#trust')?.checked}
   modal('正在切换','<p>重新核对文件并应用方案。请稍候。</p>')
   try{db=await rpc('applySwitch',data)}
   catch(e){modal('切换未完成','<p class="amber">'+esc(e.message)+'</p>',flowBtn('profiles','返回方案','','',data.game)+flowBtn('health','检查文件','ShieldCheck','tinted',data.game));return}
   nav('manage',data.game);toast('已切换启用组合。');return
 }
 }
}
