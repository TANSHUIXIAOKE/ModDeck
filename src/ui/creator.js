'use strict'
let studioMode='start',ideaGame='',useResearch=true,creatorStage='',cancelRun=false,activeTrial=null
const creatorActions=['rename','renamed','home','resume','make','demo','back','editor','adopt','retest','history','restore','trim','compare','run','feedback','revise']
const creatorGame=()=>[byId(ideaGame||game),...games()].find(g=>g?.rule.folder)
const providerLabel=()=>db.prefs.model?({openai:'OpenAI',deepseek:'DeepSeek',custom:'自定义模型'}[db.prefs.provider]||db.prefs.model):'连接模型'
function creatorProgress(s){
 creatorStage=s
 if($('#creatorStage'))$('#creatorStage').textContent=s
}
function ideaBox(start){
 const active=db.prefs.model
 return `<div class="ideaBox">
 <textarea id="task" rows="3" maxlength="5000" aria-label="描述模组需求" placeholder="${start?'比如，每隔半小时提醒我休息，别遮住游戏里的字幕。':'想继续加什么？哪里跟预期不一样？'}" ${writingMod?'disabled':''}>${esc(workPrompt)}</textarea>
 <div class="row between wrap"><div class="row wrap">${btn('nav',providerLabel(),'Settings2','ghost','settings')}
 <label class="row scout"><input type="checkbox" id="useResearch" ${useResearch?'checked':''} ${writingMod?'disabled':''}>查 N 站资料</label></div>
 ${writingMod?workBtn('stop','停止','Square'):workBtn('make',active?(start?'开始创作':'发送'):'去连接模型',active?'Send':'Cable','primary')}</div></div>
 <div class="creatorNote">发送需求、项目文本、游戏版本、最近 6 轮对话和测试摘要给所选模型。${useResearch?'检索词会发到 N 站。':''}每轮最多 ${useResearch?3:2} 次模型请求，含一次自动修正。</div>`
}
function creatorHome(){
 const g=creatorGame(),projects=workState.projects
 const quick=g?.id==='2054970'?[['timer','半小时休息提醒','Clock3'],['counter','探索计数器','Plus']]:g?.id==='413150'?[['dialogue','阿比盖尔的周一问候','MessagesSquare']]:[]
 return `<div class="creatorHome">
 ${g?`<section class="ideaHero">
 <div class="row between wrap"><div class="row accent">${icon('WandSparkles',22)} 新作品</div>
 <label class="picker">${cover(g)}<select id="ideaGame" aria-label="创作游戏" ${writingMod?'disabled':''}>${games().filter(x=>x.rule.folder).map(x=>`<option value="${esc(x.id)}" ${x.id===g.id?'selected':''}>${esc(title(x))}</option>`).join('')}</select>${icon('ChevronDown',15)}</label></div>
 <h2>想给游戏加点什么？</h2>
 <p>${g.id==='2054970'?'可以做提醒、画面文字或互动面板，先在独立环境试跑，再决定是否装进游戏。':g.id==='413150'?'可以做村民日常台词包，预览内容并测试安装。复杂功能可先生成源码。':'我会查找类似做法和工具，整理设计与源码。这个游戏目前还需要专用工具编译或制作资源。'}</p>
 ${ideaBox(true)}
 ${writingMod?`<p class="accent" id="creatorStage">${esc(creatorStage)}</p>`:workError?`<p class="amber">${esc(workError)}</p>`:''}
 ${quick.length?`<div class="row wrap offline">离线试做${quick.map(([id,name,i])=>workBtn('demo',name,i,'',id)).join('')}<span>不调用模型</span></div>`:''}
 </section>`:empty('Gamepad2','还没有适配创作的游戏','可先添加游戏目录或重新扫描。',btn('libraryMenu','添加游戏','Plus','primary'))}
 <div class="row between projectLabel"><h3>我的项目 ${pill(projects.length)}</h3><div class="row"><span>加密项目库 · ${bytes(workState.bytes)}</span>${g?workBtn('new','手动建项目','Plus','ghost',g.id):''}</div></div>
 ${projects.map(x=>`<button class="projectLine" data-act="work-resume" data-v="${x.id}">${cover(byId(x.game))}<b class="grow">${esc(x.name)}</b><span>${esc(byId(x.game)?.rule.title||'未安装')}</span><span>${esc(x.edited)}</span>${icon('ArrowUpRight',16)}</button>`).join('')||'<p class="creatorNote">第一次发送后自动建立项目。你随时可以回到这里继续改。</p>'}</div>`
}
function reportView(report){
 if(!report)return '<p>尚未试跑这个版本。</p>'
 return `<div class="trialBox"><div class="row ${report.state==='passed'?'verified':'amber'}">${icon(report.state==='passed'?'FileCheck':'CircleHelp',17)}${esc(report.note)}</div>
 <details><summary>测试记录 · ${esc(report.time)}</summary><div class="trail">${report.log.map(esc).join('\n')}</div></details><p>模拟结果不代表真实游戏效果。未读取存档。</p></div>`
}
function creatorRefs(p,g){
 const mods=p.sources.filter(m=>db.prefs.rating==='all'||(db.prefs.rating==='adult')===m.adult)
 const doc=g.id==='2054970'?'https://cursey.github.io/reframework-book/api/re.html':g.id==='413150'?'https://github.com/Pathoschild/StardewMods/blob/develop/ContentPatcher/docs/author-guide.md':g.rule.reference
 return `<section class="miniPanel"><h3>${icon('BookOpen',17)} 实现参考</h3>
 <p>${esc(p.research||'当前游戏的适配资料')}</p>
 <div class="row wrap">${link(doc,g.id==='2054970'?'REFramework 文档':g.id==='413150'?'Content Patcher 文档':'游戏与工具说明')+ (g.id==='2054970'?link('https://cursey.github.io/reframework-book/api/imgui.html','界面接口'):'')}</div>
 ${mods.map(m=>`<div class="sourceItem"><b>${esc(m.name)}</b> ${m.adult?pill('18+','gold'):''}<p>${esc(m.summary)}</p><details><summary>版本和前置</summary><p>v${esc(m.version)} · ${esc(m.requires)}</p></details>
 <div class="row wrap">${link(nxLink(g,m.id),'原页')+(m.queue?btn('resolveAt','前置与下载','Download','tinted',g.id+'/'+m.id):'')}</div></div>`).join('')}</section>`
}
function creatorProject(p){
 const g=byId(p.game), hasDraft=!!p.proposed.length,info=(hasDraft?p.candidate:p.current)||{}
 const installed=db.packs.find(x=>x.projectId===p.id&&x.installed)
 const canPackage=g&&(g.id==='2054970'&&p.files.some(x=>x.path.endsWith('.lua'))||g.id==='413150'&&p.files.some(x=>x.path.endsWith('/content.json')))
 const ok=info.report?.state==='passed'
 const actions=hasDraft?
   workBtn('diff','看改动','GitBranch')+workBtn('revise','再改改','Sparkles','tinted')+workBtn('discard','放弃','','ghost')+(info.report?.state==='failed'?'':workBtn('adopt',ok?'采用此版':'保存为源码','Check','primary')):
   (canPackage&&ok?workBtn('pack','安装预览','PackagePlus','primary'):'')+workBtn('export','导出 ZIP','Download')
 return `<div class="creatorBar row between"><div class="row grow">${workBtn('home','','ChevronLeft','bare','','所有项目')+cover(g)}<div class="projectHeading"><b>${esc(p.name)}</b><span>${esc(g?.rule.title||'未安装')} · r${p.head} · 本机加密</span></div>${workBtn("rename","","Settings2","bare","","重命名项目")}</div>
 <div class="row">${workBtn('history','版本','History')+workBtn('editor','源码','FileBox')+workBtn('home','新作品','Plus','tinted')}</div></div>
 <div class="creatorDesk"><section class="talkPane">
 <div id="workChat" aria-live="polite">${p.messages.map(m=>`<div class="askbox">${esc(m.prompt)}</div><div class="response">${chatText(m.reply)}</div>`).join('')||'<p>直接描述想实现的效果，我会先检查现有文件和依赖。</p>'}
 ${writingMod?`${workLast?`<div class="askbox">${esc(workLast)}</div>`:''}<div class="row running">${icon('LoaderCircle')}<span id="creatorStage">${esc(creatorStage)}</span></div>`:''}
 ${workError?`<p class="amber">${esc(workError)}</p>`:''}</div>
 ${hasDraft&&!writingMod&&!revising?`<div class="draftFooter"><b>已保留原版</b><p>先决定怎么处理候选版，也可以只选部分文件。</p><div class="row wrap">${actions}</div></div>`:`${hasDraft&&revising&&!writingMod?workBtn('back','返回候选版','ChevronLeft','ghost'):''}${ideaBox(false)}`}
 </section><section class="projectAside">
 <section class="miniPanel focusPanel"><div class="row between"><h3>${icon('GitBranch',17)} ${hasDraft?'候选版本':'当前版本'}</h3>${pill(hasDraft?p.proposed.length+' 项改动':p.files.length+' 个文件','purple')}</div>
 <p>${esc(info.summary||'在这里查看改动和测试结果。')}</p>
 ${info.repairs?`<details><summary>已自动修正 1 次 · 查看首次结果</summary>${reportView(info.beforeRepair)}</details>`:''}
 ${reportView(info.report)}
 ${info.verify?`<h4>进游戏后这样验证</h4><p>${esc(info.verify)}</p>`:''}
 ${!writingMod?`<div class="row wrap">${workBtn('retest',info.report?'重新测试':'隔离试跑','Play','tinted')+(hasDraft?'':actions)}</div>`:''}
 ${installed?`<div class="sourceItem">${pill('已安装 '+installed.version+' · '+(installed.enabled?'启用':'停用'))}
 <p>项目修改只保存在工作台。换版需退出游戏，在「已安装」卸载旧版。</p>
 <div class="row wrap">${installed.enabled&&g?.id==='2054970'&&!g.manual?workBtn('run','启动已安装版','Play','primary'):''}${g?btn('manage','管理','Boxes','',g.id):''}${!hasDraft?workBtn('feedback','反馈问题','MessagesSquare','tinted'):''}</div></div>`:''}</section>
 ${g?`<section class="miniPanel"><div class="row between"><h3>${icon('Layers',17)} 运行环境</h3>${btn('scan','','RefreshCw','bare','','重新扫描')}</div>
 <p>${esc(g.rule.label)} · ${esc(g.build||'版本未知')}<br>${g.rule.loader?esc(g.rule.loader)+(g.ready?' 检测到文件，版本待核对':' 尚未检测到'):'仅导出设计与源码，需专用工具构建'}</p>
 <div class="row wrap">${g.id==='2054970'?btn('resolveAt','获取 REFramework','Download','',g.id+'/8'):g.id==='413150'?btn('resolveAt','Content Patcher','Download','',g.id+'/1915'):''}${g.rule.loaderUrl?link(g.rule.loaderUrl,'加载器'):''}</div></section>${creatorRefs(p,g)}`:'<p>没有找到游戏，可以继续查看和导出项目。</p>'}
 <div class="creatorNote">项目库 ${bytes(workState.bytes)} · ${esc(db.home)}<br>模拟脚本仅在临时 Worker 内运行。试装使用空目录与模拟前置，结束后清理。</div>
 </section></div>`
}
let revising=false
function runTrial(program,data){
 const url=URL.createObjectURL(new Blob([program],{type:'text/javascript'}))
 return new Promise((resolve,reject)=>{
   const worker=new Worker(url)
   let done=false
   function finish(result,err){
     if(done)return
     done=true;clearTimeout(timer);activeTrial=null;worker.terminate()
     if(err)reject(Error(err));else resolve(result)
   }
   const timer=setTimeout(()=>finish({state:'failed',note:'试跑超时，已停止模拟',log:[]}),4200)
   activeTrial=()=>finish(null,'已停止测试。')
   worker.onmessage=e=>finish(e.data)
   worker.onerror=e=>{e.preventDefault();finish(null,'无法加载隔离环境。请重新测试。')}
   worker.postMessage(data)
 }).finally(()=>URL.revokeObjectURL(url))
}
function previewFiles(p){
 const files=p.files.slice()
 for(const f of p.proposed){
   const i=files.findIndex(x=>x.path.toLowerCase()===f.path.toLowerCase())
   if(i<0)files.push(f);else files[i]=f
 }
 return files
}
function stopIfRequested(){if(cancelRun)throw Error('操作已停止。')}
async function verifyCreation(){
 const p=project(),files=previewFiles(p),steps=(p.proposed.length?p.candidate:p.current)?.steps||[]
 creatorProgress('正在隔离环境中检查文件、模拟操作…')
 const source=await rpc('simulator')
 stopIfRequested()
 let runtime=await runTrial(source,{game:p.game,files,steps})
 try{checkFiles(files.filter(x=>/\.xml$/i.test(x.path)))}catch(e){runtime={state:'failed',log:[],note:e.message}}
 stopIfRequested()
 creatorProgress('正在临时目录核对安装和卸载…')
 workState=await workApi('rehearse',{runtime})
}
function versionHistory(p,index){
 const item=p.history[index]
 if(!item){
   const rows=p.history.map((v,i)=>`<div class="node"><div class="row between"><b>r${v.revision}　${esc(v.date)}</b>${workBtn('compare','比较与还原','GitBranch','',i)}</div><p>${esc(v.info.summary||'项目快照')} · ${v.files.length} 个文件</p></div>`).join('')
   return modal('项目历史',`<p>仅保留最近 8 份文件快照，总计最多 60 万字符。还原只修改本地项目，已安装的版本保持不变。全部加密项目共 ${bytes(workState.bytes)}。</p>${rows||'<p>第一次修改文件后会自动保存快照。</p>'}`,
     (rows?workBtn('trim','清理版本历史','Trash2','ghost'):'')+btn('dismiss','完成'),true)
 }
 const paths=[...new Set([...p.files,...item.files].map(f=>f.path))]
 const diff=paths.map(path=>{
   const a=p.files.find(x=>x.path===path),b=item.files.find(x=>x.path===path)
   return a?.text===b?.text?'':`<div class="node"><b>${esc(path)}　${a?b?'修改':'移除':'恢复'}</b>${differences(a?.text||'',b?.text||'')}</div>`
 }).join('')
 modal('从当前版本还原到 r'+item.revision,diff||'<p>文件内容一致。</p>',workBtn('history','返回')+(diff&&!p.proposed.length?workBtn('restore','还原并复测','History','primary',item.revision):''),true)
}
async function creatorAction(a,v){
 const p=project()
 if(a==='rename')return modal('重命名项目',`<label class="field">项目名称<input id="renameProject" value="${esc(p.name)}" maxlength="45"></label>`,btn('dismiss','返回')+workBtn('renamed','保存','Save','primary'))
 if(a==='renamed'){workState=await workApi('rename',{name:$('#renameProject').value});dia.close();repaintStudio();return}
 if(a==='history'||a==='compare')return versionHistory(p,a==='compare'?+v:-1)
 if(a==='trim')return confirmDialog('清理版本历史','只删除当前项目的历史快照和撤销副本。当前文件、候选、对话及已安装版都会保留。','确认清理',async()=>{workState=await workApi('trim');repaintStudio()})
 if(a==='home'||a==='resume'||a==='back'||a==='editor'){
   studioMode=a==='home'?'start':a==='editor'?'editor':'guide'
   workError='';revising=false
   if(a==='home')workPrompt=''
   if(a==='resume')return loadStudio(v)
   repaintStudio();return
 }
 if(a==='feedback'||a==='revise'){
   revising=true;workPrompt=a==='feedback'?'我试了已安装的版本，实际情况是：':p.candidate?.report?.state==='failed'?'请结合上次测试失败的原因继续修复。':''
   repaintStudio();$('#task')?.focus();return
 }
 if(a==='adopt'){
   workState=await workApi('apply',{names:p.proposed.map(f=>f.path)})
   selectedFile=0;workError='';revising=false;repaintStudio();toast('已保存新版本，游戏文件没有改动。');return
 }
 if(a==='run'){
   const pack=db.packs.find(x=>x.projectId===p.id&&x.enabled&&x.installed)
   if(!pack||p.game!=='2054970'||!byId(p.game)?.ready)throw Error('请确认已启用作品及所需框架。')
   return confirmDialog('启动已安装的 '+pack.version,'这会通过 Steam 启动真实游戏，运行已启用的全部模组。请先备份存档并确认离线环境。测试后可回到项目反馈实际效果。','启动游戏',()=>rpc('play',{game:p.game}))
 }
 const isNew=studioMode==='start',prompt=workPrompt.trim(),g=isNew?creatorGame():byId(p.game)
 if(a==='make'){
   if(!db.prefs.model){nav('settings');toast('连接模型后回到工作台，输入的想法仍会保留。');return}
   if(!prompt)throw Error('先说说想要的效果吧。')
   if(!g)throw Error('请先把目标游戏加入游戏库。')
 }
 writingMod=true;cancelRun=false;creatorStage='正在准备项目…';workLast=a==='make'?prompt:'';workError='';workPrompt=''
 repaintStudio()
 let requested=false
 try{
   if(a==='restore'){dia.close();workState=await workApi('restore',{target:+v});selectedFile=0}
   if(isNew){
     workState=await workApi(a==='demo'?'example':'new',{game:g.id,kind:v,guided:true,name:'新作品 · '+g.rule.title.slice(0,28)})
     studioMode='guide';selectedFile=0;revising=false;repaintStudio()
   }
   stopIfRequested()
   if(a==='make'){
     workState=await workApi('guide',{prompt,research:useResearch})
     requested=true;workLast='';revising=false;repaintStudio()
     if(!project().proposed.length)return
   }
   await verifyCreation()
   if(a==='make'&&project().candidate?.report?.state==='failed'){
     stopIfRequested()
     workState=await workApi('guide',{repair:true})
     stopIfRequested()
     await verifyCreation()
   }
 }catch(e){
   workError=cancelRun?'已停止。项目文件保留。':e.message
   if(!requested)workPrompt=prompt
 }finally{
   writingMod=false;workLast='';repaintStudio()
   if(page!=='studio')toast(workError||'工作台已更新，回到项目查看。')
 }
}
document.addEventListener('change',e=>{
 if(e.target.id==='ideaGame'){ideaGame=e.target.value;repaintStudio()}
 if(e.target.id==='useResearch'){useResearch=e.target.checked;repaintStudio()}
})
function projectTree(p){
 const folders=new Map()
 p.files.forEach((f,i)=>{
   const parent=f.path.split('/').slice(0,-1).join('/')
   if(!folders.has(parent))folders.set(parent,[])
   folders.get(parent).push(`<button data-act="work-file" data-v="${i}" title="${esc(f.path)}" class="${i===selectedFile?'picked':''}">${icon(f.path.endsWith('.lua')?'FileBox':'BookOpen',16)}<span>${esc(f.path.split('/').pop())}</span></button>`)
 })
 return [...folders].map(([folder,items])=>folder?`<details open><summary>${esc(folder)}</summary>${items.join('')}</details>`:items.join('')).join('')
}



