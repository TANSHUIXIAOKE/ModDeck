'use strict'
// This script and its parser + VM are loaded only inside a disposable Worker.
// The Lua program is always a separate text chunk with an explicit environment.
const fixture=`
local now,pressed,rows,callbacks=0,"",{},{}
local function add(t)
  assert(type(t)=="string" or type(t)=="number","expected text")
  assert(#rows<48 and #tostring(t)<=512,"preview too large")
  rows[#rows+1]=tostring(t)
end
local function register(f)
  assert(type(f)=="function" and #callbacks<6,"invalid UI callback")
  callbacks[#callbacks+1]=f
end
local hit=false
local function button(label)
  add("["..label.."]")
  if pressed~= "" and pressed==label and not hit then hit=true return true end
  return false
end
local function format(pattern,...)
  assert(type(pattern)=="string" and #pattern<=120 and select("#",...)<=8,"format limit")
  for i=1,select("#",...) do
    local x=select(i,...)
    assert(type(x)=="number" or (type(x)=="string" and #x<512),"invalid format argument")
  end
  return string.format(pattern,...)
end
local function skip() end
local env={
  re={on_draw_ui=register,on_frame=register},
  imgui={text=add,button=button,small_button=button,same_line=skip,separator=skip,
    checkbox=function(label,value)
      assert(type(value)=="boolean","checkbox expects boolean")
      local changed=button(label)
      if changed then value=not value end
      add(value and "on" or "off")
      return changed,value
    end},
  draw={text=function(msg,x,y,color)
    assert(type(x)=="number" and type(y)=="number" and type(color)=="number","draw.text arguments")
    add(msg)
  end},
  os={time=function() return now end,difftime=function(a,b) return a-b end},
  math={floor=math.floor,ceil=math.ceil,abs=math.abs,min=math.min,max=math.max},
  tostring=tostring,tonumber=tonumber,string={format=format}
}
local chunk,why=load(...,"@mod.lua","t",env)
assert(chunk,why)
chunk()
assert(#callbacks>0,"no UI callbacks registered")
return function(seconds,click)
  now=now+seconds
  pressed=click
  hit=false
  for round=1,2 do
    rows={}
    for i=1,#callbacks do callbacks[i]() end
    pressed=""
  end
  assert(click=="" or hit,"missing button: "..click)
  return table.concat(rows,"  ")
end
`
function validateLua(code){
 let count=0
 if(code.length>28000)return '脚本超出模拟器大小限制'
 const allowed=new Set(['Chunk','LocalStatement','AssignmentStatement','CallStatement','CallExpression','MemberExpression','Identifier','FunctionDeclaration','NumericLiteral','StringLiteral','BooleanLiteral','NilLiteral','BinaryExpression','LogicalExpression','UnaryExpression','IfStatement','IfClause','ElseifClause','ElseClause','ReturnStatement','DoStatement'])
 const calls=new Set('re.on_draw_ui re.on_frame imgui.text imgui.button imgui.small_button imgui.checkbox imgui.same_line imgui.separator draw.text math.floor math.ceil math.min math.max math.abs os.time os.difftime string.format tonumber tostring'.split(' '))
 let skip=''
 luaparse.parse(code,{luaVersion:'5.3',comments:false,scope:true,onCreateNode(n){
   if(++count>3200)throw Error('脚本过于复杂')
   if(!allowed.has(n.type))skip='不支持此语法 · '+n.type
   if(n.type==='Identifier'&&n.name==='_ENV')skip='不能访问运行环境'
   if(n.type==='FunctionDeclaration'&&n.identifier)skip='仅支持匿名界面回调'
   if(n.type==='AssignmentStatement'&&n.variables.some(v=>v.type!=='Identifier'||!v.isLocal))skip='只支持修改局部变量'
   if(n.type==='LocalStatement'&&n.variables.some(v=>['re','imgui','os','math','string','draw','tonumber','tostring'].includes(v.name)))skip='请勿重定义运行接口'
   if(n.type==='MemberExpression'&&(n.indexer!=='.'||!calls.has(n.base.name+'.'+n.identifier.name)))skip='模拟环境没有此接口 · '+n.identifier.name
   if(n.type==='CallExpression'){
     const b=n.base,name=b.type==='Identifier'?b.name:b.base?.name+'.'+b.identifier?.name
     if(!calls.has(name))skip='模拟环境无法调用 '+name
   }
 }})
 return skip
}
function simulate(code,steps){
 const unsupported=validateLua(code)
 if(unsupported)return {state:'limited',note:unsupported,log:['Lua 5.3 语法通过，未运行脚本']}
 const {lua:l,aux:a,to_luastring:u,luaopen_base,luaopen_math,luaopen_string,luaopen_table}=ModLua
 const L=a.luaL_newstate()
 const log=['Lua 5.3 语法通过 · 独立虚拟机']
 try{
  for(const [name,open] of [['_G',luaopen_base],['math',luaopen_math],['string',luaopen_string],['table',luaopen_table]]){
    a.luaL_requiref(L,u(name),open,1);l.lua_pop(L,1)
  }
  let budget=120
  l.lua_sethook(L,()=>{if(--budget<0)a.luaL_error(L,u('instruction limit'))},l.LUA_MASKCOUNT,500)
  function must(status){
    if(status!==l.LUA_OK)throw Error((l.lua_tojsstring(L,-1)||'Lua 执行异常').slice(0,210))
  }
  must(a.luaL_loadstring(L,u(fixture)))
  l.lua_pushstring(L,u(code))
  must(l.lua_pcall(L,1,1,0))
  let elapsed=0,visible=false,checks=0
  for(const s of [{},...steps.slice(0,8),{seconds:1}]){
    const dt=s.seconds||0,click=s.click||''
    elapsed+=dt
    l.lua_pushvalue(L,1);l.lua_pushinteger(L,dt);l.lua_pushstring(L,u(click))
    must(l.lua_pcall(L,2,1,0))
    const screen=l.lua_tojsstring(L,-1);l.lua_pop(L,1)
    if(screen.trim())visible=true
    log.push(('第 '+elapsed+' 秒'+(click?' · 点击「'+click+'」':'')+'　'+(screen||'无显示')).slice(0,340))
    if(s.expect){
     if(!screen.includes(s.expect))throw Error('画面未出现预期文字「'+s.expect+'」')
     log.push('✓ 匹配「'+s.expect+'」');checks++
    }
  }
  if(!visible)throw Error('模拟过程中没有看到任何文字或按钮')
  return {state:'passed',note:'界面试跑通过 · '+(checks?checks+' 项预期符合':'仅验证回调与显示'),log}
 }catch(e){return {state:'failed',note:e.message||'脚本运行失败',log}}
 finally{l.lua_close(L)}
}
self.onmessage=({data})=>{
 try{
   const files=data.files,luaFiles=files.filter(f=>/\.lua$/i.test(f.path)),log=[]
   for(const f of files){
     if(/\.json$/i.test(f.path)){JSON.parse(f.text);log.push(f.path+' · JSON 通过')}
     if(/\.lua$/i.test(f.path))luaparse.parse(f.text,{luaVersion:'5.3'})
   }
   if(data.game==='2054970'&&luaFiles.length===1){
     const result=simulate(luaFiles[0].text,data.steps)
     self.postMessage({...result,log:[...log,...result.log]});return
   }
   if(data.game==='413150'&&files.some(f=>f.path.endsWith('/content.json'))){
     const patch=JSON.parse(files.find(f=>f.path.endsWith('/content.json')).text)
     const seen=new Set()
     for(const change of patch.Changes){
       for(const [day,line] of Object.entries(change.Entries)){
         const id=change.Target.split('/').pop()+' · '+day
         if(seen.has(id))throw Error('同一条台词重复 · '+id)
         seen.add(id);log.push(id+'　'+String(line).slice(0,160))
       }
     }
     self.postMessage({state:'passed',note:'台词映射预演 · '+seen.size+' 条',log:log.slice(0,16)});return
   }
   self.postMessage({state:'limited',note:luaFiles.length?'只支持单个 Lua 界面脚本的模拟运行':'源码工程，未编译或运行',log:[...log,'已核对项目路径和文件类型，未调用外部 SDK']})
 }catch(e){self.postMessage({state:'failed',note:String(e.message).slice(0,250),log:[]})}
}
