const {createHub}=require('../src/server.cjs')
const {chromium}=require('playwright'),fs=require('fs'),assert=require('node:assert/strict')
async function test(){
 const dir=fs.mkdtempSync('build/quick-ui-')
 const {starter}=require('../src/model.js')
 const flow=structuredClone(starter)
 flow.nodes.push({id:'empty',kind:'script',value:'',x:300,y:40})
 flow.edges.push(['a','empty'])
 fs.writeFileSync(dir+'/workspace.json',JSON.stringify({rev:2,flows:[flow],scripts:[],pc:[],phone:[],runs:[{flow:flow.id,rev:2,status:'Completed',lines:[]}]}))
 const {server,pcKey}=createHub(dir,'build/runtime/web',0)
 await require('events').once(server,'listening')
 const base='http://127.0.0.1:'+server.address().port
 const browser=await chromium.launch({channel:'msedge'})
 try{
 const state=await (await fetch(base+'/api/state',{method:'POST',headers:{Authorization:'Bearer '+pcKey,'Content-Type':'application/json'},body:'{}'})).json()
 assert.equal(state.flows[0].nodes.length,4)
 assert.equal(state.flows[0].edges.length,3)
 state.pc=false;state.cmd={approved:true,quickRun:true,id:'test'}
 const p=await browser.newPage({viewport:{width:390,height:844},hasTouch:true,isMobile:true,colorScheme:'dark'})
 p.setDefaultTimeout(12000)
 await p.addInitScript(s=>{
   localStorage.setItem('synk.commands.v1',JSON.stringify([{name:'Windows version',id:'1',line:'ver'}]))
   window.Companion={events:()=>JSON.stringify({rules:[]}),signCMD:()=> 'mock',post:(id,name,body)=>{
      const res={state:s,cmdchallenge:{challenge:'test'},cmdonce:{ok:true,output:'Windows version output'}}
      window.receiveResult(id,200,JSON.stringify(res[name]||{}))
   }}
 },state)
 await p.goto(base)
 const tap=name=>p.getByRole('button',{name,exact:true}).tap()
 await tap('Open PC check-in graph')
 await p.locator('footer').getByText('Not run').waitFor()
 await tap('Commands')
 await tap('Run Windows version')
 await p.locator('.cmd-result').getByText('Windows version output').waitFor()
 assert.equal(await p.locator('.page-terminal').count(),0)
 await tap('Options for Windows version')
 await p.waitForTimeout(800)
 await p.screenshot({path:'build/quick22.png'})
 console.log('PASS empty script cleanup, stale output, inline command and overflow menu')
 }finally{await browser.close();server.close()}
}
test().then(()=>process.exit(0)).catch(e=>{console.error(e);process.exit(1)})
