'use strict'
const inventoryGroups=id=>(db.inventory||[]).filter(g=>id==='general'||g.game===id)
const inventoryShared=id=>db.sharedInventories?.includes(id)===true
const inventoryNorm=s=>String(s||'').normalize('NFKC').toLowerCase().replace(/[^\p{L}\p{N}]/gu,'')
const inventoryAliases={'2054970':['龙信2','龙信二','dd2','龙之信条二'],'2272360':['战争黎明4','战争黎明iv'],'413150':['星露谷'],'1091500':['2077','赛博朋克']}
function inventoryButton(id){
 const n=inventoryGroups(id).reduce((a,g)=>a+g.rows.filter(x=>x.key).length,0)
 const on=inventoryShared(id)
 return btn('chat-inventory',(on?'已共享清单':'已安装')+' · '+n,'Boxes',on?'tinted':'ghost','',on?'查看清单或停止共享':'查看本机已安装清单，选择是否让模型参考')
}
// Read-only questions take priority over install intents, even with no model connected.
function inventoryQuestion(msg,t,id){
 const s=msg.toLowerCase().trim(),previous=t.turns.at(-1)?.inventory
 const complex=/冲突|兼容|推荐|建议|类似|帮我找|找个|查找|搜索|搜一下|比较好|应该|可以安装|能安装|能装|想安装|想装|干什么|做什么|有什么功能|有什么作用|哪些功能|报错|失效|为什么|更新|缺少|还缺|前置要求|怎么|如何|问题|分析|需要|适合|搭配|下载|卸载|重装|安装包|安全|故障|风险|不生效|有用吗|改动|有什么用|conflict|recommend|how (to|can)|uninstall/
 if(complex.test(s)||/(?:帮我|给我|请|替我|直接|我要)(?:再)?(?:安装|装上|装个|装一个|启用|停用|禁用)(?!了|过|的|哪些|什么)|^(?:启用|停用|禁用)(?!了|的|中|哪些|什么)/.test(s))return null
 const subject=/(?:模组|插件|mods?|前置|脚本|清单|列表|工坊)/
 const status=/(?:安?装[着了过好的没]|有没有装|是否装|已安?装|安装|启用|开启|打开了|停用|关闭了|禁用|在用|在跑|生效|installed|enabled|disabled)/
 const query=/(?:哪些|哪几|什么|啥|多少|几个|清单|列表|列出|列一下|盘点|能看|看[得不]到|看看|看下|查看|知道|查询|显示|读[取到]|能否|有没有|是否|了吗|了没|没装|过吗|吗|[?？]|what|which|list|show|have i|do i|is .*installed)/
 const follow=previous&&/^(那|只看|还有|有)?(已)?(启用|停用|禁用|外部|工坊|全部|所有|开着|关了)(的|了|呢|有哪些|几个|多少|是哪些|[?？ ])*$/.test(s)
 const isList=status.test(s)&&query.test(s)||subject.test(s)&&/(我的|我(?:都|还)?有|本机|当前|本地|现有|已有|自己的|清单|我现在的|my )/.test(s)&&query.test(s)||
    /^(?:我的|本机|当前|已安?装的?)(?:模组|mods?|插件|前置)(?:呢|[?？])?$/.test(s)
 if(!follow&&!isList)return null
 const norm=inventoryNorm(s)
 const named=inventoryGroups('general').filter(g=>[g.title,byId(g.game)?.name,...(inventoryAliases[g.game]||[])].some(x=>{
   const n=inventoryNorm(x);return n.length>=2&&norm.includes(n)
 }))
 if(id!=='general'&&named.length&&!named.some(g=>g.game===id))return {mismatch:true}
 const scope=id==='general'&&named.length===1?named[0].game:follow&&previous.scope?previous.scope:id==='general'&&/这[个款项]|它/.test(s)&&t.focus?.game?t.focus.game:id
 const state=/停用|禁用|关闭了|关了|disabled/.test(s)?'已停用':/启用|开启|打开了|开着|在用|enabled/.test(s)?'已启用':/工坊/.test(s)?'创意工坊':/外部/.test(s)?'外部文件':''
 const focus=/这[个款项]|它/.test(s)?t.focus:null
 const mod=focus?.modId||Number(s.match(/#\s*(\d{1,9})/)?.[1]||0)
 const groups=inventoryGroups(scope)
 const match=groups.flatMap(g=>g.rows).filter(r=>inventoryNorm(r.name).length>=3&&norm.includes(inventoryNorm(r.name)))
 const term=match.map(r=>inventoryNorm(r.name)).sort((a,b)=>b.length-a.length)[0]
 const probe=s.match(/(?:有没有安?装|装没装|是否已?安?装了?|安?装(?:过|了))\s*(.+?)\s*(?:了没|了吗|没有|吗|没|[?？])?[\s?？。]*$/)?.[1]||
   s.match(/^(.+?)(?:我)?(?:已经|已)?安?装(?:好|过|了)?(?:了吗|没|了没|吗|没有)[?？。]*$/)?.[1]
 const specific=probe&&!/^的/.test(probe)&&!/^(?:我|的|了|那些|这些|全部|所有|这个|这款|哪些|本机|已|现在|当前|都|模组|mod[s]?|插件|前置|脚本|它|[ ，。？！?])+$/i.test(probe)&&!query.test(probe)&&!named.some(g=>inventoryNorm(g.title)===inventoryNorm(probe))&&inventoryNorm(probe).length>=2?inventoryNorm(probe):''
 return {scope,state:mod||term||specific?'':state,mod,term:mod?'':term||specific,loader:groups.find(g=>g.loader&&norm.includes(inventoryNorm(g.loader.split(' ')[0])))?.game}
}
function inventoryView(req){
 if(req.mismatch)return {answer:'你问的是另一款游戏。切换上方游戏，或选「自由对话」查看整个游戏库。',groups:[]}
 const all=inventoryGroups(req.scope),groups=[]
 for(const g of all){
   const rows=g.rows.filter(r=>(!req.state||r.state===req.state)&&(!req.mod||r.mod===req.mod)&&(!req.term||inventoryNorm(r.name).includes(req.term)))
   if(rows.length||all.length===1||req.loader===g.game)groups.push({...g,rows})
 }
 const rows=groups.flatMap(g=>g.rows),managed=rows.filter(r=>r.key)
 const active=managed.filter(r=>r.state==='已启用').length,outside=rows.length-managed.length
 const where=all.length===1?'《'+all[0].title+'》':'当前游戏库'
 const parts=[]
 if(managed.length)parts.push(req.state?req.state+' '+managed.length+' 项':'已安装 '+managed.length+' 项，'+(active===managed.length?'全部启用':!active?'全部停用':active+' 项启用，'+(managed.length-active)+' 项停用'))
 if(outside)parts.push((managed.length?'另':'')+'检测到 '+outside+' 项外部内容，游戏内是否启用还不确定')
 let answer=where+parts.join('。')+'。'
 if(!rows.length)answer=where+'里没有找到'+(req.term||req.mod?'匹配的安装记录':req.state?req.state+'的项目':'已安装的模组')+'。仅下载的包不算已安装，手动放入的文件也可能没被识别。'
 if(!rows.length&&req.loader)answer='管理记录中没有匹配项。'+groups.find(g=>g.game===req.loader)?.loader+'，版本和兼容性还需核实。'
 return {answer,groups}
}
function answerInventory(t,msg,req){
 const {answer,groups}=inventoryView(req)
 t.turns.push({user:msg,inventory:{...req,groups},reply:{answer,picks:[]}})
 t.error='';t.draft='';t.focus=null;render()
}
function inventoryRows(groups){
 return groups.map(g=>`<article class="choice inventoryCard">
 <div class="row wrap"><b class="grow">${esc(g.title)}</b>${btn('manage','管理','Boxes','ghost',g.game)}</div>
 ${g.loader?`<div class="sub">${esc(g.loader)}</div>`:''}
 ${g.rows.map(r=>`<div class="row inventoryRow"><div class="grow"><strong>${esc(r.name)}</strong>
 <div class="sub">${esc([r.version,r.mod?'Nexus #'+r.mod:'',r.warning].filter(Boolean).join(' · '))}</div></div>
 ${pill(r.state,r.state==='已启用'?'green':r.key?'':'gold')}
 ${r.key&&pack(r.key)?.installed?howButton(pack(r.key)):''}</div>`).join('')}
 </article>`).join('')
}
function inventoryCard(q){
 if(q.mismatch)return ''
 return `<div class="inventoryList">${inventoryRows(q.groups)}</div><div class="row wrap inventoryFoot">
 ${pill('本机查询')+btn('chat-inventory','查看最新清单','RefreshCw','ghost')}
 ${db.prefs.model&&!inventoryShared(chatId)?btn('chat-inventoryShare','让模型参考','Sparkles','tinted'):''}</div>`
}
function needsInventory(msg,t){
 return /(?:[已我]安?装|装[着了过的]|现有|已有|已启用|停用|在用|当前|我的|本机|安装的).{0,16}(?:模组|mod|插件|清单|前置|冲突|兼容|推荐)|(?:模组|mod|插件|前置).{0,14}(?:装了|装过|安装情况|冲突|兼容)|还缺.{0,6}前置|installed mods?/i.test(msg)||
   !!t.turns.at(-1)?.inventory&&/这些|其中|哪些|它们|冲突|兼容|推荐|前置|搭配|还缺|一起用|上面|那个|这个|它/.test(msg)
}
let inventoryPreview=null
async function showInventory(id,prompt=false){
 const t=thread(id),sharing=inventoryShared(id)
 const preview=await rpc('chatInventory',{game:id,mode:'preview'})
 if(chatId!==id||page!=='ai')return
 inventoryPreview={...preview,id,prompt,draft:t.draft}
 const groups=inventoryGroups(id),rows=groups.filter(g=>g.rows.length||groups.length===1)
 const scope=id==='general'?'整个游戏库':groups[0]?.title
 const summary=sharing?'本次对话已允许模型参考。停止后不会再附上清单或转发引用它的回复。已发送的内容无法撤回。':
   prompt?'我可以结合安装记录回答这个问题。请先核对要给模型看的内容。':'这份清单默认只在本机查看。你可以允许模型在本次对话中参考它。'
 const consent=db.prefs.model?`<p class="sub">每次发给 ${esc(preview.target)} 时会更新这份清单，包括之后新装的模组。新对话或重启后失效。${id==='general'?'只想分享一款游戏时，先在对话顶部选中它。':''}</p>
 <details class="inventoryPreview" ${prompt?'open':''}><summary>核对当前会发送的内容</summary><pre class="report">${esc(preview.body)}</pre></details>`:'<p>查询不需要连接模型。要分析搭配或冲突，可在设置里连接模型。</p>'
 modal('已安装清单 · '+scope,`<p>${summary}</p>${consent}<div class="inventoryList">${inventoryRows(rows)||'<p>暂无安装记录。仅下载的包不计入清单。</p>'}</div>`,
 btn('chat-inventoryRefresh','重新扫描','RefreshCw','ghost')+
 (sharing?btn('chat-inventoryStop','停止共享','X'):db.prefs.model?(prompt?btn('chat-inventorySkip','不附清单提问'):'')+btn('chat-inventoryAllow',prompt?'允许并提问':'允许本次对话参考','Sparkles','primary'):btn('dismiss','完成')),true)
}
async function inventoryAction(a,id,t){
 if(a==='inventory'||a==='inventoryShare')return showInventory(id)
 const view=inventoryPreview
 if(!view||view.id!==id||!dia.open||view.draft!==t.draft)throw Error('请重新查看当前清单。')
 if(a==='inventoryRefresh'){
   db=await rpc('scan');render()
   if(chatId!==id){dia.close();return}
   return showInventory(id,view.prompt)
 }
 if(a==='inventoryAllow'||a==='inventoryStop'){
   db.sharedInventories=await rpc('chatInventory',{game:id,mode:a==='inventoryAllow'?'allow':'stop',target:view.target,body:view.body})
 }else if(a!=='inventorySkip')return
 dia.close();inventoryPreview=null;render()
 if(view.prompt&&a!=='inventoryStop')return chatAction('send','',true)
 $('#chatInput')?.focus()
}
