'use strict'
function renderPreview(p){
 const meta=pack(p.key)
 const note=[meta?.fileNotes,meta?.instructions,p.readme].filter(Boolean).join('\n\n')
 return `<div class="node"><div class="row between"><b>${esc(p.name)}</b>${meta?.mod?link(nxLink(byId(meta.game),meta.mod),'作者原页'):''}</div>
 ${p.error?`<p class="amber">${esc(p.error)}</p>${conflictHelp(p)}`:`<div class="row wrap">${pill(p.rule,'purple')}${pill(p.files.length+' 项新增','green')}</div>
 ${p.checks.map(t=>`<p class="verified">${esc(t)}</p>`).join('')}
 ${p.review.map(t=>`<p class="amber">待确认 · ${esc(t)}</p>`).join('')}
 <details ${p.files.length<=5?'open':''}><summary>包内文件 → 游戏目录 · ${p.files.length}</summary><div class="path">${p.files.map((f,i)=>`<div class="mapping"><span>${esc(p.inputs[i])}</span> → ${esc(f.path)}</div>`).join('')}</div></details>
 ${p.skipped.length?`<details><summary>不安装的文件 · ${p.skipped.length}</summary><p>${p.skipped.map(esc).join('<br>')}</p></details>`:''}`}
 ${note?`<details open><summary>安装说明摘录 · 请核对原文</summary><pre>${esc(note)}</pre></details>`:''}</div>`
}
let workState=null, selectedFile=0, workTimer=0, saving=null, writingMod=false, workPrompt='', workError='', workLast='',workStatus=''
const project=()=>workState?.project
const workBtn=(cmd,text,ic='',style='',v='',tip='')=>btn('work-'+cmd,text,ic,style,v,tip)
const workApi=(op,data={})=>rpc(['ask','guide'].includes(op)?'writeMod':'studio',{op,project:project()?.id??'',revision:project()?.revision??0,...data})
function studioDirty(){
 const f=project()?.files[selectedFile]
 return $('#editor')&&f&&$('#editor').value!==f.text.replace(/\r\n?/g,'\n')
}
function setStatus(s){workStatus=s;if($('#saveStatus'))$('#saveStatus').textContent=s}
function repaintStudio(){
 if(page!=='studio')return
 $('#view').innerHTML=studio()
 const chat=$('#workChat')
 if(chat)chat.scrollTop=chat.scrollHeight
}
async function loadStudio(id=''){
 workState=await workApi('load',{project:id})
 workError='';workPrompt='';workLast='';selectedFile=0;setStatus('已保存');repaintStudio()
}
async function studioSave(){
 clearTimeout(workTimer)
 if(saving)await saving
 if(!studioDirty())return
 const value=$('#editor').value
 const files=project().files.map((f,i)=>i===selectedFile?{path:f.path,text:value}:f)
 setStatus('保存中…')
 saving=workApi('edit',{files}).then(res=>{workState=res;setStatus('已保存')})
 try{await saving}finally{saving=null}
 if(studioDirty())await studioSave()
}
function studio(){
 if(!workState)return empty('LoaderCircle','正在读取加密项目…','')
 const p=project()
 if(studioMode==='start'||!p)return creatorHome()
 if(studioMode==='guide')return creatorProject(p)
 const f=p.files[selectedFile]||p.files[0],g=byId(p.game)
 const frozen=writingMod||p.proposed.length>0
 const supported=['2054970','413150'].includes(p.game)
 const provider={deepseek:'DeepSeek',openai:'OpenAI',custom:'自定义服务',local:'未连接'}[db.prefs.provider]
 return `<div class="workbar row between wrap">
 <div class="row"><label class="picker">${cover(g)}<select aria-label="选择项目" id="workProject" ${writingMod?'disabled':''}>${workState.projects.map(x=>`<option value="${x.id}" ${x.id===p.id?'selected':''}>${esc(x.name)}</option>`).join('')}</select>${icon('ChevronDown',15)}</label>
 ${workBtn('back','创作对话','Sparkles','tinted')+workBtn('history','','History','bare','','版本历史')+workBtn('new','','Plus','bare','','新建项目')}</div>
 <div class="row">${workBtn('check','检查','FileCheck')+workBtn('export','导出 ZIP','Download')+(supported?workBtn('pack','打包预览','PackagePlus','primary'):'')}</div></div>
 <div class="desk"><div class="sources"><div class="row between"><b>项目文件</b>${workBtn('add','','Plus','bare','','添加文本文件')}</div>
 <div class="filelist">${projectTree(p)}</div>
 <div class="sourceMeta">${g?esc(g.rule.title):'未安装'}<br>${esc(p.edited)}<br>${p.files.length} 个文件</div></div>
 <div class="codepane"><div class="row filehead"><div class="grow" title="${esc(f.path)}">${esc(f.path)}</div>${workBtn('undo','','History','bare','','撤销 / 恢复上次保存')+workBtn('save','','Save','bare','','保存 · Ctrl S')+workBtn('delete','','Trash2','bare','','删除当前文件')}</div>
 <div class="editarea"><div class="numbers" id="numbers">${lineNums(f.text)}</div><textarea spellcheck="false" autocomplete="off" aria-label="代码编辑器" wrap="off" id="editor" ${frozen?'readonly':''}>${esc(f.text).replace(/^\n/,'\n\n')}</textarea></div>
 <div class="row between statusbar"><span id="saveStatus">${frozen?'只读 · 等待处理':esc(workStatus||'已保存')}</span><span>${esc(f.path.split('.').pop().toUpperCase())} · UTF-8</span></div></div>
 <div class="workside"><div class="row between bothead"><b class="row">${icon('Sparkles',18)} 创作助手</b>${btn('nav',db.prefs.model?provider:'设置接口','Settings2','ghost','settings')}</div>
 <div id="workChat">${p.messages.length?p.messages.map(m=>`<div class="askbox">${esc(m.prompt)}</div><div class="response">${esc(m.reply)}</div>`).join(''):`<div class="introchat"><h3>一起制作这个模组</h3><p>告诉我想改什么，也可以先问实现思路。代码改动由你决定是否应用。</p>
 ${[supported?'给计时器增加暂停和继续按钮':'写一个最小可行的功能设计','检查项目里的问题和依赖','解释当前代码'].map(t=>workBtn('idea',t,'ArrowUpRight','suggest',t)).join('')}</div>`}
 ${writingMod?`<div class="askbox">${esc(workLast)}</div><p class="accent">正在等待模型回复…</p>`:''}
 ${workError?`<p class="amber">${esc(workError)}</p>`:''}</div>
 ${p.proposed.length?`<div class="proposal"><b>待审核 · ${p.proposed.length} 个文件</b><p>查看差异，再选择要应用的文件。</p><div class="row">${workBtn('diff','查看修改','GitBranch','primary')+workBtn('discard','放弃','','ghost')}</div></div>`:
 `<div class="composer"><textarea id="task" rows="3" maxlength="5000" placeholder="描述想法或修改要求…" ${writingMod?'disabled':''}>${esc(workPrompt)}</textarea><div class="row between">${workBtn('clear','','Trash2','bare','','清空对话')}<span>Ctrl + Enter</span>${writingMod?workBtn('stop','停止','Square'):workBtn('ask','发送','Send','primary')}</div></div>`}
 <div class="smallprint">发送给所选服务的内容包括项目文本、最近 6 轮对话和本次需求。请勿输入密钥。</div></div></div>`
}
function lineNums(s){return Array.from({length:s.split('\n').length},(_,i)=>i+1).join('\n')}
function newWork(v){
 const allowed=games().filter(g=>g.rule.folder)
 if(!allowed.length)return toast('请先扫描支持创作的游戏。')
 modal('新建模组项目',`<label class="field">项目名称<input id="workName" maxlength="45" placeholder="给模组起个名字"></label>
 <label class="field">目标游戏<select class="filepick" id="workGame">${allowed.map(g=>`<option value="${g.id}" ${g.id===v?'selected':''}>${esc(g.rule.title)} · ${g.id==='2054970'?'Lua 模板':'源码工程'}</option>`).join('')}</select></label>
 <p>Lua 模板可在本地检查语法并移交安装预览。星露谷台词包也可以预览安装。其他游戏的源码可导出到专用 SDK 中编译。对话页可在隔离环境试跑受支持的脚本。</p>`,btn('dismiss','返回')+workBtn('create','创建项目','Plus','primary'))
 $('#workName').focus()
}
function checkFiles(files){
 for(const file of files){
   try{
     if(/\.lua$/i.test(file.path))window.luaparse.parse(file.text,{luaVersion:'5.3'})
     if(/\.json$/i.test(file.path))JSON.parse(file.text)
     if(/\.xml$/i.test(file.path)&&new DOMParser().parseFromString(file.text,'application/xml').querySelector('parsererror'))throw Error('XML 结构不正确')
   }catch(e){throw Error(file.path+' · '+e.message)}
 }
}
function differences(before,after){
 const a=before.split('\n'),b=after.split('\n')
 let start=0,end=0
 while(start<a.length&&start<b.length&&a[start]===b[start])start++
 while(end<a.length-start&&end<b.length-start&&a[a.length-end-1]===b[b.length-end-1])end++
 const lines=(v,mark,cls)=>v.map(t=>`<span class="${cls}">${mark} ${esc(t)}</span>`).join('')
 return `<pre class="diff">${lines(a.slice(Math.max(0,start-2),start),' ','context')}${lines(a.slice(start,a.length-end),'−','minus')}${lines(b.slice(start,b.length-end),'+','plus')}${end?lines(b.slice(b.length-end,b.length-end+2),' ','context'):''}</pre>`
}
function showDiff(p){
 modal('审核代码修改',p.proposed.map((f,i)=>{
  const old=p.files.find(x=>x.path.toLowerCase()===f.path.toLowerCase())
  return `<div class="node"><label class="row"><input type="checkbox" class="acceptFile" value="${i}" checked>${pill(old?'编辑':'新增','purple')}${esc(f.path)}</label>${differences(old?.text||'',f.text)}</div>`
 }).join('')+'<p>未选中的建议将丢弃。确认只会更新项目文件，可撤销上一次保存。</p>',btn('dismiss','返回')+workBtn('apply','应用选中项','Check','primary'),true)
}

