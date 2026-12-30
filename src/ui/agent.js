'use strict'
let agentTask=null
let agentAttempt=null
async function diagnose(sel,notes=false,question=null,includeInstalled=false){
 const serial=++diagnosticNumber
 const ticket=preview[0].ticket
 const data=await rpc('diagnose',{game:sel,ticket,notes,includeInstalled})
 if(serial!==diagnosticNumber||preview[0].ticket!==ticket)return
 diagnostic={...data,notes,includeInstalled}
 const ready=!!db.prefs.model
 const issues=preview.filter(v=>v.error)
 const target=ready?db.prefs.model:'未连接模型'
 if(question===null)question=db.preferences?.[sel]?.note||''
 modal('安装智能体',`<div class="agent">
   <div class="agentHeading">${icon('Sparkles',21)}<b>${esc(byId(sel).rule.title)}</b>${pill(target,'purple')}</div>
   <p>${issues.length?'发现 '+issues.length+' 项安装问题。':''}我会检查前置、整理目录，在隔离文件夹试装。检查失败会调整方案，最多 3 轮。</p>
   <label class="field">你想怎么装？<input id="diagnosticQuestion" maxlength="600" value="${esc(question)}" placeholder="可选，例如只装中文版，优先用已下载的前置"></label>
   <label class="row consent"><input type="checkbox" id="includeNotes" data-game="${esc(sel)}" ${notes?'checked':''}>附上作者安装说明和包内 README 摘录</label>
   <label class="row consent"><input type="checkbox" id="includeInstalled" data-game="${esc(sel)}" ${includeInstalled?'checked':''}>本次诊断附上这款游戏的已安装清单和启用状态</label>
   <details class="agentPayload"><summary>核对将发送的诊断 · ${preview.length} 个包</summary>
     <pre class="report">${esc(data.agentBody)}</pre>
   </details>
   <p class="agentHint">分析会把诊断和补充情况发给所选模型，可能产生费用。试装还会发送检查反馈。不会上传压缩包或运行脚本，写入游戏前需要你确认。</p>
   ${!ready?'<p class="amber">可以直接在本机检查。使用智能体前，请在设置里连接 DeepSeek、OpenAI 或兼容服务。</p>':''}
 </div>`,btn('quickHere','本地一键安装','PackagePlus','ghost')+
 (ready?btn('sendReport','只问助手','MessagesSquare','',sel)+btn('agentRun','分析并试装','Sparkles','primary',sel):
 btn('sendReport','去连接模型','Sparkles','primary',sel)),true)
}
let diagnosticNumber=0
function stopAgent(){
 if(!agentTask)return
 agentTask.stopped=true
 fire('stopAgent')
 if($('#agentProgress'))$('#agentProgress').textContent='正在停止并清理试装文件…'
}
async function startAgent(sel){
 if(agentTask||!diagnostic||diagnostic.ticket!==preview[0]?.ticket)throw Error('请重新打开安装诊断。')
 const {ticket,notes,includeInstalled,agentBody:report}=diagnostic
 if(notes!==$('#includeNotes').checked||includeInstalled!==$('#includeInstalled').checked)throw Error('正在更新诊断内容，请稍候。')
 const question=$('#diagnosticQuestion').value.trim()
 agentAttempt={sel,keys:preview.map(v=>v.key),question,notes,includeInstalled}
 modal('安装智能体',`<div class="agentWorking">${icon('LoaderCircle',28)}<h3 id="agentProgress">正在读取安装诊断</h3><p>只在本机工作区试装。你可以随时停止。</p></div>`,btn('agentStop','停止','X'))
 const op=agentTask={panel:$('#agentProgress'),stopped:false}
 try{
   await trackTask(sel,withMainLast(preview.map(v=>pack(v.key))),'repair')
   if(op.stopped)return agentStopped('本次试装已停止。')
   const result=await rpc('installAgent',{game:sel,ticket,report,question,notes,includeInstalled})
   if(!dia.open||!op.panel.isConnected)return
   if(op.stopped)return agentStopped('本次试装已停止。')
   preview=result.items
   if(handoff?.item)handoff.item.nextTicket=preview[0].ticket
   renderAgentResult(sel,result)
 }catch(e){
   if(dia.open&&op.panel.isConnected)agentStopped(op.stopped?'本次试装已停止。':e.message)
 }finally{agentTask=null}
}
function agentStopped(reason){
 modal('试装已停止',`<p class="amber">${esc(reason)}</p><p>没有向游戏写入文件。你可以重新检查，或使用本地安装。</p>`,
 btn('dismiss','关闭')+btn('quickHere','本地检查','PackagePlus')+btn('agentRetry','重新分析','RefreshCw','primary'))
}
async function retryAgent(){
 const {sel,keys,question,notes,includeInstalled}=agentAttempt
 preview=await rpc('preview',{game:sel,keys})
 if(handoff?.item)handoff.item.nextTicket=preview[0].ticket
 return diagnose(sel,notes,question,includeInstalled)
}
function renderAgentResult(sel,result){
 const passed=result.passed
 const total=preview.reduce((n,v)=>n+v.files.length,0)
 const size=preview.reduce((n,v)=>n+(v.installedBytes||0),0)
 const code=preview.some(x=>x.code)
 const report=`<div class="reviewStrip ${passed?'':'caution'}">${icon(passed?'CheckCheck':'ShieldCheck',20)}
 <b>${passed?'隔离试装通过':'需要你处理'}</b><span>${passed?'准备新增 '+total+' 个文件 · '+bytes(size):'已停止试装'} · 尚未写入游戏</span></div>
 <div class="agentAdvice"><b>${icon('Sparkles',16)} 智能体建议</b><p>${esc(result.summary)}</p></div>
 ${result.steps.length?`<div class="agentSteps">${result.steps.map(s=>`<div>${esc(s)}</div>`).join('')}</div>`:''}`
 const details=passed?`<div class="agentFiles">${preview.map(v=>`<div class="row between"><b>${esc(v.name)}</b><span>${v.files.length} 个新增 · ${v.skipped.length} 个跳过</span></div>`).join('')}</div>
 <details class="planDetails"><summary>核对文件去向、跳过项与作者说明</summary><div class="path">${esc(byId(sel).root)}</div>${preview.map(renderPreview).join('')}</details>
 ${[...new Set(preview.flatMap(v=>v.review).filter(s=>!s.startsWith('智能体试装方案')))].map(s=>`<p class="amber">${esc(s)}</p>`).join('')}
 <p>试装只验证文件部署和撤回。请先退出游戏并备份存档，原有文件不会被覆盖。</p>
 <label class="row consent"><input type="checkbox" id="reviewed">已核对前置、版本、文件去向和跳过项</label>
 ${code?'<label class="row consent"><input type="checkbox" id="trust">试装没有执行脚本或插件。我已核实来源并信任这些代码</label>':''}`:
 `${neededFiles(sel,result.needs||[])}${preview.map(renderPreview).join('')}`
 modal('安装智能体 · '+byId(sel).rule.title,`<div class="agent scriptPlan">${report}${details}</div>`,
 btn('dismiss','返回')+btn('agentRetry','补充信息','Sparkles','ghost')+
 (passed?btn('install','确认安装 '+preview.length+' 项','Check','primary',sel):btn('quickHere','本地重新检查','RefreshCw','',sel)),true)
}
