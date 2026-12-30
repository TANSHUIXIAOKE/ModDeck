// Decide from the user's current message only. An assistant's prose, page
// content, or an arbitrary card marker cannot initiate network operations.
function assistantRoute(text,t,id){
 if(t.report)return null
 const s=text.trim().toLowerCase(),last=t.turns.at(-1)
 const local=localRequest(text,last)
 const excluded=/(?:先问|先看|先确认|先告诉|只推荐|只下载|仅下载|先别|能否实现|功能吗|教程|步骤|失败|报错|为什|不能安装|装不了|装不上|卸载|重装|安装[之以]?后|安装时|安全吗|假如|如果|是否|\b(?:do not|don['’]t|how to|how can|uninstall)\b)/i
 const deny=/(?:不要|别|无需|不用|不想|先不|禁止|不许|取消|停止|暂缓|暂时不|不需要|不准|不可|不可以|不打算|不必|不希望)[^，。！？,.!?]{0,12}(?:下载|安装|装上|帮我装|给我装|直接装|自动装|装一下|装这个)|(?:不要|别|不想|先不|取消|停止)装|只(?:想|要)?(?:看|找|推荐|了解|咨询|查询|问|下载)|without (?:downloading|installing)/
 const advice=/(?:怎么|如何|能否|可不可以|能不能).{0,12}(?:下载|安装)|(?:支持|功能|方法|能不能|能否|流程|可以吗|需要什么|要求|注意事项)[?？。]*$|(?:有没有|支持|推荐).{0,15}(?:可以|能|一键)下载安装/
 if(excluded.test(s)||deny.test(s)||advice.test(s)&&!/(?:能不能|可不可以|能否)帮我/.test(s))return null
 const requested=/(?:下载|帮我下|给我下|下一个|找到|找个|找一个|download).{0,130}(?:安装|装上|装一下|装好|装进|并装|给我装|帮我装|\binstall\b)/i.test(s)
 const directive=/(?:帮我|帮忙|给我|替我|麻烦|请|直接|一键|自动|你来|我要|我想|^给|^把|^装|^下载安装|^下载并安装|^下载后安装|^安装|^install\b|^download\b|please|can you)/i.test(s)
 const follow=last?.seeking&&/^(?:就|选|装|就选|那就)?第\s*(?:[一二两三四]|\d+)\s*(?:个|款|项)?[吧。！! ]*$/.test(s)
 const delegated=(requested||local||/(?:帮我|给我|替我|请|麻烦).{0,120}(?:装个|装一个|装到|装进|装上|装一下|装好|安装)/.test(s))&&directive||follow
 if(!delegated)return local?{local}:null
 if(local&&(local.downloaded&&(!requested||/刚下载|已经下载|已下载|下载好|下载完|下好了|本地|缓存/.test(s))||
   last?.local&&local.index!=null&&!requested||last?.report&&!requested))return {local}
 if(!t.search){
   if(local&&!requested)return {local}
   return {notice:'这次需要查 N 站。请把“仅聊天”切换到“按需查 N 站”，再发一次需求。'}
 }
 const url=s.match(/https:\/\/(?:www\.)?nexusmods\.com\/([a-z0-9]+)\/mods\/([1-9]\d{0,8})(?=[/?#\s，。！？]|$)/)
 const numbers=[...s.matchAll(/#([1-9]\d{0,8})(?!\d)/g)]
 const explicit=url||numbers.length>0
 if(explicit){
   if(numbers.length>1||(s.match(/https:\/\//g)||[]).length>1||url&&numbers.length)return {notice:'请一次指定一个主模组，我会一起处理它的必需前置。'}
   const game=url?games().find(g=>g.rule.nexus===url[1]):byId(id)
   if(!game||id!=='general'&&id!==game.id)return {notice:'请先在对话顶部选择与模组对应的游戏，再发一次编号或网址。'}
   const modId=Number(url?url[2]:numbers[0][1])
   return {target:{game:game.id,domain:game.rule.nexus,modId,name:'Nexus #'+modId}}
 }
 const cards=last?.reply?.picks||[]
 const order=s.match(/第\s*([一二两三四]|\d+)\s*(?:个|款|项)?/)
 if(cards.length&&order){
   const i=Number(order[1])||'零一二三四'.indexOf(order[1].replace('两','二'))
   return cards[i-1]?{target:cards[i-1]}:{notice:'这组推荐里没有这一项，请按卡片顺序再选一次。'}
 }
 const refers=/这个|这款|它|刚才那个|就这个|上面那个|^(?:请|帮我|直接|给我)?(?:装(?:一下)?|下载并?安装)[吧。！! ]*$|install (?:it|this)/i.test(s)
 const names=cards.filter(c=>c.name.length>=3&&s.includes(c.name.toLowerCase()))
 if(names.length===1)return {target:names[0]}
 if(t.focus&&(refers||requested&&s.length<12))return {target:t.focus}
 if(refers&&cards.length===1)return {target:cards[0]}
 if(refers&&cards.length>1)return {choices:cards}
 if(local&&!requested){
   const match=selectLocal(local,t,id)
   if(match.card)return {target:match.card}
   if(match.pending?.mod)return {target:{game:match.pending.game,domain:byId(match.pending.game)?.rule.nexus,modId:match.pending.mod,name:match.pending.name}}
   if(!match.uncertain||!db.prefs.model)return {local}
 }
 if(!db.prefs.model)return {notice:'按功能帮你找合适的模组需要连接模型。也可以选好游戏后直接发“帮我下载安装 #8”或贴 N 站模组网址。'}
 return {seek:true}
}
function assistantTurn(t,msg,answer,picks=[]){
 const item={user:msg,seeking:true,reply:{answer,picks}}
 t.turns.push(item);t.draft='';t.error='';t.focus=null;render()
 return item
}
function assistantTarget(card,id){
 const g=byId(card.game)
 if(!g||!g.rule.folder||!card.domain||g.rule.nexus!==card.domain||id!=='general'&&g.id!==id)return '这款模组对应的游戏不在当前可安装的游戏库里。请先切换或添加游戏。'
 if(!Number.isSafeInteger(card.modId)||card.modId<1||card.canQueue===false||card.game==='2054970'&&card.modId===1)return '这款模组需要在作者页核实，请先查看原页的安装要求。'
 if(card.adultContent&&db.prefs.rating==='standard')return '当前分级设置不包含这款模组，已暂停。'
 if(db.resume&&!watching.size)return '还有上一次的网页下载。请先在游戏库点「继续上次下载」，继续匹配或结束任务。'
 if(watching.size||transfers)return '另一个下载任务仍在进行。完成后可从卡片继续。'
 return ''
}
async function beginAssistantInstall(item,card,id){
 const blocked=assistantTarget(card,id)
 if(blocked){item.reply.answer+='\n\n'+blocked;render();return}
 const origin={item,chat:id,game:card.game}
 if(!db.packs.some(p=>p.game===card.game&&p.mod===card.modId&&(p.installed||p.cached))){
   await trackTask(card.game,[],'resolve',card.modId)
   if(page!=='ai'||chatId!==id||item.stopped)return
 }
 return resolve(card.modId,'',card.game,true,origin)
}
async function routeAssistantInstall(t,id,msg,route){
 if(route.local)return localChatInstall(t,id,msg,route.local)
 if(route.choices)return assistantTurn(t,msg,'你想装哪一款？可以回复“第二个”或点选下面的卡片。',route.choices)
 if(route.notice)return assistantTurn(t,msg,route.notice)
 const c=route.target
 const item=assistantTurn(t,msg,'我来核对「'+c.name+'」和它需要的前置。已下载的文件会优先复用。',c.title?[c]:[])
 return beginAssistantInstall(item,c,id)
}
