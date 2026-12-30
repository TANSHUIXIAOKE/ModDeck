'use strict'
const inHub=()=>['discover','manage','queue'].includes(page)
let hubTab='discover',queueTab='ready',settingsGroup='library',returnPage='home'
const unfinished=items=>items.filter(x=>!x.installed)
const readyItems=items=>unfinished(items).filter(x=>x.cached)
const missingItems=items=>items.filter(x=>!x.cached&&!x.installed)
const tabNames={discover:'发现模组',downloads:'下载清单',ready:'待安装',manage:'已安装'}
const downloadCount=items=>missingItems(items).length+(db.resume&&!items.some(p=>p.key===db.resume.ticket&&!p.cached&&!p.installed)&&(items===db.packs||db.resume.game===game)?1:0)
function sidebar(){
 const item=k=>`<button data-act="nav" data-v="${k}" class="nav ${(k==='hub'?inHub():page===k)?'selected':''}">${icon(k==='hub'?'Boxes':menu[k][1],20)}${k==='hub'?'模组中心':menu[k][0]}</button>`
 const recent=games().filter(g=>!g.tool).slice(0,4)
 const ready=readyItems(db.packs).length, downloads=downloadCount(db.packs)
 const quick=ready||downloads?`<div class="quickStatus">${[['downloads',downloads],['ready',ready]].map(([key,count])=>count?`<button data-act="allTasks" data-v="${key}"><span>全部${key==='downloads'?'待下载':'待安装'}</span><b>${count}</b></button>`:'').join('')}</div>`:''
 $('aside').innerHTML=`<div class="brand" data-drag><img src="mark.svg">Mod<span>Deck</span></div>
 <div class="navs">${item('home')+item('hub')}${quick}<div class="navBreak"></div>${item('ai')+item('studio')}</div>
 <div class="recent"><button class="sidecap jobSide" data-act="job-list" data-v="">${icon('History',16)} 安装任务与记录 ${(db.tasks||[]).length||''}</button><div class="sidecap">最近游玩</div>${recent.map(g=>`<button data-act="hubGame" data-v="${g.id}" title="${esc(title(g))}" class="${inHub()&&g.id===game&&!(page==='queue'&&scope==='all')?'here':''}">${cover(g)}<span>${esc(title(g))}</span></button>`).join('')}</div>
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
 const counts={downloads:downloadCount(items),ready:readyItems(items).length,manage:g?installs(g).length:null}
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
 const match=downloads&&db.resume&&(scope==='all'||scope===db.resume.game)
 const actions=transfers?'':downloads?
   (!db.resume&&items.some(p=>db.prefs.hasKey||p.source==='GitHub')?btn('fetchAll',db.prefs.hasKey?'密钥及其他来源':'下载其他来源','KeyRound'):'')+
   (!db.resume&&webItems.length>1?btn('directAll','依次下载 · '+webItems.length,'ArrowDownToLine','primary'):''):
   groups.map(id=>btn('batch','批量预览'+(scope==='all'?' · '+byId(id).rule.title:''),'ListChecks','tinted',id)).join('')
 const total=countBytes(items)
 const intro=downloads?'网页下载需在 N 站确认，已有压缩包可直接关联。':'请先退出游戏并备份存档。脚本和特殊安装会再次确认。'
 const tools=btn('showDownloads','下载目录','FolderOpen','ghost','',db.downloads)+(downloads&&!db.resume?btn('inbox','匹配已有文件','FolderSearch','ghost'):'')
 return `<section class="taskPane">${match?browserPanel():taskShelf(scope==='all'?'':scope)}<div class="row between wrap queueHint"><div class="grow">
 ${items.length?`<b>${downloads?'等待下载':'待安装'} · ${items.length} 项${total?'　'+bytes(total):''}</b>`:''}<p>${intro}</p></div><div class="row wrap queueTools">${tools}${actions}</div></div>
 ${items.length?`<div class="rows taskRows">${items.map(rowPack).join('')}</div>`:match?'':
 empty(downloads?'ArrowDownToLine':'PackageOpen',downloads?'没有等待下载的文件':'没有待安装的模组',
 other.length?'还有 '+other.length+' 项'+(downloads?'待安装':'等待下载'):'从发现页选择模组，或导入本地文件。',
 other.length?btn('hubTab',downloads?'查看待安装':'查看下载清单','ArrowRight','primary',downloads?'ready':'downloads'):btn('hubTab','发现模组','Compass','primary','discover'))}
 </section>`
}
function rowPack(p){
 const active=activeKey===p.key,g=byId(p.game),match=db.resume?.ticket===p.key
 const inLine=!p.cached&&db.resume?.remaining.includes(p.key)
 const busy=!p.cached&&db.resume&&p.mod
 const status=active?`<b id="progress">${esc(progress||'下载中…')}</b>`:pill(...dependencyHint(p))
 const together=localBundle([p])
 const primary=together&&!transfers?btn('withDeps','连同前置安装','Layers','primary',p.key):busy&&!match?(inLine?'<span class="queuedNext">将依次接收</span>':flowBtn('focus','查看当前任务','ArrowRight','',p.key)):
   g?.rule.folder&&!transfers&&!match?btn('quickPack',p.cached?'一键安装':'下载并安装','PackagePlus','primary',p.key,'本地检查并安装，不调用模型'):''
 const alt=p.cached?(g?.rule.folder?btn('preview','预览','ListChecks','',p.key)+btn('assist','助手分析','Sparkles','ghost',p.key):''):
   p.mod?btn('attach','关联文件','FolderSearch',match?'tinted':'ghost',p.key,'选择已下载的文件')+(busy?'':btn('directJob','仅下载','Download','',p.key)):btn('fetch','仅下载','Download','',p.key)
 return `<div class="line taskRow">${cover(g)}<div class="grow"><b title="${esc(p.name)}">${esc(p.name)}</b>
 <p>${esc([g?title(g):'游戏未安装',p.version,p.source,bytes(p.size)].filter(Boolean).join(' · '))}</p>
 <div class="row taskStatus">${status}${p.requires.length?btn('packMenu','前置 · '+p.requires.length,'GitBranch','ghost',p.key):''}</div>
 ${p.error?`<p class="amber">${esc(p.error)}</p>`:''}</div>
 <div class="row taskButtons">${active?btn('cancel','停止','X','',p.key):(!transfers&&g?alt+primary:'')+btn('packMenu','','Ellipsis','bare',p.key,'文件、前置和更多操作')}</div></div>`
}
function packMenu(p){
 const g=byId(p.game)
 const actions=(p.installed&&g?howButton(p,'tinted')+(p.mod||p.projectId?journeyBtn('versions','切换版本','GitBranch','',p.key):''):'')+btn('inspect','文件详情','Info','',p.key)+(p.cached?btn('cache','打开所在目录','FolderOpen','',p.key):'')+
   (!p.cached&&g&&p.mod?btn('attach','关联已有文件','FolderSearch','',p.key)+(db.prefs.hasKey?btn('fetch','密钥下载','KeyRound','',p.key):''):'')
 const deps=p.requires.map(d=>`<div class="row wrap requirement">${pill(d.optional?'可选':'必需',d.optional?'':'purple')}<div class="grow">${esc(d.name)}<p>${esc(d.notes)}</p></div>${g&&d.id?btn('resolveAt','查看版本','GitBranch','',p.game+'/'+d.id):''}</div>`).join('')
 modal(p.name,`<p>${esc([g?.rule.title,p.version,p.source,bytes(p.size)].filter(Boolean).join(' · '))}</p>
 <div class="row wrap">${actions}</div>${p.mod&&g?`<div class="row wrap">${link(nxLink(g,p.mod),'作者原页')+btn('resolveAt','前置与版本','GitBranch','ghost',p.game+'/'+p.mod)}</div>`:''}
 ${deps?`${dependencyTree(p.game,[p])}<h3 class="depHeading">前置与版本</h3>${deps}`:''}`,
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

