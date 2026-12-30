'use strict'
const finderThreads=new Map()
let askingGame='',chatId='general'
function thread(id=chatId){
 if(!finderThreads.has(id))finderThreads.set(id,{turns:[],draft:'',focus:null,pending:'',partial:'',error:'',search:true,report:null})
 return finderThreads.get(id)
}
// A small escaped subset of Markdown. Model output never becomes a link or an action.
function chatText(text){
 const plain=String(text||'').replace(/\[\[(?:plan:)?\d{1,8}\]\]/g,'').replace(/\[\[(?:plan:)?\d*$/,'')
 return plain.split(/(```[\s\S]*?(?:```|$))/g).map((part,i)=>{
  if(i%2)return '<pre>'+esc(part.replace(/^```[\w+-]*\n?/,'').replace(/```$/,''))+'</pre>'
  return esc(part).replace(/^#{1,4} (.+)$/gm,'<strong>$1</strong>').replace(/\*\*([^*\n]+)\*\*/g,'<strong>$1</strong>').replace(/`([^`\n]+)`/g,'<code>$1</code>')
 }).join('')
}
function chatCard(p,turnIndex=-1){
 const pic=p.thumbnailUrl?.startsWith('https://staticdelivery.nexusmods.com/')?`<img class="pickthumb" loading="lazy" referrerpolicy="no-referrer" src="${esc(p.thumbnailUrl)}" alt="">`:''
 const target=byId(p.game),key=p.domain+'/'+p.modId
 return `<article class="choice">
  <div class="row">${pic}<div class="grow"><b>${esc(p.name)}</b> ${p.adultContent?pill('18+','gold'):''}<div class="sub">${esc(p.title)}　·　Nexus #${p.modId}　·　v${esc(p.version)}</div></div>${link('https://www.nexusmods.com/'+p.domain+'/mods/'+p.modId,'原页')}</div>
  <div class="why">${esc(p.reason)}</div>${p.gap?`<div class="amber">${esc(p.gap)}</div>`:''}
  <details><summary>作者原文与前置信息</summary><blockquote>${esc(p.proof)}</blockquote><p>前置　${esc(p.requirements)}</p><p>文件　${esc(p.files)}</p></details>
  <div class="row wrap">${btn('chat-focus','追问这个','Sparkles','ghost',key)}<div class="grow"></div>${target?.rule.nexus===p.domain?p.canQueue===false?pill('请在原页核实文件'):btn('chat-direct','网页下载','Download','',key)+btn('chat-resolve','前置与下载','GitBranch','tinted',key)+(turnIndex>=0&&target.rule.folder&&!(p.game==='2054970'&&p.modId===1)?btn('chat-continue','继续下载安装','PackagePlus','primary',turnIndex+'/'+key):quickButton(p.game,p.modId)):btn('nav','查看游戏库','LibraryBig','ghost','home')}</div>
 </article>`
}
function installCard(turn,index){
 if(turn.inventory)return inventoryCard(turn.inventory)
 if(turn.guide)return pack(turn.guide)?.installed?howButton(pack(turn.guide),'tinted','查看完整用法'):''
 if(turn.receipt)return `<div class="choice installChoice"><h3>${icon('Check')} 已安装</h3><p>${esc(turn.receipt)}</p>${receiptButtons(turn.receiptKeys||[])}${btn('manage','管理模组','Boxes','tinted',turn.receiptGame||chatId)}</div>`
 if(turn.local)return localCard(turn,index)
 const report=turn.report
 if(!report?.plans?.length)return ''
 const plan=turn.reply?.plan||1
 return `<article class="choice installChoice"><h3>${icon('ShieldCheck')} 安装方案</h3>
 ${report.plans.length>1?`<select class="filepick" id="plan${index}" aria-label="选择安装方案">${report.plans.map((s,i)=>`<option value="${i+1}" ${i+1===plan?'selected':''}>${i+1===turn.reply?.plan?'建议 · ':''}${esc(s)}</option>`).join('')}</select>`:`<p>${esc(report.plans[0])}</p>`}
 <p>先核对目标文件。确认后只新增允许的文件，检查不通过会停下。</p>
 <div class="row wrap">${btn('chat-repair','智能体试装','Sparkles',report.ready?'tinted':'primary',index)+btn('chat-install',report.ready?'一键安装':'本地检查','PackagePlus',report.ready?'primary':'',index)+btn('chat-manual','返回待安装','Boxes','',index)}</div></article>`
}
function chatPage(){
 if(chatId!=='general'&&!byId(chatId))chatId='general'
 const t=thread(),model=db.prefs.model
 const examples=[chatId==='general'?'帮我给龙信 2 下载安装一个显示游戏时间的模组':'帮我找一个能显示游戏时间的模组并下载安装','帮我安装刚下载的模组','我已经装了哪些模组？']
 const history=t.turns.map((x,i)=>`<div class="ask">${x.shared?'<small>已附上本机清单</small>':''}${x.focus?`<small>关于 ${esc(x.focus.name)}</small>`:''}${x.report?'<small>已附上安装诊断</small>':''}${esc(x.user)}</div>
 ${x.reply?`<div class="reply"><div class="answer">${chatText(x.reply.answer)}</div>${x.reply.picks.map(p=>chatCard(p,x.seeking&&!x.receipt?i:-1)).join('')}${installCard(x,i)}</div>`:!t.pending?installCard(x,i):''}`).join('')
 return `<div class="conversation">
 <div class="row between wrap"><label class="picker">${icon('Gamepad2',18)}<select id="chatPick" aria-label="对话背景"><option value="general">自由对话</option>${games().filter(g=>!g.tool).map(g=>`<option value="${g.id}" ${chatId===g.id?'selected':''}>${esc(title(g))}</option>`).join('')}</select>${icon('ChevronDown',16)}</label>
 <div class="row">${ratings()+btn('chat-clear','新对话','Plus','ghost')+btn('nav',model?'模型设置':'连接模型','Settings','', 'settings')}</div></div>
 <section class="transcript" aria-live="polite">
 ${!t.turns.length?taskShelf(chatId==='general'?'':chatId):''}
 ${history||`<div class="hello"><div class="orb">${icon('Sparkles',29)}</div>
 <h2>最近在折腾什么？</h2><p>聊聊游戏体验，琢磨一个新点子，或者把遇到的麻烦说给我听。</p>
 <div class="prompts">${examples.map(x=>btn('chat-example',x,'ArrowRight','',x)).join('')}</div></div>`}
 ${t.pending?`<div class="reply"><div class="answer" id="streaming">${chatText(t.partial)}</div><div class="row sub" id="thinkRow" ${t.partial?'hidden':''}><span class="spinner">${icon('LoaderCircle',17)}</span><span id="thinking">${esc(t.pending)}</span></div></div>`:''}
 ${t.error?`<div class="row wrap"><p class="amber grow">${esc(t.error)}</p>${btn('chat-repeat','重试','RefreshCw','ghost')}</div>`:''}
 </section>
 <div class="compose">
 ${t.focus||t.report?`<div class="row pinned">${icon('Puzzle',16)} ${esc(t.report?'已附上安装诊断':t.focus.name)} ${btn('chat-unfocus','','X','bare','','取消附件')}</div>`:''}
 <textarea rows="2" maxlength="6000" id="chatInput" placeholder="${t.turns.length?'接着聊…':'想聊点什么？'}" aria-label="给模组助手发消息">${esc(t.draft)}</textarea>
 <div class="row between wrap"><div class="row wrap chatTools">${pill(model||'未连接模型','purple')}${inventoryButton(chatId)}${btn('chat-lookup',t.search?'按需查 N 站':'仅聊天','Search',t.search?'tinted':'ghost','','切换 N 站检索')}</div>
 ${t.pending?btn('chat-stop','停止','X'):btn('chat-send','发送','ArrowRight','primary')}</div>
 </div><small>${model?'可说“帮我下载安装…”或“装第二个”。按功能查找会发送对话给模型，写入游戏前需确认。':'可安装已下载的模组。连接模型后可以描述需求，让助手查找并下载安装。'}</small></div>`
}
function positionChat(){
 const transcript=$('.transcript')
 if(!transcript)return
 transcript.scrollTop=transcript.scrollHeight
 const last=$$('.ask').at(-1)
 if(last&&!thread().pending&&!thread().focus){
   const offset=last.getBoundingClientRect().top-transcript.getBoundingClientRect().top
   if(offset<0)transcript.scrollTop+=offset-10
 }
}
function chatUpdate(m){
 const t=thread(m.game)
 if(!t.pending)return
 if(m.eventName==='chatText')t.partial=m.text
 else {t.partial='';t.pending=m.message}
 if(chatId!==m.game||page!=='ai'||!$('#streaming'))return
 const area=$('.transcript'),follow=area.scrollHeight-area.scrollTop-area.clientHeight<80
 $('#streaming').innerHTML=chatText(t.partial)
 $('#thinkRow').hidden=!!t.partial
 $('#thinking').textContent=t.pending
 if(follow)area.scrollTop=area.scrollHeight
}
async function chatAction(a,value,inventoryDecided=false){
 const id=chatId,t=thread(id)
 if(a.startsWith('inventory'))return inventoryAction(a,id,t)
 if(a==='stop'){if(t.pending&&t.turns.length)t.turns.at(-1).stopped=true;fire('stopChat');return}
 if(a==='continue'){
   const [index,domain,mod]=value.split('/')
   const item=t.turns[+index],card=item?.reply?.picks.find(p=>p.domain===domain&&p.modId===+mod)
   if(!card||item.receipt)throw Error('这条安装请求已经变更，请重新选择。')
   return beginAssistantInstall(item,card,id)
 }
 if(a==='local'){
   const [index,key]=value.split('/')
   return chatPreview(t.turns[+index],key)
 }
 if(a==='clear'){
   if(t.pending)throw Error('请先停止当前回复。')
   await rpc('clearChat',{game:id});finderThreads.delete(id);db.sharedInventories=db.sharedInventories.filter(x=>x!==id);render();return
 }
 if(a==='lookup'){
   if(t.pending)return toast('下一条消息前可切换检索。')
   t.search=!t.search;render();$('#chatInput').focus();return
 }
 if(a==='install'||a==='manual'||a==='repair'){
   const item=t.turns[+value]
   if(a==='manual'){scope=id;nav('queue',id,'ready');return}
   const plan=Number($('#plan'+value)?.value||1)
   return previewPacks([],{item,plan,game:id},a==='repair')
 }
 if(['focus','unfocus','direct','resolve'].includes(a)){
   const p=t.turns.slice().reverse().flatMap(x=>x.reply?.picks||[]).find(x=>x.domain+'/'+x.modId===value)
   if(a==='direct')return runDirect([{game:p.game,url:String(p.modId)}])
   if(a==='resolve')return resolve(p.modId,'',p.game)
   t.focus=a==='focus'?p:null;t.report=null
   render();$('#chatInput').focus();return
 }
 if(a==='example'){
   t.draft=value;$('#chatInput').value=value;$('#chatInput').focus();return
 }
 if(askingGame)throw Error('正在回复上一条消息，请稍候。')
 const msg=a==='repeat'?t.turns.at(-1)?.user:t.draft.trim()
 if(!msg)return $('#chatInput').focus()
 if(a==='send'&&!t.report){
   const question=inventoryQuestion(msg,t,id)
   if(question)return answerInventory(t,msg,question)
   const target=!t.focus&&usageQuestion(t,id,msg)
   if(target)return answerUsage(t,id,msg,target)
 }
 const route=a==='send'?assistantRoute(msg,t,id):null
 if(route&&!route.seek)return routeAssistantInstall(t,id,msg,route)
 if(!db.prefs.model)return toast('请先在设置里连接模型。')
 const shared=inventoryShared(id)
 if(a==='send'&&!t.report&&!shared&&!inventoryDecided&&needsInventory(msg,t))return showInventory(id,true)
 let seeking=!!route?.seek
 if(a==='repeat'){const prior=t.turns.pop();t.focus=prior.focus;t.report=prior.report;seeking=!!prior.seeking&&t.search}
 const lastInventory=t.turns.at(-1)?.inventory
 const item={user:msg,shared,focus:t.focus,report:t.report,model:db.prefs.model,seeking}
 t.focus=null;t.report=null;t.turns.push(item);t.error='';if(a!=='repeat')t.draft=''
 askingGame=id;t.pending=seeking?'正在找合适的模组并核对作者说明…':'正在回复…';t.partial=''
 render()
 try{item.reply=await rpc('chat',{game:id,text:msg,selected:item.focus?.modId||0,domain:item.focus?.domain||'',search:t.search&&!item.report,prepareInstall:seeking,
    inventory:shared,inventoryFocus:shared?lastInventory?.scope||'':'',includeInstalled:!!item.report?.includeInstalled,
    ticket:item.report?.ticket||'',notes:!!item.report?.notes,report:item.report?.body||''})}
 catch(e){t.error=e.message}
 finally{
  askingGame='';t.pending='';t.partial=''
  if(page==='ai'&&chatId===id){
    const area=$('.transcript'),offset=area?.scrollTop||0
    const scrolled=area&&area.scrollHeight-offset-area.clientHeight>85
    render()
    if(scrolled)$('.transcript').scrollTop=offset
    if(!dia.open)$('#chatInput')?.focus()
  }
 }
 if(seeking&&item.reply?.installMod>0&&item.reply.picks.length===1&&item.reply.picks[0].modId===item.reply.installMod&&
    page==='ai'&&chatId===id&&!dia.open&&t.turns.at(-1)===item&&!item.stopped)
    return beginAssistantInstall(item,item.reply.picks[0],id)
}
document.addEventListener('change',e=>{if(e.target.id==='chatPick'){chatId=e.target.value;choose(chatId);render()}})
document.addEventListener('input',e=>{if(e.target.id==='chatInput')thread().draft=e.target.value})
document.addEventListener('keydown',e=>{
 if(e.target.id==='chatInput'&&e.key==='Enter'&&!e.shiftKey&&!e.isComposing&&e.keyCode!==229){
   e.preventDefault();if(!thread().pending)chatAction('send').catch(x=>toast(x.message))
 }
})
