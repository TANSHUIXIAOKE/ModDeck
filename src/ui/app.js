'use strict'
const $=s=>document.querySelector(s), $$=s=>Array.from(document.querySelectorAll(s))
const esc=x=>String(x??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
const icon=(n,size=18)=>`<svg width="${size}" height="${size}" viewBox="0 0 24 24" stroke="currentColor" fill="none" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths[n]||paths.Box}</svg>`
const steam=`<svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor"><path d="M12 0A12 12 0 0 0 0 11l6.5 2.7a3.5 3.5 0 0 1 2-.6l3-4.4a4.6 4.6 0 1 1 4.6 4.6l-4.3 3a3.5 3.5 0 0 1-6.9.5L.3 15A12 12 0 1 0 12 0M16 5.6a3.1 3.1 0 1 0 0 6.2 3.1 3.1 0 0 0 0-6.2M13.7 8.7a2.3 2.3 0 1 1 4.6 0 2.3 2.3 0 1 1-4.6 0M7.2 14.5l1.9.8a1.6 1.6 0 0 1-1.2 3l-1.8-.8a2.5 2.5 0 1 0 1.1-3"/></svg>`
const btn=(action,label,i='',style='',value='',title='')=>`<button class="${style}" data-act="${action}" data-v="${esc(value)}" title="${esc(title||label)}" aria-label="${esc(title||label)}">${i?icon(i):''}${esc(label)}</button>`
const link=(url,label='作者页面',i='ExternalLink')=>btn('open',label,i,'ghost',url)
const pill=(s,style='')=>`<span class="pill ${style}">${esc(s)}</span>`
const empty=(i,title,desc,actions='')=>`<div class="empty">${icon(i,34)}<h3>${esc(title)}</h3><p>${esc(desc)}</p><div class="row">${actions}</div></div>`
const bytes=n=>n<1024?n+' B':n<1048576?(n/1024).toFixed(1)+' KB':n<1073741824?(n/1048576).toFixed(1)+' MB':(n/1073741824).toFixed(2)+' GB'
const dia=$('dialog'),native=window.chrome.webview
let seq=0,timer,transfers=false,activeKey='',progress='',stop=false
const watching=new Map()
const jobs=new Map()
function rpc(action,params={}){
  return new Promise((resolve,reject)=>{const id=++seq;jobs.set(id,{resolve,reject});native.postMessage({id,action,...params})})
}
const fire=action=>native.postMessage({id:0,action})
let concealed=false
native.addEventListener('message',({data:m})=>{
 if(m.eventName==='privacyLocked'){
   concealed=true
   for(const box of $$('#reviewed,#trust'))box.checked=false
   for(const input of $$('input[type=password]'))input.value=''
   return
 }
 if(m.eventName==='privacyUnlocked'){
   concealed=false
   if(watching.size)pollInbox()
   else detectRecent(true)
   return
 }
 if(m.eventName==='agentProgress'){
   if(agentTask&&!agentTask.stopped)agentTask.panel.textContent=m.message
   return
 }
 if(m.eventName==='creatorProgress')return creatorProgress(m.message)
 if(m.eventName==='chatProgress'||m.eventName==='chatText')return chatUpdate(m)
 if(m.eventName==='notice')return toast(m.message)
 if(m.eventName==='progress'){progress=m.total>0?Math.floor(100*m.got/m.total)+'%':bytes(m.got);if($('#progress'))$('#progress').textContent=progress;return}
 const job=jobs.get(m.id);if(!job)return
 jobs.delete(m.id)
 m.error?job.reject(Error(m.error)):job.resolve(m.result)
})
function toast(msg){$('#toast').textContent=msg;$('#toast').classList.add('on');clearTimeout(timer);timer=setTimeout(()=>$('#toast').classList.remove('on'),4100)}
function modal(title,content,footer='',wide=false){
 dia.className=wide?'wide':''
 dia.innerHTML=`<div class="row between"><h2>${esc(title)}</h2>${btn('dismiss','','X','bare','','关闭')}</div><div class="modalbody">${content}</div>${footer?`<footer>${footer}</footer>`:''}`
 if(!dia.open)dia.showModal()
}
const menu={studio:['创作工作台','WandSparkles'],home:['游戏库','LayoutGrid'],discover:['发现模组','Compass'],manage:['模组管理','Boxes'],queue:['模组中心','ArrowDownToLine'],ai:['模组助手','Sparkles'],settings:['设置','Settings'],help:['使用指南','CircleHelp']}
let searchScope='all',searchOrder='best',searchPage=1,queryDraft=''
let db,page='home',game='',heroIndex=0,tab='all',sort='recent',list=false,filter='',mode='normal',q='',results=null,searchNo=0,resolving=0,request=null,preview=[],loading=false,problem='',scope='all',current='',confirmAction=null
const games=()=>db.library.games
const byId=id=>games().find(g=>g.id===id)
const G=()=>byId(game)
const installs=g=>db.packs.filter(p=>p.game===g.id&&p.installed)
const installedCount=g=>installs(g).length+g.external.filter(e=>e.item).length
const isFav=g=>db.prefs.favorites.includes(g.id)
const heroGames=()=>[...games().filter(g=>g.rule.nexus),...games().filter(g=>!g.rule.nexus&&!g.tool)].slice(0,5)
const initial=()=>heroGames()[0]||games()[0]
const title=g=>g.rule.title+(g.id==='3065170'?' · 测试版':'')
const cover=(g,art='icon')=>g?.[art]?`<img src="${esc(g[art])}" class="${art}" alt="">`:gameArtwork(g,art)
function choose(v){if(v&&byId(v)&&v!==game){game=v;results=null;q='';queryDraft='';problem='';searchPage=1;searchOrder='best';searchScope='all';searchNo++;loading=false}}
function nav(p,v,section){
 if(page==='studio'&&studioDirty()){studioSave().then(()=>nav(p,v,section)).catch(e=>toast(e.message));return}
 if(p==='settings'&&page!=='settings'){
   returnPage=page
   settingsGroup=['studio','ai'].includes(page)?'model':page==='queue'?'download':'library'
 }
 if(p==='hub'){
   if(db.resume&&hubTab==='discover')return showBrowserTask()
   const tasks=db.packs.filter(x=>x.game===game)
   return goTab(hubTab==='discover'&&readyItems(tasks).length?'ready':hubTab)
 }
 if(p==='queue'){
   if(scope!=='all'&&!byId(scope))scope='all'
   if(scope!=='all')choose(scope)
   queueTab=section||(db.resume||missingItems(subset()).length?'downloads':'ready')
 }else choose(v)
 if(!byId(game))game=initial()?.id||''
 if(p==='ai'&&v&&byId(v))chatId=v
 page=p
 if(inHub())hubTab=page==='queue'?queueTab:page
 dia.close();render();$('#scroll').scrollTop=0
 if(p==='studio'&&!workState)loadStudio().catch(e=>toast(e.message))
 if(p==='discover'&&!results&&!loading&&G()?.rule.nexus)search(queryDraft)
}
function header(){
 const back=page==='settings'?returnPage:'home'
 $('header').innerHTML=`<div class="headtitle" data-drag>${page!=='home'?btn('nav','','ChevronLeft','bare',back,'返回'+(['manage','discover','queue'].includes(back)?'模组中心':menu[back][0])):''}<h1>${inHub()?'模组中心':menu[page][0]}</h1></div>
 ${inHub()?hubGamePicker()+hubTools():''}
 ${page==='home'?`<label class="find">${icon('Search',17)}<input id="find" placeholder="搜索游戏" value="${esc(filter)}"><kbd>Ctrl K</kbd></label>${btn('scan','','ScanLine','bare','','重新扫描游戏')+btn('libraryMenu','添加游戏','Plus','secondary')}`:''}
 <div class="win">${btn('lock','','LockKeyhole','bare','','锁定并保留页面 · Ctrl L')}${btn('min','','Minus','bare','','最小化')}${btn('max','','Square','bare','','最大化 / 还原')}${btn('close','','X','bare','','关闭')}</div>`
}
function hero(g){
 if(!g)return ''
 const recent=heroGames()
 return `<article class="banner">${cover(g,'hero')}<div class="shade"></div><div class="heroInfo">
 <div class="eyebrow"><i></i>近期游玩</div><h2 class="${g.rule.title.length>10?'smalltitle':''}">${esc(g.rule.title)}</h2>
 <div class="meta">${g.manual?icon('FolderOpen')+' 手动添加':steam+' Steam'} <em></em>${g.minutes?icon('Clock3',16)+' '+(g.minutes/60).toFixed(1)+' 小时 <em></em>':''}${icon('Box',16)}${installedCount(g)} 个模组</div>
 <div class="actions">${g.rule.nexus?btn('discover','发现模组','Compass','primary',g.id):''}${btn('manage',g.rule.method==='read'?'查看详情':'管理模组','Boxes','glass',g.id)}${g.manual?btn('show','','FolderOpen','glass square',g.id,'游戏目录'):btn('play','','Play','glass square',g.id,'通过 Steam 启动')}</div></div>
 ${recent.length>1?`<div class="dots">${recent.map((h,i)=>`<button title="${esc(title(h))}" data-act="slide" data-v="${i}" class="${h.id===g.id?'active':''}"></button>`).join('')}</div><div class="arrows">${btn('slide','','ChevronLeft','round',(heroIndex+recent.length-1)%recent.length,'上一款')+btn('slide','','ChevronRight','round',(heroIndex+1)%recent.length,'下一款')}</div>`:''}</article>`
}
function home(){
 if(!games().length)return (db.resume?browserPanel():'')+empty('FolderSearch','还没有找到游戏','启动时会自动读取本机 Steam 库。也可以添加一个库或单个游戏目录。',btn('libraryMenu','添加游戏','FolderPlus','primary')+btn('scan','重新扫描','ScanLine'))
 const tabs=[['all','全部游戏',games().filter(g=>!g.tool).length],['fav','收藏',games().filter(isFav).length],['tools','工具',games().filter(g=>g.tool).length]]
 return `<div id="featured" ${filter?'hidden':''}>${hero(heroGames()[heroIndex]||initial())}</div>${homeTasks()}${!filter&&!db.resume?taskShelf(''):''}<div class="bar">
 <div class="tabs">${tabs.map(([id,t,n])=>`<button data-act="tab" data-v="${id}" class="${tab===id?'active':''}">${t}${n?`<small>${n}</small>`:''}</button>`).join('')}</div>
 <div class="row"><label class="sort">${icon('ArrowDownWideNarrow',17)}<select id="sort" aria-label="排序">${[['recent','最近游玩'],['name','游戏名称'],['mods','模组数量']].map(([id,t])=>`<option value="${id}" ${sort===id?'selected':''}>${t}</option>`).join('')}</select>${icon('ChevronDown',15)}</label>
 <div class="layout">${btn('layout','','LayoutGrid',list?'':'on','grid','网格视图')}${btn('layout','','List',list?'on':'','list','列表视图')}</div></div></div>
 <div id="cards">${cards()}</div>`
}
function cards(){
 const items=games().filter(g=>(tab==='fav'?isFav(g):tab==='tools'?g.tool:!g.tool)&&(title(g)+' '+g.name+' '+g.id).toLowerCase().includes(filter.toLowerCase()))
 if(sort==='name')items.sort((a,b)=>title(a).localeCompare(title(b),'zh-CN'))
 if(sort==='mods')items.sort((a,b)=>installedCount(b)-installedCount(a))
 if(!items.length)return empty('SearchX',filter?'没有匹配的游戏':'这里还没有游戏',filter?'试试中文名、英文名或 Steam 编号。':'点击游戏卡片上的心形图标即可收藏。',btn('clear','查看全部游戏'))
 return `<div class="cards ${list?'list':''}">${items.map(g=>{
  const status=g.rule.method==='read'?'只读':g.rule.workshop&&!g.rule.folder?'创意工坊':g.rule.label
  return `<div class="gamecard" data-act="manage" data-v="${g.id}" tabindex="0" role="button" aria-label="${esc(title(g))}"><div class="art">${cover(g,'cover')}</div>
  ${btn('fav','','Heart','heart '+(isFav(g)?'loved':''),g.id,isFav(g)?'取消收藏':'收藏游戏')}
  <div class="cardbody"><div class="cardtitle">${esc(title(g))}</div><div class="sub">${icon('Box',15)}${installedCount(g)} 个模组 <i></i><span title="${esc(status)}" class="${status==='只读'?'amber':''}">${esc(status)}</span></div></div>
  ${btn('options','','Ellipsis','bare',g.id,'游戏操作')}</div>`}).join('')}</div>`
}
function render(){
 sidebar();header()
 $('#hub').innerHTML=inHub()?hubBar():''
 $('#hub').hidden=!inHub()
 $('#view').innerHTML=({home,studio,discover,ai:chatPage,manage,queue,settings,help})[page]()
 renderRecent()
 if(page==='settings')selectSettings(settingsGroup)
 if(page==='ai')positionChat()
 if(page==='studio'&&$('#workChat'))$('#workChat').scrollTop=$('#workChat').scrollHeight
}
function moreSources(g){
 return (g.rule.nexus?link('https://www.nexusmods.com/'+g.rule.nexus,'Nexus Mods'):'')+(g.rule.workshop?link('https://steamcommunity.com/app/'+g.id+'/workshop/','创意工坊'):'')+(g.rule.loaderUrl?link(g.rule.loaderUrl,g.rule.loader):'')+(g.rule.reference?link(g.rule.reference,'规则来源','BookOpen'):'')
}
function options(g){
 modal(title(g),`<div class="art mini">${cover(g,'cover')}</div><p>${esc(g.rule.tips)}</p><div class="row wrap">${moreSources(g)}</div>`,btn('show','游戏目录','FolderOpen','',g.id)+(g.manual?btn('forgetGame','移出库','Trash2','',g.id):btn('play','启动游戏','Play','',g.id))+btn('manage','查看已安装','Boxes','primary',g.id))
}
function catalogPicker(id,label,choice,options){
 return `<label class="catalog-picker"><span>${label}</span><select id="${id}" aria-label="${label}">${options.map(([k,v])=>`<option value="${k}" ${choice===k?'selected':''}>${v}</option>`).join('')}</select>${icon('ChevronDown',14)}</label>`
}
function ratings(){
 return catalogPicker('rating','分级',db.prefs.rating,[['all','全部分级'],['standard','仅普通'],['adult','仅成人标记']])
}
function discover(){
 const g=G()
 if(!g?.rule.nexus)return empty('Compass','这款游戏没有关联 N 站',g?.rule.tips||'请先添加游戏。',g?moreSources(g):btn('nav','游戏库','Library','','home'))
 const suggestions=g.id==='2054970'?[['查看游戏时间','clock'],['调整镜头距离','camera'],['隐藏头盔','helmet'],['前置框架','REFramework']]:[['界面优化','UI'],['中文翻译','Chinese'],['模组菜单','menu'],['加载器','loader']]
 return `<div class="searchBox hubSearch">
 <form id="searchform" class="row">${icon('Search',20)}<input id="q" value="${esc(queryDraft)}" maxlength="2048" autocomplete="off" placeholder="输入模组名、功能、作者、编号或 N 站链接"><button type="button" data-act="resetQuery" class="bare" title="清空搜索" aria-label="清空搜索" ${queryDraft?'':'hidden'}>${icon('X',16)}</button><button class="primary" type="submit">搜索${icon('ArrowRight')}</button></form>
 <div class="row wrap hints">${suggestions.map(([cn,en])=>btn('hint',cn,'','chip',en)).join('')}</div>
 <div class="catalog-bar row wrap">${catalogPicker('matchScope','搜索范围',searchScope,[['all','综合'],['title','仅标题'],['description','说明'],['author','作者 / 上传者']])}
 ${ratings()}<div class="grow"></div>${catalogPicker('matchOrder','排序',searchOrder,[['best',q?'相关度':'近 30 天热门'],['popular','累计下载量'],['endorsed','累计推荐量'],['updated','最近更新'],['new','最新发布']])}</div></div>
 ${loading?empty('LoaderCircle','正在查询 Nexus Mods…',''):
 problem?empty('CircleAlert','暂时无法搜索',problem,btn('retry','重试','RefreshCw')+btn('directAsk','打开 N 站下载','Download','primary',g.id)):
 results?resultCards():''}
 <div class="sectionTitle">其他来源</div><div class="rows">${db.catalog.map((x,i)=>x.game!==game?'':`<div class="line"><div class="appicon">${icon(x.icon,21)}</div><div class="grow"><b>${esc(x.name)}</b><p>${esc(x.description)}</p></div>${link(x.url,x.source)}${x.gitId?btn('offer','下载','Download','',i):''}</div>`).join('')||'<p>暂无其他来源。</p>'}</div>`
}
function pager(){
 const {page:current,pages}=results
 if(pages<=1)return ''
 return `<div class="row pageControls">${current>1?btn('resultPage','','ChevronLeft','bare',current-1,'上一页'):''}<span>${current} / ${pages}</span>${current<pages?btn('resultPage','下一页','ChevronRight','tinted',current+1):''}</div>`
}
function resultCards(){
 const {matches,terms,total,hidden,notice,link:original,exactTitles}=results
 const chart={best:'近 30 天发布 · 按下载量',popular:'累计下载榜',endorsed:'累计推荐榜',updated:'最近更新',new:'最新发布'}
 const fallback=original?link(original,'在 N 站查看原页'):link('https://www.nexusmods.com/'+G().rule.nexus,'在 N 站查看')
 const broaden=hidden?btn('allRatings','显示全部分级 · 另有 '+hidden+' 项','','ghost accent'):''
 const heading=`<div class="sectionTitle wrap">${q?'搜索结果':chart[searchOrder]} ${pill(total.toLocaleString()+' 项')}${broaden}<div class="grow"></div>${pager()}</div>`+(exactTitles.length?`<div class="row wrap catalog-terms">标题直达 ${exactTitles.map(m=>btn('hint',m.name+'  #'+m.modId+(m.adultContent?'  18+':''),'ArrowRight','tinted',m.modId)).join('')}</div>`:'')
 if(!matches.length)return heading+empty('SearchX',notice||'未找到匹配项',!q&&searchOrder==='best'?'可以查看所有时间的模组。':'请核对当前游戏和分级，或粘贴模组详情页链接。',(!q&&searchOrder==='best'?btn('popularAll','累计下载榜','Download','tinted'):'')+fallback)
 return heading+(terms.length>1?`<div class="catalog-terms">同时检索　${terms.slice(1).map(t=>pill(t,'purple')).join(' ')}</div>`:'')+`<div class="modgrid">${matches.map(m=>`<div class="modcard" data-modid="${m.modId}">
 <div class="modpic">${catalogBadge(G(),m)}${m.thumbnailUrl?.startsWith('https://staticdelivery.nexusmods.com/')?`<img loading="lazy" referrerpolicy="no-referrer" src="${esc(m.thumbnailUrl)}">`:icon('Puzzle',34)}</div>
 <div class="modtext"><div class="mod-name"><h3 title="${esc(m.name)}">${esc(m.name)}</h3>${m.adultContent?pill('18+','gold'):''}</div>
 <div class="sub catalog-meta">${icon('Download',14)} ${Number(m.downloads).toLocaleString()} <i></i><span title="${esc(m.author)}">${esc(m.author||'Nexus Mods')}</span></div>
 <div class="sub">#${m.modId}　·　v${esc(m.version)}</div><p title="${esc(m.summary)}">${esc(m.summary)}</p>
 <div class="row wrap modActions">${btn('open','','ExternalLink','bare',nxLink(G(),m.modId),'N 站原页')+btn('directMod','','Download','bare',m.modId,'直接打开 N 站文件页，不查询前置')+btn('resolve','前置与下载','','ghost',m.modId)+quickButton(game,m.modId)}</div></div></div>`).join('')}</div><div class="row between wrap catalog-end">${fallback}${pager()}</div>`
}
async function changeRating(value){
 try{
  db.prefs.rating=await rpc('rating',{rating:value})
  results=null
  if(page==='discover')return search(queryDraft)
  render()
 }catch(e){toast(e.message);render()}
}
async function search(text,number=1){
 text=text.trim()
 if(/https?:\/\/(?!www\.)[\w.-]+\.nexusmods\.com\//i.test(text)){if($('#q'))$('#q').value='';queryDraft='';return directAsk(game,text)}
 const url=text.match(/^(?:https?:\/\/)?(?:www\.)?nexusmods\.com\/(?:games\/)?([a-z0-9-]+)\/mods\/(\d+)\/?(?:[?#].*)?$/i)
 if(url){
   const slug=url[1].toLowerCase(),id=Number(url[2]),target=games().find(x=>x.rule.nexus===slug)
   text='https://www.nexusmods.com/'+slug+'/mods/'+id
   if(!target){queryDraft='';if($('#q'))$('#q').value='';return modal('游戏未关联',`<p>本机游戏库中没有匹配此链接的游戏。你仍然可以在 N 站查看详情。</p>`,btn('dismiss','返回')+link(text,'打开 N 站原页'))}
   choose(target.id)
 }
 if(text!==q&&(!text||!q))searchOrder='best'
 const id=++searchNo;q=queryDraft=text;searchPage=number;loading=true;problem='';results=null;render();$('#scroll').scrollTop=0
 try{const answer=await rpc('search',{game,text:q,page:number,scope:searchScope,order:searchOrder});if(id===searchNo)results=answer}
 catch(e){if(id===searchNo)problem=e.message}
 finally{if(id===searchNo){
    loading=false
    if(page==='discover'){
       const focused=document.activeElement===$('#q'),pos=$('#q')?.selectionStart
       render()
       if(focused&&$('#q')){$('#q').focus();$('#q').setSelectionRange(pos,pos)}
    }
 }}
}

const nxLink=(g,id)=>'https://www.nexusmods.com/'+g.rule.nexus+'/mods/'+id
async function resolve(mod,include='',sel=game,quick=false,origin=null,carry=[]){
 const keep=new Map()
 if(include)for(const row of $$('.node')){
   const sel=row.querySelector('select')
   if(sel)keep.set(row.dataset.mod,{value:sel.value,checked:row.querySelector('input').checked})
 }
 const id=++resolving
 let reason=''
 modal(carry.length?'补齐前置 · '+carry.at(-1).name:'解析前置',empty('LoaderCircle','正在核对主文件与前置…','读取 N 站文件版本、关联依赖和作者备注。'))
 const operation=$('dialog .modalbody')
 try{
  const reply=await rpc('resolve',{game:sel,mod:+mod,include})
  if(id!==resolving||!dia.open||!operation.isConnected)return
  reply.origin=origin
  reply.carry=carry
  request=reply
  const {nodes,warnings}=reply.plan
  if(quick){
    const selection=quickSelection(reply.plan,db.packs,byId(sel).ready)
    if(!selection.reason||selection.manage)return installPlan(reply)
    reason=selection.reason
  }
  const content=nodes.map(n=>{
    const local=localState(sel,n.modId)
    const files=n.files
    const mainFiles=files.filter(f=>f.category===1)
    const pick=mainFiles.find(f=>f.fileId===local?.pending?.file)||(mainFiles.length===1?mainFiles[0]:mainFiles.find(f=>f.primary))
    const state=local?.text
    const checked=pick&&(!state||quick&&local?.pending&&!local.pending.cached)&&!n.optional&&!(sel==='2054970'&&n.modId===1)&&['VERIFIED','SCAN_PASSED','MANUAL_VERIFICATION','PASSED'].includes(pick.scan)
    return `<div class="node" data-mod="${n.modId}"><div class="row"><label class="grow row"><input type="checkbox" ${checked?'checked':''} ${files.length?'':'disabled'}>${pill(n.main?'主模组':n.optional?'可选':n.external?'站外':'前置',n.main?'purple':'')}<b>${esc(n.name)}</b></label>${state?pill(state,local.tone):''}
    ${n.optional&&!n.external?btn('include','加入并解析','GitBranch','ghost',n.modId):''}${n.url?link(n.url,'原页'):''}</div>
    ${n.notes||n.warning?`<p>${esc([n.notes,n.warning].filter(Boolean).join(' · '))}</p>`:''}
    ${files.length?`<select class="filepick" aria-label="选择版本">${!pick?'<option value="">请选择文件，多个主版本不可同时安装</option>':''}${files.map(f=>`<option value="${f.fileId}" ${pick===f?'selected':''} title="${esc(f.notes)}">${({1:'主文件',2:'更新',3:'可选',6:'其他'})[f.category]} · ${esc(f.name)} · v${esc(f.version)} · ${bytes(f.size)} · ${esc(f.scan)}</option>`).join('')}</select>`:''}</div>`
  }).join('')
  const eligible=byId(sel).rule.folder&&nodes.some(n=>n.main&&n.files.length&&!(sel==='2054970'&&n.modId===1))
  modal(reason?'一键安装 · 核对版本':'前置与下载',`${reason?`<p class="amber">${esc(reason)}</p>`:''}<p>依赖在前，主模组在后。一键安装会复用已下载的主文件与前置，网页下载仍需在 N 站确认。请核对版本、站外要求和可选项。</p>${dependencyTree(sel,nodes.filter(n=>n.main),nodes)}${warnings.map(t=>`<p class="amber">${esc(t)}</p>`).join('')}${content}`,
   btn('queuePlan','仅加入清单')+(db.prefs.hasKey?btn('queuePlan','密钥下载','KeyRound','','key'):'')+btn('queuePlan','依次下载','ArrowDownToLine',eligible?'':'primary','web')+(eligible?btn('installPlan','一键安装','PackagePlus','primary') :''),true)
  for(const row of $$('.node')){
    const prev=keep.get(row.dataset.mod)
    if(prev&&row.querySelector('select')){
      row.querySelector('select').value=prev.value
      row.querySelector('input').checked=prev.checked
    }
  }
 }catch(e){if(id===resolving&&dia.open&&operation.isConnected)modal('前置查询失败',`<p>${esc(e.message)}</p>`,link(nxLink(byId(sel),mod),'打开作者页')+(carry.length?journeyBtn('fill','重试并继续','RefreshCw','primary',sel+'/'+mod):btn('resolveAt','重试','RefreshCw','primary',sel+'/'+mod)))}
}
function manage(){
 const g=G();if(!g)return home()
 const packs=installs(g)
 const outside=inventoryGroups(g.id).flatMap(x=>x.rows.filter(r=>!r.key).map(r=>({...r,origin:r.state})))
 const info=`<div class="panel rule"><div class="row wrap"><h3>${icon('ShieldCheck',21)} 安装规则</h3>${pill(g.rule.label,'purple')}${g.rule.formats?pill(g.rule.formats):''}${g.rule.loader?pill(g.ready?'检测到 '+g.rule.loader+' 文件':'未检测到 '+g.rule.loader,g.ready?'green':'gold'):''}</div>
 <p>${esc(g.rule.tips)}</p><div class="path">${esc(g.root)} · Build ${esc(g.build)}</div><div class="row wrap">${moreSources(g)}${game==='2054970'?btn('resolve','获取 REFramework','GitBranch','ghost accent',8):game==='2272360'?btn('resolve','获取 BepInEx','GitBranch','ghost accent',2):game==='3669870'?btn('resolve','获取 DLL Mod Loader','GitBranch','ghost accent',9):''}</div></div>`
 return `<div class="managedList"><div class="row between wrap manageHead"><div class="row"><h3>本机模组</h3>${pill(g.rule.label,'purple')}${g.rule.loader?pill(g.ready?'已检测加载器':'缺少加载器',g.ready?'green':'gold'):''}</div>
 <div class="row">${btn('show','目录','FolderOpen','ghost',game)}${g.manual?btn('options','游戏选项','Settings2','',game):btn('play','启动游戏','Play','primary',game)}</div></div>`+
 newestInstall(g)+managedTools(g,packs)+
 (packs.length?`<div class="rows">${packs.map(p=>`<div class="line"><div class="appicon">${icon('Box',21)}</div><div class="grow"><b>${esc(p.name)}</b><p>${esc(p.source)} ${esc(p.version)} · ${p.files.length} 个文件 ${p.build!==g.build?' · 游戏已更新，请检查兼容性':''}</p></div>
 ${howButton(p)+btn('packMenu','详情','','ghost',p.key)}${btn('toggle',p.enabled?'已启用':'已停用',p.enabled?'ToggleRight':'ToggleLeft',p.enabled?'tinted':'',p.key)}${btn('uninstall','','Trash2','bare',p.key,'卸载')}</div>`).join('')}</div>`:
 empty('PackageOpen','没有由 ModDeck 安装的模组',g.rule.folder?'从「待安装」完成安装后，在此停用、恢复或卸载。':'此游戏的内容由原平台管理。',readyItems(db.packs.filter(p=>p.game===game)).length?btn('hubTab','查看待安装','PackagePlus','primary','ready'):g.rule.workshop?link('https://steamcommunity.com/app/'+g.id+'/workshop/','浏览创意工坊'):''))
 + (outside.length?`<div class="sectionTitle">外部管理 ${pill(outside.length)}</div><div class="rows">${outside.map(e=>`<div class="line"><b class="grow">${esc(e.name)}</b>${e.item?link('https://steamcommunity.com/sharedfiles/filedetails/?id='+e.item,e.origin):pill(e.origin)}</div>`).join('')}</div>`:'')
 +`</div><details class="rulesPanel" ${!g.rule.folder||!g.ready?'open':''}><summary>${icon('ShieldCheck',17)} 安装规则、前置与来源 ${icon('ChevronDown',15)}</summary>${info}</details>`
}
const pack=key=>db.packs.find(x=>x.key===key)
const subset=()=>db.packs.filter(p=>scope==='all'||p.game===scope)
function directAsk(sel,url=''){
 const choices=games().filter(g=>g.rule.nexus)
 if(!choices.length)throw Error('未找到已关联 N 站的游戏。')
 if(!byId(sel)?.rule.nexus)sel=game
 modal('N 站下载',`<label class="field">目标游戏<select class="filepick" id="directGame">${choices.map(g=>`<option value="${g.id}" ${sel===g.id?'selected':''}>${esc(title(g))}</option>`).join('')}</select></label>
 <label class="field">模组编号、网址或文件直链<input id="directUrl" type="text" autocomplete="off" spellcheck="false" maxlength="8192" placeholder="留空可直接浏览所选游戏的 N 站主页"></label>
 <p>模组网址由默认浏览器打开，请在 N 站选择 Manual Download。粘贴有效文件直链可直接下载到下方目录。</p><div class="path">${esc(db.downloads)}</div><p>自动匹配本次下载。浏览器在其他位置保存时保留原件。</p>
 <div class="path">无需 API Key　·　ZIP / 7Z / RAR　·　单包 ≤ 1 GiB<br>此入口不查询前置，安装前请核对作者要求。</div>`,
 btn('dismiss','取消')+btn('directStart',url?'继续下载':'浏览 N 站','ArrowDownToLine','primary'))
 const input=$('#directUrl')
 input.value=url
 input.oninput=()=>{$('[data-act="directStart"]').lastChild.textContent=input.value.trim()?'继续下载':'浏览 N 站'}
 input.onkeydown=e=>{if(e.key==='Enter')$('[data-act="directStart"]').click()}
 input.focus()
}
async function runDirect(items,intent=null,onlyDownload=false,previous=[]){
 if(db.resume)return modal('已有网页下载',`<p>请先继续或结束「${esc(matchName(db.resume))}」的匹配，再开始下一项。</p>`,btn('dismiss','返回')+flowBtn('focus','查看任务','ArrowRight','primary'))
 if(transfers)throw Error('请先完成正在进行的下载。')
 if(!items.length){toast('所选文件已入库，可从「待安装」继续。');return}
 const received=previous.map(pack).filter(Boolean)
 let cancelled=false,external=false
 transfers=true;stop=false
 try{
  for(const [index,item] of items.entries()){
   activeKey=item.key||'';progress=''
   const caption=items.length>1?`依次下载　${index+1} / ${items.length}`:'N 站下载'
   modal(caption,`<div class="row">${cover(byId(item.game))}<div class="grow"><b>${esc(item.name||title(byId(item.game)))}</b><p id="progress">正在连接 N 站…</p></div></div><p>${intent?'文件齐备后将自动检查并继续安装。含代码或需要核对的包会停下等待确认。':'接收完成后将检查压缩包。确认安装前不会写入游戏目录。'}</p>`,btn('cancelDirect','取消下载','X'))
   if(intent?.origin&&db.prefs.hasKey&&!intent.webOnly&&item.source==='Nexus Mods'){
     const nativeResult=await rpc('fetch',{key:item.key,allowBrowser:true})
     if(!nativeResult.browserRequired){
       db=nativeResult;received.push(pack(item.key))
       if(stop){cancelled=true;break}
       continue
     }
     if(stop){cancelled=true;break}
     intent.webOnly=true
   }
   const result=await rpc('direct',{game:item.game,key:item.key||'',url:item.url||'',
      remaining:items.slice(index+1).map(p=>p.key),received:received.map(p=>p.key),install:intent?.keys||[],only:onlyDownload})
   if(!result){cancelled=true;break}
   if(result.external){
    external=true
    if(result.ticket&&!stop){
      db.resume=result.resume
      watch(result.ticket,items,index,intent,onlyDownload,received)
    }
    else if(result.ticket)db=await rpc('stopMatch',{key:result.ticket})
    else toast('请在系统浏览器下载，完成后点「导入文件」选择压缩包。')
    break
   }
   db=result.state;received.push(pack(result.key));watching.delete(item.key)
   if(stop){cancelled=true;break}
  }
 }catch(e){
   modal('下载未完成',`<p class="amber">${esc(e.message)}</p><p>可以重新打开 N 站文件页确认下载。已完成的文件保留在「待安装」。</p>`,btn('dismiss','返回')+btn('directAsk','重新打开','Download','primary',items[0].game))
   return
 }finally{
   transfers=false;activeKey='';stop=false
   if(page==='queue'||page==='home')render();else{sidebar();if(inHub())$('#hub').innerHTML=hubBar()}
 }
 if(cancelled&&!received.length){dia.close();if(intent){scope=items[0].game;nav('queue',scope,'downloads')}return}
 const sel=items[0].game
 scope=items.every(x=>x.game===sel)?sel:'all';nav('queue',sel,external||cancelled?'downloads':'ready')
 if(external||cancelled||!received.length)return
 if(intent)return installLocal(intent.keys.map(pack),intent.immediate,null,intent.origin)
 if(onlyDownload){toast('文件已进入「待安装」。');return}
 const ready=received.filter(p=>!p.installed)
 if(ready.length&&scope!=='all'&&byId(sel)?.rule.folder)return previewPacks(ready)
 toast(ready.length?'已接收文件，请在模组中心查看。':'相同文件已安装，可在「已安装」中查看。')
}
async function transfer(items){
 if(transfers)return
 stop=false;transfers=true
 try{
  for(const item of items){
    if(stop)break
    activeKey=item.key;progress=''
    if(page==='queue')render()
    try{db=await rpc('fetch',{key:activeKey})}catch(e){toast(e.message);db=await rpc('state')}
  }
 }finally{activeKey='';transfers=false;if(page==='queue'){if(!missingItems(subset()).length&&readyItems(subset()).length)queueTab=hubTab='ready';render()}else sidebar()}
}
let handoff=null,diagnostic=null
async function previewPacks(items,assisted=null,ask=false){
 if(!items.length&&!assisted)return
 handoff=assisted
 modal('检查安装包',empty('LoaderCircle','正在检查文件结构与冲突…',''))
 const sel=assisted?.game||items[0].game
 try{
  preview=assisted?await rpc('recheck',{game:sel,ticket:assisted.item.nextTicket||assisted.item.report.ticket,plan:assisted.plan}):await rpc('preview',{game:sel,keys:items.map(p=>p.key)})
  if(assisted)assisted.item.nextTicket=preview[0].ticket
 }catch(e){dia.close();throw e}
 if(!dia.open)return
 if(ask)return diagnose(sel,!!assisted?.item?.report?.notes,assisted?.item?.user||null,!!assisted?.item?.report?.includeInstalled)
 showInstall(sel,assisted)
}
function showInstall(sel,assisted=null,intro='',caption=''){
 const ok=preview.filter(p=>!p.error)
 const code=ok.some(p=>p.code)
 const html=preview.map(renderPreview).join('')
 const blocked=ok.length!==preview.length
 if(!blocked&&!assisted&&sel==='2054970'&&preview.some(v=>pack(v.key)?.usesHotkeys)&&!preview.some(v=>pack(v.key)?.mod===8))
   return showScriptPlan(sel,html,code)
 modal((caption?caption+' · ':assisted?'助手安装 · ':'安装预览 · ')+byId(sel).rule.title,`${assisted?`<p>${esc(assisted.item.report.plans[assisted.plan-1])} · 已重新检查</p>`:''}${intro}${previewTop(preview)}${neededFiles(sel)}<div class="path">${esc(byId(sel).root)}</div><p>请退出游戏、备份存档并核对作者要求。只新增列出的文件，原文件不会被覆盖。</p>
 ${ok.length!==preview.length?'<p class="amber">存在无法安装的项目。请按下方原因处理，或单独预览其他项目。</p>':''}
 ${!blocked&&preview.some(p=>p.review?.length)?'<label class="row consent"><input type="checkbox" id="reviewed">已对照作者说明核实待确认的前置和文件版本。</label>':''}${!blocked&&code?'<label class="row consent"><input type="checkbox" id="trust">含可执行代码。我已核实文件来源、游戏许可与兼容性，确认信任这些文件。</label>':''}${html}`,
 btn('dismiss','返回')+btn('diagnose',blocked?'让智能体接手':'智能体试装','Sparkles',blocked?'primary':'ghost',sel)+(!blocked?btn('install',(assisted?'确认交给助手安装 ':caption?'确认安装 ':'一键安装 ')+ok.length+' 项','Check','primary',sel):btn('showRules','查看安装规则','ShieldCheck','ghost',sel)),true)
}
function settings(){
 const p=db.prefs
 return `<div class="settings">${settingsTabs()}
 <div class="panel" data-group="download"><h3>${icon('FolderOpen',21)} 下载位置</h3>
 <p>直链、密钥和内置来源从临时文件开始就写入这里。已下载的包保留在原位置。</p>
 <div class="path">${esc(db.downloads)}</div><div class="row">${btn('directory','更改下载位置','Folder','tinted','downloads')+btn('showDownloads','打开目录','FolderOpen')}</div>
 <h3>浏览器接收目录</h3><p>只自动接收由 ModDeck 发起并唯一匹配的下载。其他最近下载的 N 站文件会先提示，点选后才接收。不会修改浏览器设置。</p>
 <div class="path">${browserFolders()}</div><div class="row wrap">${btn('directory','手动指定目录','FolderSearch','','inbox')+flowBtn('autoInbox',db.manualInbox?'恢复自动识别':'重新识别浏览器','RefreshCw','ghost')}</div></div>
 <div class="panel" data-group="download"><div class="row"><h3>${icon('KeyRound',21)} Nexus Mods</h3>${pill(p.hasKey?'已保存密钥':'可选',p.hasKey?'green':'')}<div class="grow"></div>${link('https://www.nexusmods.com/users/myaccount?tab=api','获取个人密钥')}</div>
 <p>「模组中心 → N 站下载」可以直接使用网页或临时文件直链。搜索和查前置使用公开接口，无需密钥。个人密钥只用于验证账户和申请获准的下载链接，在本机加密保存。</p>
 <label class="field">Nexus API Key<input type="password" autocomplete="off" id="nexus" placeholder="${p.hasKey?'已加密保存，留空保持不变':'粘贴个人 API Key'}"></label>
 <div class="row">${btn('checkKey','保存并验证','Cable')}${p.hasKey?btn('clearKey','清除密钥','','ghost','nexus'):''}</div></div>
 <div class="panel" data-group="model"><div class="row"><h3>${icon('Sparkles',21)} 大模型接口</h3>${pill(p.model?'当前 · '+p.model:'当前 · 内置词表','purple')}</div>
 <p>每个服务独立保存密钥。模组助手会发送所选游戏背景、最近最多 12 轮对话和本轮附上的资料。已安装清单默认在本机查看，授权后当前对话会附上更新的清单。按需查询时检索词发给 N 站。安装诊断发送前可查看内容。工作台发送当前项目文本、需求与最近 6 轮对话。模型服务可能收费。</p>
 <div class="providers">${[['deepseek','DeepSeek'],['openai','OpenAI'],['custom','自定义'],['local','仅用词表']].map(([id,name])=>`<label><input type="radio" name="provider" value="${id}" ${p.provider===id?'checked':''}><span>${name}</span></label>`).join('')}</div>
 ${[['deepseek','deepSeek',p.hasDeepSeek,'api.deepseek.com · Chat Completions'],['openai','openAI',p.hasOpenAI,'api.openai.com · Responses API'],['custom','ai',p.hasModelKey,'兼容 Chat Completions 的服务']].map(([id,field,has,description])=>`
 <div data-provider="${id}" ${id===p.provider?'':'hidden'}>
 <div class="row between"><p>${description}</p>${has?btn('clearKey','清除此密钥','Trash2','ghost',id==='custom'?'ai':id):''}</div>
 ${id==='custom'?`<label class="field">基础地址（自动追加 /chat/completions）<input id="endpoint" placeholder="例如 http://127.0.0.1:11434/v1" value="${esc(p.endpoint)}"></label>`:''}
 <div class="row fields"><label class="field">模型名<input id="${id==='custom'?'model':field+'Model'}" placeholder="服务商提供的模型名" value="${esc(id==='custom'?p.customModel:p[field+'Model'])}"></label>
 <label class="field">API Key<input type="password" autocomplete="off" spellcheck="false" id="${field}Key" placeholder="${has?'已加密保存，留空不变':id==='custom'?'本地服务可留空':'填入此平台的个人密钥'}"></label></div></div>`).join('')}
 <p data-provider="local" ${p.provider==='local'?'':'hidden'}>不联系模型服务。常见中英文词会在本机匹配，然后向 N 站发起搜索。</p>
 <div class="row">${btn('testAI','保存并测试','Sparkles')}<div class="grow"></div>${btn('save','保存设置','Save','primary')}</div></div>
 <div class="panel" data-group="privacy"><h3>${icon('LockKeyhole',21)} 隐私保护</h3><p>闲置后锁定窗口并保留当前页面。Windows 锁屏、会话断开或按 Ctrl L 时立即锁定，输入应用口令即可继续。</p>
 <label class="field">闲置自动锁定<select class="filepick" id="idleMinutes">${[5,15,30,60,0].map(t=>`<option value="${t}" ${p.idleMinutes===t?'selected':''}>${t?t+' 分钟':'仅手动或跟随 Windows 锁屏'}</option>`).join('')}</select></label>
 <p>锁定时应用仍在内存中。完全退出请点右上角的 ×。下载目录、导出的 ZIP 和游戏文件在锁定后仍可通过资源管理器访问。</p>
 <div class="row">${btn('password','修改口令','KeyRound')}${btn('lock','立即锁定','LockKeyhole')}</div></div>
 <div class="panel" data-group="library"><h3>${icon('HardDrive',21)} 文件与游戏库</h3><p>应用下载、解压暂存、创作项目和 WebView2 数据</p><div class="path">${esc(db.home)}</div><div class="row">${btn('showHome','打开数据目录','FolderOpen')}${btn('clearTemp','清理暂存','Trash2')}</div>
 <p>个人游戏库　·　启动时自动扫描本机 Steam</p>${libraryList()}
 ${db.library.issues.map(m=>`<p class="amber">${esc(m)}</p>`).join('')}</div></div>`
}
function libraryList(){
 const all=[...new Set([...db.library.roots,...db.prefs.libraries])]
 return `<div class="rows">${all.map(x=>`<div class="line">${icon('HardDrive')}<div class="grow">${esc(x)}</div>${db.prefs.libraries.includes(x)?btn('forgetRoot','移出库','Trash2','ghost',x):pill('自动发现','green')}</div>`).join('')}
 ${db.prefs.personal.map(x=>`<div class="line">${icon('Gamepad2')}<div class="grow">${esc(x.name)}<p>${esc(x.root)}</p></div>${btn('forgetGame','移出库','Trash2','ghost',x.id)}</div>`).join('')}</div>
 <div class="row wrap libraryTools">${btn('directory','添加 Steam 库','FolderPlus')+btn('pickGame','添加单个游戏','Plus','tinted')}</div>`
}
function help(){
 return `<div class="panel guide"><h2>从找到模组到安装</h2>
 <h3>01　游戏库与对话</h3><p>启动时读取当前电脑的 Steam 库。点「添加游戏」补充其他库或单个目录。「模组助手」可以自由聊天，或选一款游戏单独聊。默认按需查 N 站，可以切换为仅聊天。问“我已经装了哪些模组？”可在本机查看版本和启用状态。点输入框旁的「已安装」，核对后选择是否允许当前对话参考。点「已共享清单」可停止共享。聊天记录只在本次会话保留。模型可能出错，请核实作者原文。</p>
 <h3>02　检查前置</h3><p>点「前置与下载」。工具、可选依赖、多版本和站外条件请逐项确认。用「管理模组」检查加载器状态。已存在的同名文件不会被覆盖，检测到文件不代表版本匹配。</p>
 <h3>03　一键安装</h3><p>「模组中心」把发现、下载清单、待安装和已安装放在一起。「一键安装」会按需检查前置和目标目录。可直接安装的简单语言包和 Archive 数据包会在检查通过后部署。脚本和要复核的包仍需确认。请先退出游戏并备份存档。</p><p>「N 站下载」可粘贴模组网址或有效的 N 站文件直链。用「前置与下载 → 依次下载」逐个确认网页下载，完成后一起预览。网页由系统默认浏览器打开，ModDeck 在下载目录和浏览器目录中按编号、格式和清单大小匹配本次下载。无法识别时可手动关联。校验值不能证明文件安全。</p>
 <h3>04　恢复原状</h3><p>先关闭游戏，再从「已安装」停用主模组，最后停用前置。卸载后下载包仍保留，可在「待安装」的更多菜单移除。只处理本应用安装的文件，游戏生成的配置、存档和外部文件会保留。更新前请先备份并核对依赖。已关联的版本可预览切换。</p>
 <h3>安装以后怎么用</h3><p>安装完成点「查看用法」，或在「已安装」点「怎么用」。查看启动步骤、默认按键、作者说明和包内 README。默认按键可能与你的个人设置不同。想读中文时，点「用中文解释」，核对内容后再发送。</p>
 <h3>继续任务与切换版本</h3><p>未完成的安装可从游戏库继续。在「已安装 → 任务与记录」可撤回最近一次安装。点「偏好」设置本游戏的说明和预留空间。在模组「详情」里可以预览切换同一模组的不同已下载版本，两个安装包均会保留。</p>
 <h3>05　助手安装</h3><p>连接模型并开启「按需查 N 站」，可以说“帮我给龙信 2 下载安装一个显示时间的模组”。助手查阅作者说明并核对候选。目标明确时会继续检查前置和下载，多个候选可回复“装第二个”。有权限时优先用已保存的 N 站密钥下载，否则在默认浏览器完成网页确认。回到 ModDeck 核对即将写入的文件。</p><p>安装报错时点「让智能体接手」，需要时勾选作者说明。核对诊断后点「分析并试装」。智能体可选取缓存前置、排除附图、整理脚本外层目录或选取资源版本。本机最多试 3 轮，列出变动供你确认。试装不会运行脚本。未知安装器、存档路径和已有文件冲突都会被拦截。模组在游戏内运行的行为无法保证，请备份存档。</p>
 <h3>06　搜索与分级</h3><p>发现页默认展示近 30 天发布的热门模组。输入关键词可搜索所有时间，也可按作者、标题、说明检索，或输入编号直达。发现页和助手共用「全部分级」「仅普通」「仅成人标记」选项，18+ 标签来自 N 站。搜索可见性与自动安装条件分开判断。</p>
 <h3>07　创作工作台</h3><p>选游戏描述需求，或先试试离线示例。查看候选版的说明、改动与模拟结果。采用只保存项目。安装预览会重新检查真实目录，确认后才部署。可以从“版本”比较还原，或打开“源码”编辑。真实游戏测试前请备份存档。</p><h3>08　继续下载与检查文件</h3><p>重新解锁后点游戏库里的「继续上次下载」，再点「继续匹配」。原请求 24 小时内有效。已下载但没有识别时，点「关联文件」自行选择。到「已安装」点「检查文件」核对清单，再点「配置方案」保存、预览和切换启用组合。撤回仅恢复上一次切换前的组合，与游戏存档无关。</p><h3>隐私与权限</h3><p>本应用使用 Steam 本地清单和封面。只在使用对应功能时访问外部服务。请遵守游戏许可及平台规则，联机和测试客户端请勿修改。个人测试版 2.0.1 · 未经 Steam 或 Nexus Mods 背书。</p>
 ${link('https://help.nexusmods.com/article/114-api-acceptable-use-policy','Nexus API 使用规则')}</div>`
}
function confirmDialog(title,content,label,callback){
 confirmAction=callback
 modal(title,`<p>${esc(content)}</p>`,btn('dismiss','取消')+btn('confirmed',label,'Check','primary'))
}
async function action(a,v){
 if(a.startsWith('job-'))return journeyAction(a.slice(4),v)
 if(a.startsWith('flow-'))return flowAction(a.slice(5),v)
 if(a.startsWith('chat-'))return chatAction(a.slice(5),v)
 if(a.startsWith('work-'))return workAction(a.slice(5),v)
 const p=pack(v)
 switch(a){
 case 'lock':case 'min':case 'max':case 'close':fire(a);return
 case 'password':if(await rpc(a))toast('已更新口令，原有配置已保留。');return
 case 'clearTemp':toast('已清理 '+bytes(await rpc(a))+' 暂存文件，已停用模组保留。');return
 case 'nav':nav(v,undefined,v==='queue'?queueTab:undefined);return
 case 'hubTab':return goTab(v)
 case 'showRules':{nav('manage',v);const box=$('.rulesPanel');if(box){box.open=true;box.scrollIntoView({block:'nearest'})}return}
 case 'allTasks':return goTab(v,true)
 case 'hubGame':return nav(byId(v).rule.nexus?'discover':'manage',v)
 case 'packMenu':return packMenu(p)
 case 'settingsTab':return selectSettings(v)
 case 'createFor':
   if(writingMod)throw Error('请先等待当前创作完成。')
   if(workPrompt&&ideaGame!==v)return confirmDialog('切换创作游戏','未发送的文字会保留在输入框。当前项目文件不会改变。','继续',()=>{ideaGame=v;studioMode='start';nav('studio',v)})
   ideaGame=v;studioMode='start';workError='';nav('studio',v);return
 case 'talk':nav('ai',v);return
 case 'diagnose':return diagnose(v)
 case 'agentRun':return startAgent(v)
 case 'agentRetry':return retryAgent()
 case 'agentStop':return stopAgent()
 case 'sendReport':{
   if(askingGame)throw Error('请等当前助手回复完成。')
   if(diagnostic.notes!==$('#includeNotes').checked||diagnostic.includeInstalled!==$('#includeInstalled').checked)throw Error('正在更新诊断内容，请稍候。')
   const t=thread(v),question=$('#diagnosticQuestion').value.trim()
   t.focus=null;t.report=diagnostic;t.draft=question||'帮我看下这份安装诊断，哪种装法合适？有风险的话先告诉我。'
   chatId=v
   if(!db.prefs.model){nav('settings');selectSettings('model');toast('连接模型后请返回模组助手，诊断已放入草稿。');return}
   nav('ai',v);return chatAction('send')
 }
 case 'manage':case 'discover':nav(a,v);return
 case 'toqueue':scope=v;nav('queue',v);return
 case 'play':await rpc(a,{game:v});return
 case 'open':await rpc(a,{url:v});return
 case 'dismiss':if(agentTask)return stopAgent()
   if($('#guideMaterial'))fire('stopAgent')
   if(transfers&&$('[data-act="cancelDirect"]')){stop=true;fire('cancel');return}
   diagnosticNumber++;dia.close();return
 case 'cancelDirect':stop=true;fire('cancel');return
 case 'options':options(byId(v));return
 case 'slide':
    heroIndex=+v
    $('#featured').innerHTML=hero(heroGames()[heroIndex])
    $('.libraryActions').outerHTML=homeTasks()
    return
 case 'fav':db=await rpc('favorite',{game:v});$('#cards').innerHTML=cards();return
 case 'tab':tab=v;break
 case 'layout':list=v==='list';break
 case 'clear':filter='';tab='all';break
 case 'scan':db=await rpc('scan');heroIndex=0;filter='';if(!G())game=initial()?.id||'';toast('已扫描 '+db.library.roots.length+' 个 Steam 库，找到 '+games().filter(g=>!g.tool).length+' 款游戏');break
 case 'libraryMenu':modal('添加游戏',`<p>已自动扫描当前电脑。遗漏的游戏可按整个 Steam 库或单个游戏添加，目录只保存在本机。</p>${libraryList()}`,btn('dismiss','完成','Check','primary'),true);return
 case 'directory':db=await rpc(a,{type:v});dia.close();if(!G())game=initial()?.id||'';heroIndex=0;filter='';tab='all';break
 case 'pickGame':{
    const item=await rpc('pickGame')
    if(!item)return
    modal('添加单个游戏',`<div class="path">${esc(item.path)}</div><label class="field">游戏名称<input maxlength="90" id="personalName" value="${esc(item.name)}"></label>
      ${item.match?`<label class="row consent"><input type="checkbox" checked id="matched">已识别「${esc(item.match)}」，使用该游戏的名称和适配规则</label>`:'<p>没有识别到已适配的主程序。此游戏会以只读目录加入游戏库。</p>'}`,
      btn('dismiss','取消')+btn('addGame','添加到游戏库','Check','primary'));return
 }
 case 'addGame':{
    const r=await rpc('addGame',{name:$('#personalName').value,matched:!!$('#matched')?.checked})
    db=r.state;heroIndex=0;filter='';tab='all';nav('manage',r.id);toast('已添加到个人游戏库。');return
 }
 case 'forgetRoot':case 'forgetGame':return confirmDialog('移出个人游戏库','仅移除手动添加的记录，保留游戏文件和下载缓存。','移出库',async()=>{
    db=await rpc('forget',{kind:a==='forgetRoot'?'library':'game',value:v})
    if(a==='forgetGame')finderThreads.delete(v)
    heroIndex=0;filter='';tab='all';if(!G())game=initial()?.id||''
    nav(page==='settings'?'settings':'home')
 })
 case 'show':case 'cache':case 'showHome':await rpc('show',{game:v,key:v,type:a==='show'?'game':a==='cache'?'cache':'home'});return
 case 'resolve':return resolve(v)
 case 'quickMod':{const [sel,id]=v.split('/');return resolve(id,'',sel,true)}
 case 'quickPack':return getAndInstall(queueRequirements(p))
 case 'withDeps':return installLocal([p],false)
 case 'quickHere':return installLocal(preview.map(x=>pack(x.key)))
 case 'localVersion':return installLocal(currentQuick.keys.map(pack),false,{...currentQuick,plan:+v})
 case 'installPlan':{
   const chosen=new Map($$('dialog .node').filter(n=>n.querySelector('input')?.checked).map(n=>[Number(n.dataset.mod),Number(n.querySelector('select')?.value)]))
   return installPlan(request,chosen)
 }
 case 'resolveAt':{const [sel,id]=v.split('/');return resolve(id,'',sel)}
 case 'include':return resolve(v,request.ticket,request.plan.game,false,request.origin,request.carry)
 case 'hint':searchScope='all';searchOrder='best';return search(v)
 case 'resetQuery':searchScope='all';searchOrder='best';return search('')
 case 'retry':return search(q,searchPage)
 case 'resultPage':return search(q,+v)
 case 'allRatings':return changeRating('all')
 case 'popularAll':searchOrder='popular';return search('')
 case 'queuePlan':{
   const checked=$$('.node').filter(n=>n.querySelector('input')?.checked)
   const files=checked.map(n=>Number(n.querySelector('select')?.value))
   if(!files.length||files.includes(0))throw Error('请勾选项目并选择对应的文件版本。')
   db=await rpc('queue',{ticket:request.ticket,files})
   scope=request.plan.game;nav('queue',scope,'downloads')
   const todo=files.map(id=>subset().find(p=>p.file===id&&!p.cached)).filter(Boolean)
   if(v==='web')return runDirect(todo)
   if(v==='key')await transfer(todo)
   return
 }
 case 'offer':{
   db=await rpc('offer',{index:+v});scope=game;nav('queue',game,'downloads')
   return transfer(subset().filter(p=>p.filename===db.catalog[v].filename&&!p.cached))
 }
 case 'directAsk':return directAsk(v)
 case 'directJob':return runDirect([p],null,true)
 case 'directMod':return runDirect([{game,url:v}])
 case 'directStart':{
   const sel=$('#directGame').value,url=$('#directUrl').value.trim()
   $('#directUrl').value=''
   return runDirect([{game:sel,url}])
 }
 case 'directAll':return runDirect(subset().filter(p=>!p.cached&&p.mod&&byId(p.game)))
 case 'showDownloads':await rpc('show',{type:'downloads'});return
 case 'stopWatch':return endBrowserMatch()
 case 'fetch':return transfer([p])
 case 'fetchAll':return transfer(subset().filter(p=>!p.cached&&(db.prefs.hasKey||p.source==='GitHub')))
 case 'cancel':stop=true;fire('cancel');return
 case 'inbox':{let r=await rpc(a);db=r.state;if(r.count){if(!readyItems(subset()).length)scope='all';queueTab=hubTab='ready'}toast(r.count?'已匹配 '+r.count+' 个文件':'没有新的唯一匹配项，可点「关联」手动选择。');break}
 case 'importAsk':{
    const allowed=games().filter(g=>g.rule.folder)
    if(!allowed.length)throw Error('未找到可安装的游戏。')
    modal('选择目标游戏',`<div class="rows">${allowed.map(g=>`<button class="line" data-act="import" data-v="${g.id}">${cover(g)}${esc(title(g))}</button>`).join('')}</div>`);return
 }
 case 'attach':case 'import':{
   const sel=a==='attach'?p.game:v
   const snapshot=await rpc('import',{game:sel,key:a==='attach'?v:''})
   if(!snapshot)return
   db=snapshot
   if(db.resume?.ticket===v&&a==='attach'){stopWatching();db=await rpc('stopMatch',{key:v})}
   scope=sel;nav('queue',sel,'ready');toast('已导入，可点「一键安装」。');return
 }
 case 'inspect':modal(p.name,`<p>${esc(p.source)} · ${esc(p.version)} · ${bytes(p.size)}</p><div class="path">${esc(p.filename)}<br>${p.hash?'SHA-256<br>'+esc(p.hash):'等待下载'}</div><div class="path">${p.files.map(f=>esc(f.path)).join('<br>')}</div>`,p.mod&&byId(p.game)?link(nxLink(byId(p.game),p.mod)):'');return
 case 'batch':return previewPacks(db.packs.filter(p=>p.game===v&&p.cached&&!p.installed))
 case 'assist':return previewPacks([p],null,true)
 case 'preview':return previewPacks([p])
 case 'install':
    if($('#reviewed')&&!$('#reviewed').checked){$('#reviewed').focus();throw Error('请先核实标为待确认的前置和文件。')}
    if($('#trust')&&!$('#trust').checked){$('#trust').focus();throw Error('请先确认你信任这些文件。')}
    try{db=await rpc('change',{game:v,keys:preview.map(p=>p.key),op:'install',ticket:preview[0].ticket,reviewed:!!$('#reviewed')?.checked,trusted:!!$('#trust')?.checked})}
    catch(e){const ask=$('dialog [data-act=diagnose]');if(ask)ask.lastChild.textContent='让智能体接手';throw e}
    if(handoff){
      handoff.item.receipt=preview.map(x=>x.name).join('、')+' · 新增 '+preview.reduce((n,x)=>n+x.files.length,0)+' 个文件。可在模组管理中停用或卸载。'
      handoff.item.receiptGame=v
      handoff.item.receiptKeys=preview.map(x=>x.key)
      const dest=handoff.chat||v
      handoff=null;chatId=dest;nav('ai',dest);$('.installChoice:last-child')?.scrollIntoView({block:'nearest'});return
    }
    if(page==='studio'&&preview.some(x=>pack(x.key)?.projectId===project()?.id)){
      dia.close();repaintStudio();toast('已部署，可按验证步骤在游戏里试用。');return
    }
    nav('manage',v);toast('文件已部署，请按游戏规则启用。');return
 case 'remove':return confirmDialog('移除下载记录','将移除「'+p.name+'」的记录和应用缓存。下载目录中的文件和浏览器原件会保留。','移除',async()=>{db=await rpc('remove',{key:v});if(!db.resume)stopWatching();render()})
 case 'uninstall':case 'toggle':{
    const op=a==='uninstall'?'uninstall':p.enabled?'disable':'enable'
    const verb={enable:'启用',disable:'停用',uninstall:'卸载'}[op]
    return confirmDialog(verb+' '+p.name,'请先退出游戏，确认其他模组的依赖关系。将处理 '+p.files.length+' 个文件，保留下载包。',verb,async()=>{db=await rpc('change',{game:p.game,op,keys:[p.key]});render();toast('已'+verb)})
 }
 case 'confirmed':dia.close();await confirmAction();return
 case 'clearKey':case 'save':case 'checkKey':case 'testAI':{
    const provider=$('input[name=provider]:checked').value
    const keys=Object.fromEntries(['nexus','model','endpoint','aiKey','openAIKey','openAIModel','deepSeekKey','deepSeekModel'].map(k=>[k,$('#'+k).value]))
    db=await rpc('settings',{...keys,provider,clear:a==='clearKey'?v:''})
    render()
    if(a==='checkKey')toast(await rpc(a))
    else if(a==='testAI'&&provider!=='local'){toast('正在测试接口…');toast('接口可用 · '+await rpc(a))}
    else toast('设置已保存')
    return
 }
 }
 render()
}
document.addEventListener('click',async e=>{
 const el=e.target.closest('[data-act]');if(!el)return
 const a=el.dataset.act
 if(el.dataset.busy)return
 el.dataset.busy='1';el.classList.add('working')
 try{await action(a,el.dataset.v)}catch(err){if(dia.open){let old=$('.modalerror');old?.remove();dia.insertAdjacentHTML('beforeend',`<p class="amber modalerror">${esc(err.message)}</p>`)}else toast(err.message)}
 finally{el.classList.remove('working');delete el.dataset.busy}
})
dia.addEventListener('cancel',e=>{
 if($('#guideMaterial'))fire('stopAgent')
 diagnosticNumber++
 if(agentTask){e.preventDefault();stopAgent()}
 if(transfers&&$('[data-act="cancelDirect"]')){e.preventDefault();stop=true;fire('cancel')}
})
document.addEventListener('submit',e=>{e.preventDefault();if(e.target.id==='searchform')search($('#q').value)})
document.addEventListener('change',e=>{
 const {id,value}=e.target
 if(id==='idleMinutes'){
    const picker=e.target
    picker.disabled=true
    rpc('idleLock',{minutes:Number(value)}).then(minutes=>{
      db.prefs.idleMinutes=minutes
      toast(minutes?'已设置闲置 '+minutes+' 分钟后锁定':'已关闭闲置计时，仍跟随 Windows 锁屏')
    }).catch(e=>{picker.value=db.prefs.idleMinutes;toast(e.message)}).finally(()=>picker.disabled=false)
    return
 }
 if(e.target.name==='provider')$$('[data-provider]').forEach(p=>p.hidden=p.dataset.provider!==value)
 if(id==='sort'){sort=value;$('#cards').innerHTML=cards()}
 if(id==='hubGame'){
   if(page==='queue'){scope=value;nav('queue',value,queueTab)}else nav(page,value)
 }
 if(id==='matchScope'){searchScope=value;if(queryDraft)search(queryDraft)}
 if(id==='matchOrder'){searchOrder=value;search(queryDraft)}
 if(id==='rating')changeRating(value)
 if(id==='includeNotes'||id==='includeInstalled'){
   const note=$('#diagnosticQuestion').value
   diagnose(e.target.dataset.game,$('#includeNotes').checked,note,$('#includeInstalled').checked).catch(e=>{dia.close();toast(e.message)})
 }
 if(e.target.classList.contains('filepick')&&e.target.closest('.node'))e.target.closest('.node').querySelector('input').checked=!!value
})
document.addEventListener('input',e=>{
 if(e.target.id==='q'){queryDraft=e.target.value;$('[data-act=resetQuery]').hidden=!queryDraft}
 if(e.target.id==='find'){filter=e.target.value.trim();$('#featured').hidden=!!filter;$('#cards').innerHTML=cards();$('#scroll').scrollTop=0}
})
document.addEventListener('keydown',e=>{
 if(e.ctrlKey&&e.key.toLowerCase()==='l'){e.preventDefault();fire('lock');return}
 if(e.ctrlKey&&e.key.toLowerCase()==='k'&&!dia.open&&page!=='studio'){e.preventDefault();if(!$('#q')&&!$('#find')&&!$('#chatInput'))nav('home');($('#q')||$('#find')||$('#chatInput'))?.focus()}
 if(e.key==='Enter'&&e.target.classList.contains('gamecard'))e.target.click()
})
let idleEvent=0
for(const type of ['pointerdown','keydown','wheel','pointermove'])document.addEventListener(type,()=>{if(Date.now()-idleEvent>12000){idleEvent=Date.now();fire('activity')}},{passive:true})
document.addEventListener('mousedown',e=>{if(e.target.closest('[data-drag]')&&!e.target.closest('button')&&e.button===0)fire(e.detail===2?'max':'drag')})
rpc('state').then(state=>{db=state;game=initial()?.id||'';render();fire('ready')}).catch(e=>{$('#view').textContent=e.message;fire('ready')})



let polling=false,browserFlow=null
function watch(key,items,index,intent,onlyDownload,received){
 watching.set(key,Date.now()+900000)
 browserFlow={key,remaining:items.slice(index+1).map(p=>p.key),intent,onlyDownload,received:received.map(p=>p.key)}
 toast('请在默认浏览器确认下载。匹配完成后会继续当前任务。')
}
function stopWatching(){
 watching.clear();browserFlow=null
}
let pendingPoll=null
async function pollInbox(){
 if(concealed||!watching.size||polling||transfers||dia.open)return
 const flow=browserFlow
 polling=true
 try{
  pendingPoll=rpc('pollInbox',{keys:[...watching.keys()]})
  const r=await pendingPoll
  if(r.state)db=r.state
  if(!flow||flow!==browserFlow||!r.done.includes(flow.key))return
  stopWatching()
  const got=pack(r.receivedKeys?.[flow.key])
  if(!got?.cached){
   toast('匹配已暂停。可在下载清单继续，或手动关联文件。')
   if(page==='queue'||page==='home')render()
   return
  }
  const origin=flow.intent?.origin
  if(flow.intent&&got.key!==flow.key)flow.intent.keys=flow.intent.keys.map(k=>k===flow.key?got.key:k)
  const inConversation=origin&&page==='ai'&&chatId===origin.chat&&thread().turns.at(-1)===origin.item&&!askingGame
  if(dia.open||!inConversation&&(page!=='queue'||scope!=='all'&&scope!==got.game)){
    if(page==='home')render();else sidebar()
    toast('已接收「'+got.name+'」，可从待安装继续。');return
  }
  const rest=flow.remaining.map(pack)
  if(rest.some(p=>!p||p.installed))throw Error('清单有变化。已保留下载，请重新选择任务。')
  const received=[...flow.received,got.key,...rest.filter(p=>p.cached).map(p=>p.key)]
  const pending=rest.filter(p=>!p.cached)
  if(pending.length)return await runDirect(pending,flow.intent,flow.onlyDownload,received)
  queueTab=hubTab='ready';render()
  if(flow.intent)return await installLocal(flow.intent.keys.map(pack),false,null,flow.intent.origin)
  const ready=received.map(pack).filter(p=>p?.cached&&!p.installed)
  if(!flow.onlyDownload&&ready.length&&ready.every(p=>p.game===got.game)&&byId(got.game)?.rule.folder)return await installLocal(ready,false)
  toast('已接收「'+got.name+'」，请在模组中心查看。')
 }catch(e){if(!e.message.includes('上一项操作')){stopWatching();toast(e.message);if(page==='queue'||page==='home')render()}}
 finally{polling=false;pendingPoll=null}
}
window.addEventListener('focus',pollInbox)
setInterval(pollInbox,4000)


