// Run with npm ci --ignore-scripts and node bundle.cjs in this directory.
// Only the VM, math, string and base functions are linked. No JS bridge or package loader.
const fs=require('fs'), path=require('path')
const target=path.join(__dirname,'../src/ui')
require('esbuild').build({
 plugins:[{name:'limit-concat',setup(build){
   build.onLoad({filter:/[\\/]lualib\.js$/},()=>({contents:"exports.lua_assert = require('./llimits.js').lua_assert"}))
   build.onLoad({filter:/[\\/]lvm\.js$/},args=>{
     const code=fs.readFileSync(args.path,'utf8'), alloc='let buff = new Uint8Array(tl);'
     if(!code.includes(alloc))throw Error('Review Lua string limit before updating the VM')
     return {contents:code.replace(alloc,'if(tl>8192) throw Error("Lua string limit"); '+alloc)}
   })
 }}],
 stdin:{contents:"module.exports={...require('fengari/src/fengaricore'),lua:require('fengari/src/lua'),aux:require('fengari/src/lauxlib'),...require('fengari/src/lbaselib'),...require('fengari/src/ltablib'),...require('fengari/src/lmathlib'),...require('fengari/src/lstrlib')}",resolveDir:__dirname},
 bundle:true,minify:true,platform:'browser',globalName:'ModLua',define:{process:'undefined','process.env.FENGARICONF':'undefined'},
 outfile:path.join(target,'vm.js')
})
fs.writeFileSync(path.join(target,'LuaVM-LICENSE.txt'),['fengari','sprintf-js'].map(pkg=>pkg+'\n'+fs.readFileSync(path.join(__dirname,'node_modules',pkg,'LICENSE'),'utf8')).join('\n'))
