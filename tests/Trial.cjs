const vm=require('node:vm'),fs=require('node:fs'),assert=require('node:assert/strict'),path=require('node:path')
const ctx=vm.createContext({self:{postMessage(x){ctx.result=x}},TextEncoder,TextDecoder,console},{codeGeneration:{strings:false,wasm:false}})
const program=['luaparse.js','vm.js','trial-worker.js'].map(n=>fs.readFileSync(path.join(__dirname,'../src/ui',n),'utf8')).join('\n;\n')
vm.runInContext(program,ctx,{timeout:2000})
function test(text,state,steps=[],game='2054970',file='test.lua'){
 ctx.data={files:[{path:file,text}],game,steps};ctx.result=null
 vm.runInContext('self.onmessage({data})',ctx,{timeout:2000})
 assert.equal(ctx.result.state,state,JSON.stringify(ctx.result))
 console.log('PASS',ctx.result.note)
}
let base='local n=0\nre.on_draw_ui(function() if imgui.button("+") then n=n+1 end imgui.text("分数 "..tostring(n)) end)'
test(base,'passed',[{click:'+',expect:'分数 1'}])
test(base,'failed',[{click:'+',expect:'分数 2'}])
test(base,'failed',[{click:'missing'}])
test('local t=os.time() re.on_frame(function() draw.text(string.format("%02d",math.floor(os.difftime(os.time(),t)/60)),10,20,0xFFFFFFFF) end)','passed',[{seconds:300,expect:'05'}])
test('local n=true re.on_draw_ui(function() local x,v=imgui.checkbox("已完成",n) n=v end)','passed',[{click:'已完成',expect:'off'}])
test('local x =','failed')
for(const s of ['require("os")','_ENV["io"]()','os.execute("whoami")','while true do end','imgui.text=1','local s=string.rep("a",20000)','re.on_frame(function() return sdk.foo() end)','load("return 42")()'])test(s,'limited')
test('local x="abc" re.on_frame(function() x=x..x draw.text("hi",2,1,1) end)','failed',Array(8).fill({seconds:1}))
test('{"Changes":[{"Target":"Characters/Dialogue/Abigail","Entries":{"Mon":"你好"}}]}','passed',[],'413150','Example/content.json')