async function workAction(a,v){
 if(a==='stop'){cancelRun=true;activeTrial?.();fire('stopWriting');return}
 if(writingMod&&a!=='file')throw Error('请等待回复或点击停止。')
 await studioSave()
 const p=project(),f=p?.files[selectedFile]
 if(creatorActions.includes(a))return creatorAction(a,v)
 if(p?.proposed.length&&['add','delete','undo','ask','pack','save'].includes(a))throw Error('请先处理修改建议。')
 switch(a){
 case 'new':return newWork(v)
 case 'create':
  workState=await workApi('new',{game:$('#workGame').value,name:$('#workName').value})
  studioMode='editor';selectedFile=0;workPrompt='';workError='';dia.close();break
 case 'file':selectedFile=+v;break
 case 'save':setStatus('已保存');return
 case 'check':checkFiles(p.files);toast('检查完成 · Lua 5.3、JSON、XML 语法检查，不含游戏运行验证。');return
 case 'undo':workState=await workApi('undo');selectedFile=0;break
 case 'add':
  return modal('添加文件','<label class="field">相对路径<input id="newFile" placeholder="reframework/data/settings.json"></label><p>可添加 Lua、JSON、Markdown、TXT、INI、XML、TOML、LANG、CFG、C# 文本文件。</p>',btn('dismiss','返回')+workBtn('addFile','添加','Plus','primary'))
 case 'addFile':{
   const path=$('#newFile').value.trim()
   workState=await workApi('edit',{files:[...p.files,{path,text:path.endsWith('.json')?'{}':''}]})
   selectedFile=p.files.length;dia.close();break
 }
 case 'delete':
  if(p.files.length<2)throw Error('至少保留一个项目文件。')
  return confirmDialog('删除项目文件',f.path,'删除',async()=>{workState=await workApi('edit',{files:p.files.filter(file=>file!==f)});selectedFile=0;repaintStudio()})
 case 'clear':return confirmDialog('清空对话','清除当前项目的对话和未应用建议。已有文件保留。','清空',async()=>{workState=await workApi('clearHistory');workError='';repaintStudio()})
 case 'idea':workPrompt=v;$('#task').value=v;$('#task').focus();return
 case 'ask':{
   if(!db.prefs.model)return modal('连接创作助手','<p>选择 DeepSeek 或 OpenAI，填写自己的密钥。也可以使用兼容的本机模型。无需连接也可以手动编辑、检查和打包。</p>',btn('nav','模型设置','Settings','primary','settings'))
   const prompt=$('#task').value.trim()
   if(!prompt)throw Error('请先描述需求。')
   workLast=prompt;workPrompt='';workError='';writingMod=true;repaintStudio()
   try{workState=await workApi('ask',{prompt})}
   catch(e){workError=e.message;workPrompt=prompt}
   finally{writingMod=false;repaintStudio()}
   return
 }
 case 'discard':workState=await workApi('discard');break
 case 'diff':return showDiff(p)
 case 'apply':{
   const edits=$$('.acceptFile:checked').map(el=>p.proposed[+el.value])
   checkFiles(edits)
   workState=await workApi('apply',{names:edits.map(f=>f.path)})
   selectedFile=Math.max(0,project().files.findIndex(f=>f.path===edits[0]?.path))
   dia.close();toast('已应用，可撤销上次保存。');break
 }
 case 'export':
   return confirmDialog('导出源码 ZIP','导出当前已保存的所有项目文件。导出的 ZIP 不加密，不含对话或服务密钥。','导出',async()=>toast('已导出 '+await workApi('export')))
 case 'pack':{
   checkFiles(p.files)
   const r=await workApi('pack');db=r.state
   const pkg=pack(r.key)
   if(pkg.installed){nav('manage',pkg.game);toast('此版本已安装。');return}
   scope=p.game
   if(studioMode==='editor')nav('queue',p.game,'ready')
   return previewPacks([pkg])
 }
 }
 workStatus='已保存';repaintStudio()
}
document.addEventListener('input',e=>{
 if(e.target.id==='editor'){
   $('#numbers').textContent=lineNums(e.target.value)
   setStatus('正在编辑');clearTimeout(workTimer)
   workTimer=setTimeout(()=>studioSave().catch(e=>{setStatus('未保存');toast(e.message)}),850)
 }
 if(e.target.id==='task')workPrompt=e.target.value
})
document.addEventListener('scroll',e=>{if(e.target.id==='editor'&&$('#numbers'))$('#numbers').scrollTop=e.target.scrollTop},true)
document.addEventListener('change',async e=>{
 if(e.target.id==='workProject'){
   try{await studioSave();await loadStudio(e.target.value)}catch(err){toast(err.message)}
 }
})
document.addEventListener('keydown',e=>{
 if(page!=='studio'||dia.open)return
 if(e.ctrlKey&&e.key.toLowerCase()==='s'){e.preventDefault();studioSave().then(()=>toast('项目已保存')).catch(err=>toast(err.message))}
 if(e.ctrlKey&&e.key==='Enter'&&$('#task')&&!writingMod){e.preventDefault();workAction(studioMode==='editor'?'ask':'make').catch(err=>toast(err.message))}
 if(e.target.id==='editor'&&e.key==='Tab'&&!e.target.readOnly){
   e.preventDefault();const t=e.target;t.setRangeText('    ',t.selectionStart,t.selectionEnd,'end');t.dispatchEvent(new Event('input',{bubbles:true}))
 }
})


