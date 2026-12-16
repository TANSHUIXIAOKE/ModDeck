'use strict'
// Only a user message or a click can start a preview. Neither model text nor
// package metadata can request a commit, supply a path, or approve a warning.
function localRequest(text,previous){
 const s=text.trim().toLowerCase().replace(/能不能(?=.{0,8}(?:帮我|给我|替我))/g,'可以')
 const ordinal=s.match(/第\s*([一二两三四五六七八九十]|\d{1,2})\s*(?:个|项|款|条)?/)
 const index=ordinal?(Number(ordinal[1])||'零一二三四五六七八九十'.indexOf(ordinal[1].replace('两','二')))-1:null
 if(s.length>220||/别.{0,10}装|不.{0,6}装|装完|安装[之以]?后|装好[了没]|安装[的时]|是否|会不会|影响|冲突|装过|有必要|不用|取消|暂停|卸载|删除|重装|能否安装|装不上|装不了|失败|报错|为什|怎么|如何|教程|步骤|安全吗|风险|解释|检查一下|想知道|需要安装|能装吗|能不能装[？?]?$|建议|推荐|帮我找|搜索|does |can i |how |uninstall|do not|don['’]t/.test(s))return null
 if(!/(?:安装|(?:帮我|给我|直接|你来|来|替我|麻烦你|帮忙|请你|请|把它|把这个)装|^装|装上|装一下|装好|装到|装进|\binstall\b)/.test(s)&&!(previous?.local&&index!==null))return null
 if(/^(?:装的|装了|装饰|装备|装扮|安装过|安装了|安装包|安装路径|安装后|装好[了没])/.test(s)&&!/(帮我|给我|请|直接)/.test(s))return null
 return {s,index,downloaded:/下好|已下|下载的|刚下|下载完|本地|缓存|压缩包|downloaded/.test(s)}
}
function selectLocal(req,t,id){
 const {s,index,downloaded}=req
 const norm=v=>String(v||'').toLowerCase().replace(/[^\p{L}\p{N}]/gu,'')
 const text=norm(s)
 const all=db.packs.filter(p=>(id==='general'||p.game===id)&&byId(p.game)?.rule.folder)
 const ready=all.filter(p=>p.cached&&!p.installed)
 const named=all.filter(p=>(norm(p.name).length>=3&&text.includes(norm(p.name)))||(p.mod&&new RegExp('#'+p.mod+'(?![0-9])').test(s)))
 const last=t.turns.at(-1)
 const cards=last?.reply?.picks||[]
 if(!named.length&&last?.local&&index!==null){
    const p=pack(last.local[index])
    return {items:p&&ready.includes(p)?[p]:[],missing:true}
 }
 const remote=!downloaded&&!named.length?cards.filter(p=>norm(p.name).length>=3&&text.includes(norm(p.name))):[]
 const card=!downloaded&&!named.length&&(t.focus||(index!==null?cards[index]:remote.length===1?remote[0]:cards.length===1&&/这个|它|这款|这个吧|上面|刚才|就装|第一个/.test(s)?cards[0]:null))
 if(!card&&!downloaded&&!named.length&&cards.length&&(index!==null||/这个|它|上面|刚才/.test(s)))return {items:[],cards}
 if(card){
    const choices=all.filter(p=>p.game===card.game&&p.mod===card.modId&&p.cached)
    if(!choices.length)return {items:[],card}
    return {items:choices.filter(p=>!p.installed),installed:choices.find(p=>p.installed)}
 }
 const items=named.length?named.filter(p=>p.cached&&!p.installed):ready
 if(index!==null)return {items:items[index]?[items[index]]:[],missing:true}
 // Don't silently substitute the sole cached file when the user names another mod.
 const rest=s.replace(/(?:请你|请|能不能|可以|麻烦你|麻烦|帮忙|帮我|帮|替我|给我|直接|我|你来|你|能|把|将|刚刚|刚才|刚|已经|已|之前|下载完成|下载完|下载|下好|本地|缓存|这个|那个|一个|这款|当前|选中|文件|压缩包|游戏|模组|安装包|安装|一下|一键|自动|装上|装好|装|起来|上|吧|了|吗|的|它|到|好|下|mod|please|install|this|it|the|downloaded)/gi,'')
 return {items,installed:named.find(p=>p.installed),pending:named.find(p=>!p.cached),uncertain:!named.length&&!!norm(rest)}
}
function localCard(turn,index){
 const rows=turn.local.map(key=>pack(key)).filter(p=>p&&byId(p.game)).map(p=>
   `<div class="row wrap"><div class="grow"><b>${esc(p.name)}</b><div class="sub">${esc(title(byId(p.game)))}　${esc(p.version)} · ${bytes(p.size)}</div></div>${p.installed?btn('manage','已安装 · 管理','Boxes','',p.game):btn('chat-local','检查并安装','PackagePlus','tinted',index+'/'+p.key)}</div>`)
 if(rows.length)return `<article class="choice installChoice">${rows.join('')}</article>`
 if(turn.installed)return btn('manage','管理模组','Boxes','tinted',turn.installed)
 if(turn.pending)return btn('quickPack','下载并安装','PackagePlus','tinted',turn.pending)
 if(turn.reply.picks.length)return ''
 return (byId(chatId)?.rule.folder?btn('import','选择已下载的文件','FolderInput','tinted',chatId):btn('importAsk','选择游戏和文件','FolderInput','tinted'))+btn('toqueue','模组中心','Boxes','ghost',chatId==='general'?'all':chatId)
}
async function chatPreview(turn,key){
 const p=pack(key)
 if(!p||!turn.local.includes(key)||!p.cached||p.installed)throw Error('安装包状态已变化，请重新选择。')
 const items=queueRequirements(p).filter(x=>x.cached)
 return installLocal(items,false,null,{item:turn,chat:chatId,game:p.game})
}
async function localChatInstall(t,id,msg,req){
 const last=t.turns.at(-1)
 if(!t.focus&&!req.downloaded&&last?.report?.plans?.length&&!last.receipt&&req.index===null&&/这个方案|按.{0,5}方案|你来装|帮我装|直接装|确认安装/.test(req.s)){
   return chatAction('install',String(t.turns.length-1))
 }
 const {items,installed,pending,card,cards,uncertain,missing}=selectLocal(req,t,id)
 const auto=items.length===1&&!uncertain
 const answer=auto?'找到「'+items[0].name+'」了。我先检查前置和游戏目录，等你确认后再写入。':
   items.length?(uncertain?'我还不能确定你指的是哪一个。下面是已下载的包，点选要装的就行。':'有几个包可以装。选一个，或直接说“第一个”。'):
   installed?'「'+installed.name+'」已经装过了。可以查看启用状态和文件。':
   pending?'「'+pending.name+'」还在下载清单里。下载完成后可以继续安装。':
   cards?'你指的是哪一款？在对应卡片上点「一键安装」就能继续。':
   card?'这款还没入库。点「一键安装」可以一起检查主文件和前置。':
   missing?'没找到对应的那一项，请重新选择文件。':'我没找到匹配的待安装包。如果文件已经下好了，可以直接选中它。'
 const turn={user:msg,local:items.map(p=>p.key),installed:installed?.game,pending:pending?.key,reply:{answer,picks:cards||(card?[card]:[])}}
 t.turns.push(turn);t.focus=null;t.error='';t.draft='';render()
 if(auto)return chatPreview(turn,items[0].key)
}
