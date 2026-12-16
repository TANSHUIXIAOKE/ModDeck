'use strict'
const inHub=()=>['discover','manage','queue'].includes(page)
let hubTab='discover',queueTab='ready',settingsGroup='library',returnPage='home'
const unfinished=items=>items.filter(x=>!x.installed)
const readyItems=items=>unfinished(items).filter(x=>x.cached)
const missingItems=items=>items.filter(x=>!x.cached&&!x.installed)
const tabNames={discover:'发现模组',downloads:'下载清单',ready:'待安装',manage:'已安装'}
function sidebar(){
 const item=k=>`<button data-act="nav" data-v="${k}" class="nav ${(k==='hub'?inHub():page===k)?'selected':''}">${icon(k==='hub'?'Boxes':menu[k][1],20)}${k==='hub'?'模组中心':menu[k][0]}</button>`
 const recent=games().filter(g=>!g.tool).slice(0,4)
 const ready=readyItems(db.packs).length, downloads=missingItems(db.packs).length
 const quick=ready||downloads?`<div class="quickStatus">${[['downloads',downloads],['ready',ready]].map(([key,count])=>count?`<button data-act="allTasks" data-v="${key}"><span>全部${key==='downloads'?'下载':'待安装'}</span><b>${count}</b></button>`:'').join('')}</div>`:''
 $('aside').innerHTML=`<div class="brand" data-drag><img src="mark.svg">Mod<span>Deck</span></div>
 <div class="navs">${item('home')+item('hub')}${quick}<div class="navBreak"></div>${item('ai')+item('studio')}</div>
 <div class="recent"><div class="sidecap">最近游玩</div>${recent.map(g=>`<button data-act="hubGame" data-v="${g.id}" title="${esc(title(g))}" class="${inHub()&&g.id===game&&!(page==='queue'&&scope==='all')?'here':''}">${cover(g)}<span>${esc(title(g))}</span></button>`).join('')}</div>
 <div class="bottom">${item('help')+item('settings')}<div class="connection">${steam}<span>Steam 本地库</span><i class="${db.library.roots.length?'online':''}"></i></div></div>`
}
function hubGamePicker(){
 const all=page==='queue'&&scope==='all'
 return `<label class="picker hubGame">${all?icon('Library',18):cover(G())}
 <select id="hubGame" aria-label="选择游戏" title="${all?'全部游戏':G()?esc(title(G())):'选择游戏'}">${page==='queue'?`<option value="all" ${all?'selected':''}>全部游戏</option>`:''}
 ${games().map(g=>`<option value="${esc(g.id)}" ${!all&&game===g.id?'selected':''}>${esc(title(g))}</option>`).join('')}</select>${icon('ChevronDown',15)}</label>`
}
function hubBar(){
 const all=page==='queue'&&scope==='all'
 const g=all?null:G()
 const items=all?db.packs:db.packs.filter(p=>p.game===game)
 const counts={downloads:missingItems(items).length,ready:readyItems(items).length,manage:g?installs(g).length:null}
 const selected=page==='queue'?queueTab:page
 const tabs=Object.entries(tabNames).map(([key,name])=>`<button data-act="hubTab" data-v="${key}" class="${key===selected?'active':''}" aria-pressed="${key===selected}">${name}${counts[key]!=null?`<small>${counts[key]}</small>`:''}</button>`).join('')
 const controls=(transfers?btn('cancel','停止下载','X'):((g?.rule.folder||all)?btn(g?'import':'importAsk','导入','FolderInput','',g?.id||''):'')+((all?games().some(x=>x.rule.nexus):g?.rule.nexus)?btn('directAsk','N 站下载','Download','tinted',all?'all':game):''))
 return `<div class="hubTabs"><div class="tabs">${tabs}</div><div class="row">${controls}</div></div>`
}
function hubTools(){
 if(page==='queue'&&scope==='all'||!G())return ''
 return `<div class="row hubTools">${btn('talk','问助手','Sparkles','ghost',game,'和助手聊这款游戏')+(G().rule.folder?btn('createFor','创作','WandSparkles','ghost',game,'为当前游戏创作'):'')+btn('options','','Ellipsis','bare',game,'游戏目录、规则与启动选项')}</div>`
}
function goTab(key,all=false){
 if(key==='downloads'||key==='ready'){
   scope=all||page==='queue'&&scope==='all'?'all':game
   return nav('queue',undefined,key)
 }
 nav(key,game)
}
function queue(){
 const downloads=queueTab==='downloads',items=downloads?missingItems(subset()):readyItems(subset())
 const other=downloads?readyItems(subset()):missingItems(subset())
 const webItems=items.filter(p=>p.mod&&byId(p.game))
 const groups=[...new Set(items.map(x=>x.game))].filter(id=>byId(id)?.rule.folder&&items.filter(x=>x.game===id).length>1)
 const actions=transfers?'':downloads?
   (items.some(p=>db.prefs.hasKey||p.source==='GitHub')?btn('fetchAll',db.prefs.hasKey?'密钥及其他来源':'下载其他来源','KeyRound'):'')+
   (webItems.length>1?btn('directAll','依次下载 · '+webItems.length,'ArrowDownToLine','primary'):''):
   groups.map(id=>btn('batch','批量预览'+(scope==='all'?' · '+byId(id).rule.title:''),'ListChecks','tinted',id)).join('')
 const intro=downloads?'下载完成后，模组会出现在「待安装」。网页下载需要到 N 站确认。':'先退出游戏并备份存档。简单数据包可直接安装，脚本需确认。'
 const tools=btn('showDownloads','下载目录','FolderOpen','ghost','',db.downloads)+(watching.size?btn('stopWatch','停止匹配 · '+watching.size,'X','ghost'):btn('inbox','匹配已有文件','FolderSearch','ghost'))
 return `<section class="taskPane"><div class="row between wrap queueHint"><p>${intro}</p><div class="row wrap queueTools">${tools}${actions}</div></div>
 ${watching.size?`<div class="path">等待默认浏览器下载 · ${esc(db.prefs.inbox)}<br>接收到 ${esc(db.downloads)}${browserFlow?.intent?' · 齐备后打开安装确认':''}</div>`:''}

 ${items.length?`<div class="rows taskRows">${items.map(rowPack).join('')}</div>`:
 empty(downloads?'ArrowDownToLine':'PackageOpen',downloads?watching.size?'正在等待浏览器下载':'没有等待下载的文件':'没有待安装的模组',
 other.length?'还有 '+other.length+' 项'+(downloads?'待安装':'等待下载'):'从发现页选择模组，或导入本地文件。',
 other.length?btn('hubTab',downloads?'查看待安装':'查看下载清单','ArrowRight','primary',downloads?'ready':'downloads'):btn('hubTab','发现模组','Compass','primary','discover'))}
 </section>`
}
function rowPack(p){
 const active=activeKey===p.key,g=byId(p.game)
 const status=active?`<b id="progress">${progress||'下载中…'}</b>`:p.error?pill('下载失败','gold'):!p.cached?pill('等待下载'):g?.rule.folder?pill('待安装','green'):pill('仅查看')
 const primary=g?.rule.folder&&!transfers?btn('quickPack',p.cached?'一键安装':'下载并安装','PackagePlus','primary',p.key,'本地检查并安装，不调用模型'):''
 const alt=p.cached?(g?.rule.folder?btn('preview','预览','ListChecks','',p.key)+btn('assist','助手分析','Sparkles','ghost',p.key):''):p.mod?btn('directJob','仅下载','Download','',p.key):btn('fetch','仅下载','Download','',p.key)
 return `<div class="line taskRow">${cover(g)}<div class="grow"><b>${esc(p.name)}</b>
 <p>${esc([g?title(g):'游戏未安装',p.version,p.source,bytes(p.size)].filter(Boolean).join(' · '))}</p>${p.error?`<p class="amber">${esc(p.error)}</p>`:''}</div>
 ${status}<div class="row taskButtons">${active?btn('cancel','停止','X','',p.key):(!transfers&&g?alt+primary:'')+btn('packMenu','','Ellipsis','bare',p.key,'文件、前置和更多操作')}</div></div>`
}
function packMenu(p){
 const g=byId(p.game)
 const actions=btn('inspect','文件详情','Info','',p.key)+(p.cached?btn('cache','打开所在目录','FolderOpen','',p.key):'')+
   (!p.cached&&g&&p.mod?btn('attach','关联已有文件','FolderSearch','',p.key)+(db.prefs.hasKey?btn('fetch','密钥下载','KeyRound','',p.key):''):'')
 const deps=p.requires.map(d=>`<div class="row wrap requirement">${pill(d.optional?'可选':'必需',d.optional?'':'purple')}<div class="grow">${esc(d.name)}<p>${esc(d.notes)}</p></div>${g&&d.id?btn('resolveAt','查看版本','GitBranch','',p.game+'/'+d.id):''}</div>`).join('')
 modal(p.name,`<p>${esc([g?.rule.title,p.version,p.source,bytes(p.size)].filter(Boolean).join(' · '))}</p>
 <div class="row wrap">${actions}</div>${p.mod&&g?`<div class="row wrap">${link(nxLink(g,p.mod),'作者原页')+btn('resolveAt','前置与版本','GitBranch','ghost',p.game+'/'+p.mod)}</div>`:''}
 ${deps?`<h3 class="depHeading">关联前置</h3>${deps}`:''}`,
 (p.installed?'':btn('remove','移除记录','Trash2','ghost',p.key))+'<div class="grow"></div>'+btn('dismiss','关闭')+
 (!p.installed&&g?.rule.folder&&!transfers?btn('quickPack',p.cached?'一键安装':'下载并安装','PackagePlus','primary',p.key):''),true)
}
function settingsTabs(){
 return `<div class="tabs settingsTabs">${[['library','游戏与存储'],['download','下载'],['model','模型服务'],['privacy','隐私']].map(([id,label])=>btn('settingsTab',label,'',settingsGroup===id?'active':'',id)).join('')}</div>`
}
function selectSettings(id){
 settingsGroup=id
 for(const el of $$('[data-group]'))el.hidden=el.dataset.group!==id
 for(const el of $$('.settingsTabs button'))el.classList.toggle('active',el.dataset.v===id)
 $('#scroll').scrollTop=0
}

