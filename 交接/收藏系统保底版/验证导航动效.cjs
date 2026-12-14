const fs=require('fs'),vm=require('vm'),assert=require('assert'),{createCanvas,Image,GlobalFonts}=require('@napi-rs/canvas'),sharp=require('sharp')
GlobalFonts.registerFromPath('C:/Windows/Fonts/msyhbd.ttc','Microsoft YaHei')
const src=fs.readFileSync('收藏系统交互预览.html','utf8').split('<script>')[1].split('</script>')[0]
const cv=createCanvas(900,1600);cv.getBoundingClientRect=()=>({left:0,top:0,width:360,height:640})
const nav={children:[],append(b){this.children.push(b)}},buttons=[{},{},{}],output={}
const document={querySelector:k=>({canvas:cv,nav,output})[k],querySelectorAll:()=>buttons,createElement:k=>k==='canvas'?createCanvas(1,1):{classList:{toggle(k,a){this.active=a}}}}
Image.prototype.decode=function(){return new Promise((resolve,reject)=>{this.onload=resolve;this.onerror=reject})}
let now=0,seq=0,reduced=false
const queue=new Map()
const sandbox={document,Image,setTimeout,clearTimeout,performance:{now:()=>now},requestAnimationFrame:fn=>{queue.set(++seq,fn);return seq},cancelAnimationFrame:i=>queue.delete(i),matchMedia:()=>({matches:reduced})}
vm.runInNewContext(src.replace('Promise.all','this.ready=Promise.all').replace('function sync()', 'globalThis.ctrl=ctrl;function sync()').replace('return {demo,hit,check','return {weights:()=>navWeights,demo,hit,check'),sandbox)
sandbox.ready.then(async()=>{
 const {ctrl}=sandbox
 const tick=dt=>{now+=dt;let list=[...queue.values()];queue.clear();list.forEach(fn=>fn(now));assert.ok(queue.size<=1)}
 function tap(i){
  const w=ctrl.weights(),x=198*i+108*w.slice(0,i).reduce((s,t)=>s+t,0)+99+54*w[i]
  cv.onclick({clientX:x*.4,clientY:600})
  assert.equal(ctrl.check().screen,[5,6,0,7][i])
 }
 const frames=[],delay=[],crop=createCanvas(675,180),g=crop.getContext('2d')
 function sample(ms){
  g.drawImage(cv,0,1360,900,240,0,0,675,180)
  frames.push(Buffer.from(g.getImageData(0,0,675,180).data));delay.push(ms)
 }
 for(let i of [1,2,3,0]){
  tap(i)
  assert.equal(queue.size,1)
  for(let j=0;j<10;j++){tick(25);sample(j===9?800:j%2?30:20)}
  assert.equal(ctrl.weights()[i],1)
  assert.equal(queue.size,0)
 }
 for(let i of [3,0,2,1,2,3,1,0]){
  const start=ctrl.weights().slice()
  tap(i);assert.deepStrictEqual(ctrl.weights(),start)
  tick(60);assert(Math.abs(ctrl.weights().reduce((a,b)=>a+b,0)-1)<1e-6)
 }
 tick(250);assert.equal(ctrl.weights()[0],1)
 reduced=true;tap(2);assert.equal(queue.size,0);assert.equal(ctrl.weights()[2],1)
 console.log('Animation, rapid switching & reduced motion PASS')
 const name='底部导航切换.gif'
 await sharp(Buffer.concat(frames),{raw:{width:675,height:180*frames.length,channels:4,pageHeight:180}}).gif({loop:0,delay,dither:0,effort:5}).toFile(name)
 const m=await sharp(name,{animated:true}).metadata()
 console.log(m.pages,m.pageHeight,m.loop,fs.statSync(name).size)
 assert.equal(m.pages,40)
}).catch(e=>{console.error(e.stack.slice(0,500));process.exitCode=1})
