const fs=require('fs'),{createCanvas,loadImage,GlobalFonts}=require('@napi-rs/canvas'),sharp=require('sharp')
GlobalFonts.registerFromPath('C:/Windows/Fonts/msyhbd.ttc','Hei')
GlobalFonts.registerFromPath('C:/Windows/Fonts/simkai.ttf','Kai')
const base='../../TEngine/UnityProject/Assets/AssetRaw/UI/',old='../首期30种藏品/',rows=JSON.parse(fs.readFileSync(old+'陈列设定.json','utf8')).items
const amounts=[580,480,680,420,350,780,980,750,860,1200,5880,3800,4500,4600,5200,5600,6300,4800,22800,16800,18800,20600,25800,32800,88888,69800,96800,128800,688888,368888]
const counts=[4,2,5,0,2,1,4,1,0,1,2,5,3,1,0,1,0,3,0,2,1,0,1,0,4,1,0,0,0,0]
rows.forEach((r,i)=>{r.value=amounts[i];r.count=counts[i]})
let html=fs.readFileSync(old+'木架陈列预览.html','utf8')
let deco=html.slice(html.indexOf('function draw('),html.indexOf('function scene('))
let sizes={}, A={},data={},spec={},dir='紧凑切图'
fs.mkdirSync(dir,{recursive:true})
async function get(n,f,b,original=true){
 let buf=fs.readFileSync(f);A[n]=await loadImage(buf);data[n]='data:image/png;base64,'+buf.toString('base64')
 if(b){spec[n]={size:[A[n].width,A[n].height],borderLBRTop:b,mode:n==='alley-paving'?'Tiled':'Sliced',file:f,bytes:buf.length};if(!original)sizes[n]=buf.length}
}
async function texture(n,w,h,b,paint){
 let c=createCanvas(w,h),g=c.getContext('2d')
 function shape(inset,y,bottom,r,fill,stroke,lw=1){
 let f=fill
 if(Array.isArray(fill)){f=g.createLinearGradient(0,y,0,h-bottom);fill.forEach(([t,v])=>f.addColorStop(t,v))}
 g.beginPath();g.roundRect(inset,y,w-inset*2,h-y-bottom,r);g.fillStyle=f;g.fill();if(stroke){g.strokeStyle=stroke;g.lineWidth=lw;g.stroke()}
 }
 paint(shape,g)
 let f=dir+'/'+n+'.png';fs.writeFileSync(f,c.toBuffer('image/png'));await get(n,f,b,false)
}
;(async()=>{
await texture('collection-panel',120,136,[56,68,56,60],s=>{
 s(1,1,1,51,'#af5319','#88400f',2);s(1,1,9,51,[[0,'#ffeda9'],[.2,'#ffcf64'],[.8,'#feba48'],[1,'#f79626']],'#ffa132',2)
 s(6,5,15,46,'#ffcd5a','#fff4bc',3);s(12,12,18,40,'#ffeac0','#d68b35',3);s(16,16,23,36,[[0,'#fff7dc'],[.26,'#ffefcd'],[.74,'#ffefcd'],[1,'#ffe4b0']],'#fff9e2',3)
})
await texture('collection-frame',76,86,[34,38,34,40],s=>{
 s(1,1,1,30,'#909090');s(1,1,6,30,'#e2e2e2')
 s(4,4,9,27,'#fff','#ffffff',2);s(8,8,12,23,[[0,'#bababa'],[.2,'#dcdcdc'],[.72,'#dcdcdc'],[1,'#efefef']])
 s(11,11,16,20,[[0,'#ffffffd5'],[.35,'#ffffff96'],[.7,'#ffffff80'],[1,'#ffffff00']])
})
await texture('collection-action',124,140,[58,70,58,64],s=>{
 s(1,1,1,56,'#a44b13','#88390c',1);s(1,1,8,56,[[0,'#ffce50'],[.65,'#ffa826'],[1,'#e26c05']])
 s(2,1,15,54,[[0,'#fff3a1'],[.18,'#ffe57b'],[.46,'#ffda54'],[.6,'#ffd348'],[1,'#ffaf10']],'#ffbb2f',3)
 s(7,6,20,49,'#ffffff08','#fff4a0',4);s(12,11,24,45,'#ffffff00','#ffd447',2)
})
await texture('collection-meter',38,42,[17,20,17,18],s=>{s(0,0,0,18,'#a55b20');s(1,2,2,17,'#d5954b');s(3,4,4,16,'#733018');s(4,8,5,14,'#90471e')})
await texture('collection-fill',32,36,[14,15,14,15],s=>{s(0,0,0,15,'#4c841a');s(0,0,4,15,[[0,'#eafa8a'],[.26,'#b9e851'],[.8,'#91d63a'],[1,'#6ab121']])})
const existing=JSON.parse(fs.readFileSync('../闪电版关卡切图/切图参数.json','utf8').replace(/^\uFEFF/,''))
for(let n of ['order-bg','remain-bg','alley-paving','prop-label-bg']) await get(n,base+'Game/'+n+'.png',existing[n].borderLBRTop)
for(let n of ['btn-arrow','flower-bottom-left','flower-bottom-right','sunlight','energy-add'])await get(n,base+'Game/'+n+'.png')
for(let n of ['safe','parcel'])await get(n,base+'GameElement/'+n+'-small.png')
for(let r of rows)await get(r.id,old+r.art)
for(let n of ['record','crown'])await get(n,old+'配件/'+n+'.png')
await get('book','../小屋与订单初稿/PNG/book.png')
fs.writeFileSync('九宫与平铺参数.json',JSON.stringify(spec,null,2))
console.log(sizes, spec['order-bg'],spec['remain-bg'])
await get('vault',base+'GameElement/safe-large.png')
fs.writeFileSync('品质池.json',JSON.stringify(rows.map(({id,name,q,safe})=>({id,name,q,safe})),null,2))
const rule=fs.readFileSync('保险箱保底.js','utf8')

const wall=html.match(/"house":"data:image[^;]+;base64,([^"]+)/)[1]
data.house='data:image/jpeg;base64,'+wall
A.house=await loadImage(Buffer.from(wall,'base64'))
for(const n of ['btn-setting','energy-icon','prop-coin-icon'])await get(n,base+'Game/'+n+'.png')
await get('task','../小屋外景主页/PNG/task.png')
await get('bag','../小屋与订单初稿/PNG/bag.png')
const prev=fs.readFileSync('../废品大棚主页/大棚陈列预览.html','utf8')
const hud=prev.slice(prev.indexOf('function grad('),prev.indexOf('function foot(')).replace(/function label\(.*\n/,'').replace(/function icon\(.*\n/,'').replace(/function plaque9\(.*\n/,'').replaceAll("icon(","art(")

await get('cottage','../小屋与订单初稿/PNG/cottage.png')
let paint=rule+'\n'+"function app(c,A,rows,spec,canvas,preview){\nconst g=c.getContext('2d'), text='#6c351c',light='#fff8dc', muted='#955d32'\nconst tones=['#a9d979','#78c6fa','#c7a0f7','#ffcd5f','#ff8877'],ink=['#426521','#225d91','#78439c','#9a490c','#ac2927'],grades=['绿色','蓝色','紫色','金色','红色']\nlet state={screen:0,id:24,page:0,q:-1},actions=[]\nlet caches={}\nfunction rect(x,y,w,h,r,f,s,l=1){g.beginPath();g.roundRect(x,y,w,h,r);if(f){g.fillStyle=f;g.fill()}if(s){g.lineWidth=l;g.strokeStyle=s;g.stroke()}}\nfunction label(t,x,y,sz,col=text,font='Hei',align='center',max=890){\n g.fillStyle=col;g.font=(preview?(font==='Kai'?'bold '+sz+'px KaiTi,STKaiti,serif':'bold '+sz+'px \"Microsoft YaHei\",sans-serif'):sz+'px '+font);g.textAlign=align;g.textBaseline='middle';g.fillText(t,x,y,max)}\nfunction shade(fn,blur=13,dy=8,color='#73290e58'){g.save();g.shadowColor=color;g.shadowBlur=blur;g.shadowOffsetY=dy;fn();g.restore()}\nfunction icon(n,x,y,w,h,d=true,flip=false){\n let im=A[n],s=Math.min(w/im.width,h/im.height)\n g.save();g.translate(x,y);if(flip)g.scale(-1,1)\n let put=()=>g.drawImage(im,-im.width*s/2,-im.height*s/2,im.width*s,im.height*s);if(d)shade(put,10,7);else put();g.restore()\n}\nfunction slice(n,x,y,w,h,k=1,tint=''){\n let key=[n,w,h,k,tint].join('/'),u=caches[key]\n if(!u){\n u=canvas(w,h);let v=u.getContext('2d'),im=A[n],[l,b,r,t]=spec[n].borderLBRTop\n k=Math.min(k,(w-1)/(l+r),(h-1)/(t+b))\n let a=[0,l,im.width-r,im.width],d=[0,t,im.height-b,im.height],p=[0,Math.round(l*k),w-Math.round(r*k),w],q=[0,Math.round(t*k),h-Math.round(b*k),h]\n for(let j=0;j<3;j++)for(let i=0;i<3;i++)v.drawImage(im,a[i],d[j],a[i+1]-a[i],d[j+1]-d[j],p[i],q[j],p[i+1]-p[i],q[j+1]-q[j])\n if(tint){v.globalCompositeOperation='source-atop';let gr=v.createLinearGradient(0,0,0,h);gr.addColorStop(0,tint+'55');gr.addColorStop(1,tint+'cc');v.fillStyle=gr;v.fillRect(0,0,w,h);v.globalCompositeOperation='source-over'}\n caches[key]=u\n }\n g.drawImage(u,x,y)\n}\nfunction click(x,y,w,h,run){actions.push({x,y,w,h,run})}\nfunction star(x,y,r,fill=true){\n g.save();g.translate(x,y);g.beginPath();for(let i=0;i<10;i++){let a=i*Math.PI/5-Math.PI/2,s=i%2?r*.55:r;g.lineTo(Math.cos(a)*s,Math.sin(a)*s)}g.closePath()\n g.lineWidth=r*.15;g.lineJoin='round';g.strokeStyle=fill?'#c07413':'#ac7144';g.stroke();g.fillStyle=fill?'#ffcd26':'#dbb185';g.fill();g.restore()\n}\nfunction spark(x,y,s,color='#fff8ca'){\n g.save();g.translate(x,y);g.fillStyle=color;g.beginPath();g.moveTo(0,-s);g.quadraticCurveTo(1,-1,s*.72,0);g.quadraticCurveTo(1,1,0,s);g.quadraticCurveTo(-1,1,-s*.72,0);g.quadraticCurveTo(-1,-1,0,-s);g.closePath();g.fill();g.restore()\n}\nfunction bg(withFlowers=true){\n for(let i=0;i<3;i++)for(let j=0;j<4;j++)g.drawImage(A['alley-paving'],i*450,j*450,450,450)\n rect(0,0,900,1600,0,'#ffe1a944');g.drawImage(A.sunlight,0,0,900,900)\n if(!withFlowers)return\n icon('flower-bottom-left',66,1463,170,300,false);icon('flower-bottom-right',843,1463,165,300,false)\n}\nfunction plaque(t,y,w=492){shade(()=>slice('order-bg',450-w/2,y,w,142,.98))\n label(t,450,y+69,58,'#602708','Kai','center',w-136)}\nfunction panel(x,y,w,h,k=1){shade(()=>slice('collection-panel',x,y,w,h,k),21,14)}\nfunction button(t,x,y,w,h,fn){shade(()=>slice('collection-action',x,y,w,h,1));label(t,x+w/2,y+h/2-7,Math.min(46,h*.38));if(fn)click(x,y,w,h,fn)}\nfunction back(fn){icon('btn-arrow',89,94,96,96,true,true);click(16,20,137,145,fn)}\nfunction close(fn){slice('prop-label-bg',745,224,93,91,.9);g.save();g.translate(788,265);g.strokeStyle='#a74322';g.lineWidth=11;g.lineCap='round';g.beginPath();g.moveTo(-14,-14);g.lineTo(14,14);g.moveTo(-14,14);g.lineTo(14,-14);g.stroke();g.restore();click(714,185,154,155,fn)}\nfunction meter(x,y,w,h,n,total){slice('collection-meter',x,y,w,h);if(n>0)slice('collection-fill',x+5,y+6,Math.max(h-10,Math.round((w-10)*n/total)),h-11)}\nfunction format(x){return x.toLocaleString('en-US')}\nfunction lv(i){let n=rows[i].count;return n<1?0:n<2?1:n<5?2:3}\nfunction stars(n,x,y,s=18){for(let j=0;j<3;j++)star(x+(j-1)*s*2.65,y,s,n>j)}\nfunction chip(t,x,y,w,color,font=25){rect(x-w/2,y-22,w,44,21,color);label(t,x,y,font,light)}\nfunction card(i,x,y,w,h){\n let o=rows[i],gray=!o.count\n shade(()=>slice('collection-frame',x,y,w,h,.97,gray?'#d6b99c':tones[o.q]),5,4)\n\n\n if(gray){\n let im=A[o.id],m=canvas(im.width,im.height),q=m.getContext('2d');q.drawImage(im,0,0);q.globalCompositeOperation='source-in';q.fillStyle='#936c53';q.fillRect(0,0,m.width,m.height);A.sh=m;icon('sh',x+w/2,y+h*.36,w*.70,h*.5,false)\n label('?',x+w/2,y+h*.37,49,'#fff5ce')\n }else icon(o.id,x+w/2,y+h*.36,w*.73,h*.52)\n if(o.safe){icon('safe',x+28,y+29,48,49)}\n label(o.name,x+w/2,y+h*.690,28,gray?'#855d44':text,'Hei','center',w-18)\n if(gray)label('未获得',x+w/2,y+h*.864,23,'#8b5b3a')\n else stars(lv(i),x+w/2,y+h*.862,16)\n\n click(x,y,w,h,()=>open(1,i))\n}\nfunction tabs(y){\n let a=['全部',...grades]\n a.forEach((n,j)=>{let x=74+j*126,on=state.q===j-1\n if(on)slice('remain-bg',x,y,119,70,.65);else slice('prop-label-bg',x,y+1,121,71,.56)\n label(n,x+58,y+32,29,on?light:j===0?text:ink[j-1])\n click(x,y,123,74,()=>{state.q=j-1;state.page=0;render()})})\n}\nfunction pager(y,count){\n let p=state.page\n label((p+1)+' / '+count,450,y,34)\n if(count>1)for(let a of [-1,1]){\n let x=450+a*153;icon('btn-arrow',x,y,76,76,false,a<0)\n click(x-60,y-54,120,110,()=>{state.page=(p+a+count)%count;render()})\n }}\nconst navItems=[['cottage','主页',5],['task','任务',6],['book','藏品屋',0],['bag','商店',7]]\nlet navWeights=null,navFrom=null,navFrame=0,navBase=null\nconst isTab=s=>navItems.some(item=>item[2]===s)\nfunction stopNav(){\n if(navFrame)cancelAnimationFrame(navFrame)\n navFrame=0\n}\nfunction bottomNav(active){\n const target=navItems.map(item=>Number(item[2]===active))\n const from=navFrom\n navFrom=null\n shade(()=>slice('collection-panel',-10,1413,920,267,1.05),16,-5,'#70320047')\n const firstAction=actions.length\n function drawItems(weights){\n  navWeights=weights\n  actions.length=firstAction\n  let left=0\n  navItems.forEach(([asset,title,screen],i)=>{\n   const w=weights[i],right=i===3?900:left+198+108*w\n   const x=(left+right)/2,scale=1+.30*w\n   if(i){\n    rect(left-1,1458,2,91,1,'#b568233f')\n    rect(left+1,1458,2,91,1,'#fffbed')\n   }\n   g.save()\n   g.globalAlpha=Math.min(1,.84+.16*w)\n   icon(asset,x,1477-30*w,108*scale,96*scale)\n   g.restore()\n   const mix=(a,b)=>Math.round(a+(b-a)*w)\n   const col='rgb('+mix(146,109)+','+mix(87,48)+','+mix(43,14)+')'\n   label(title,x,1551-13*w,34*(1+.2*w),col)\n   click(left,1413-31*Math.max(0,w),right-left,220,()=>{if(screen!==active)open(screen)})\n   left=right\n  })\n }\n if(!from){drawItems(target);return}\n // Cache the clean strip once, preserving the page artwork behind raised icons.\n if(!navBase)navBase=canvas(900,244)\n const baseCtx=navBase.getContext('2d')\n baseCtx.clearRect(0,0,900,244)\n baseCtx.drawImage(c,0,1356,900,244,0,0,900,244)\n drawItems(from)\n const start=performance.now()\n function animate(now){\n  const t=Math.max(0,Math.min(1,(now-start)/250)),u=t-1\n  const k=1+2.15*u*u*u+1.15*u*u\n  g.drawImage(navBase,0,1356)\n  drawItems(t===1?target:target.map((v,i)=>from[i]+(v-from[i])*k))\n  navFrame=t===1?0:requestAnimationFrame(animate)\n }\n navFrame=requestAnimationFrame(animate)\n}\nfunction tabPreview(){\n const task=state.screen===6\n bg(false)\n panel(80,405,740,725)\n plaque(task?'任务':'商店',324,402)\n icon(task?'task':'bag',450,664,266,247)\n label(task?'每完成 30 单，获得幸运保险箱':'垃圾桶皮肤  ·  地板皮肤',450,878,37)\n label('入口预览',450,989,29,muted)\n bottomNav(state.screen)\n}\nfunction album(){\n bg(false)\n panel(33,196,834,1170)\n if(state.screen===0){plaque('藏品屋',98,415);back(()=>open(5))}\n let list=rows.map((o,i)=>i).filter(i=>state.q<0||rows[i].q===state.q)\n const cnt=rows.filter(o=>o.count).length,xp=rows.reduce((s,o,i)=>s+lv(i),0),tier=houseLevel(xp),full=tier>=7\n const value=rows.reduce((a,o)=>a+o.count*o.value,0)\n label('小屋 '+tier+' 级',88,290,41,text,'Hei','left')\n meter(299,269,390,41,full?15:xp%15,15)\n label(full?'已满级':xp%15+' / 15',812,290,31,text,'Hei','right')\n rect(83,331,734,66,24,'#f8dfa7')\n label('已点亮',119,364,30,muted,'Hei','left')\n label(cnt+' / '+rows.length,366,364,33,text,'Hei','right')\n rect(412,343,2,42,1,'#ce915c80')\n label('收藏估值',450,364,30,muted,'Hei','left')\n label(format(value),786,364,32,text,'Hei','right',195)\n tabs(414)\n list.slice(state.page*9,state.page*9+9).forEach((i,j)=>card(i,83+j%3*251,505+Math.floor(j/3)*249,232,234))\n pager(1288,Math.max(1,Math.ceil(list.length/9)))\n bottomNav(0)\n}\nfunction houseLevel(s){return Math.min(7,1+Math.floor(s/15))}\nfunction home(){\n const energy=5,levels=rows.map((o,i)=>lv(i)),night=state.scene==='max',decorated=state.scene!=='empty'\n function art(im,x,y,w,h){let k=Math.min(w/im.width,h/im.height);shade(()=>g.drawImage(im,x-im.width*k/2,y-im.height*k/2,im.width*k,im.height*k),8,6,'#512b2552')}\n /*HUD*/\n function blob(x,y,w,h,c,rot=0){g.beginPath();g.ellipse(x,y,w,h,rot,0,Math.PI*2);g.fillStyle=c;g.fill()}\n function wire(x,y,X,Y,u,v,col,width){\n  g.beginPath();g.moveTo(x,y);g.quadraticCurveTo(u,v,X,Y);g.strokeStyle=col;g.lineWidth=width;g.stroke()\n }\n function flags(x,y,X,Y,sag,count){\n  wire(x,y,X,Y,(x+X)/2,(y+Y)/2+sag,'#98562a',6)\n  wire(x,y-1,X,Y-1,(x+X)/2,(y+Y)/2+sag-1,'#ffdf84',3)\n  for(let i=0;i<count;i++){\n   let t=(i+1)/(count+1),a=(X-x)/(count+1)*.39\n   g.save();g.translate(x+t*(X-x),y+t*(Y-y)+2*t*(1-t)*sag)\n   g.rotate(Math.atan2(Y-y+2*sag*(1-2*t),X-x))\n   let col=['#ff5c3d','#ffcc32','#1fbfac','#fc776c','#ffbd25'][i%5]\n   g.beginPath();g.moveTo(-a,0);g.lineTo(a,0);g.lineTo(1,37);g.closePath()\n   g.strokeStyle='#9f4c23';g.lineJoin='round';g.lineWidth=3;g.stroke();g.fillStyle=grad(0,37,col,'#bd4b24');g.fill()\n   g.fillStyle=col;g.globalAlpha=.78;g.fill();g.globalAlpha=1\n   g.strokeStyle='#fff8ca';g.beginPath();g.moveTo(-a+1,2);g.lineTo(a-1,2);g.stroke();g.restore()\n  }\n }\n function clay(x,y,w,h,col1,col2,angle=0){\n  const f=g.createRadialGradient(x-w*.34,y-h*.49,0,x,y,Math.max(h,w))\n  f.addColorStop(0,col1);f.addColorStop(1,col2)\n  blob(x,y,w,h,f,angle)\n }\n function pot(x,y){\n  g.save();g.translate(x,y);blob(0,2,41,9,'#642f2466')\n  rect(-27,-36,54,40,11,grad(-36,40,'#a13c16','#ed8134'),'#9e4118',2)\n  rect(-24,-26,8,23,4,'#ffb56075')\n  rect(-34,-43,68,16,7,grad(-43,16,'#ffbf73','#e06725'),'#a74613',2)\n  for(let i=-2;i<=2;i++){\n   clay(i*14,-51,11,19,'#c3de45','#38711a',i*.43)\n  }\n  for(let [a,b] of [[-23,-64],[0,-79],[24,-61]]){\n   shade(()=>{\n    for(let j=0;j<6;j++)clay(a+Math.cos(j*1.047)*11,b+Math.sin(j*1.047)*11,9,7,a===0?'#ffb78c':'#ffffff',a===0?'#e94025':'#ebbd83',j*1.047)\n    clay(a,b,8,8,'#ffec57','#e88700')\n   },3,3,'#72380870')\n  }\n  g.restore()\n }\n g.save()\n g.translate(0,-53)\n g.drawImage(A.house,0,0,900,1600)\n if(night){\n  rect(0,0,900,1600,0,grad(0,1400,'#07124de5','#28215a69'))\n  for(let i=1;i<68;i++)spark(i*137%896,10+i*241%537,2+i%5,'#fff6def0')\n  glow(439,1103,303,'#ffb435b0','#ff872400')\n }\n g.save();g.scale(900/941,1600/1672)\n if(levels[7]){wire(190,600,108,656,139,591,'#904422',5);wire(190,598,108,654,139,589,'#ffd678',2)}\n if(decorated){\n  flags(188,598,473,561,118,7);flags(473,561,766,550,120,7)\n }\n if(night){\n  shade(()=>slice('remain-bg',355,1055,238,85,.75))\n  label('巷口回收站',474,1092,36,'#fff1bc','Kai')\n }\n if(night){\n  for(let j=0;j<3;j++){\n   let x=49+211*j\n   wire(x,974,x+211,974,x+105,1013,'#743208',4)\n   for(let k=0;k<6;k++){\n    let t=(k+.5)/6,X=x+t*211,Y=978+t*(1-t)*78\n    glow(X,Y,night?44:19,'#ffdd4cc5','#ffc21d00')\n    blob(X,Y,7,9,'#ffcb22');blob(X,Y-2,5,6,'#ffffc8')\n   }\n  }\n }\n rows.forEach((o,i)=>draw(g,A,o,levels[i]))\n if(decorated){pot(327,1250);pot(531,1247)}\n g.restore()\n g.restore()\n top(false)\n button(state.resume?'继续订单':'接取订单',194,1242,512,136,()=>notice(state.resume?'当前订单':'选择订单'))\n bottomNav(5)\n function notice(title){\n  stopNav()\n  actions=[];rect(0,0,900,1600,0,'#35171192')\n   panel(97,574,706,402);plaque(title,494,470)\n   label(state.resume?'旧巷回收  ·  已整理 48 / 102 件':'简单  ·  困难  ·  超难  ·  绝难',450,740,34)\n   label('主页演示  ·  点击返回',450,865,28,muted)\n  click(0,0,900,1600,render)\n }\n}\nfunction glow(x,y,r,c1,c2){let grad=g.createRadialGradient(x,y,0,x,y,r);grad.addColorStop(0,c1);grad.addColorStop(1,c2);g.fillStyle=grad;g.fillRect(x-r,y-r,r*2,r*2)}\nfunction burst(x,y,r,color){\ng.save();g.translate(x,y)\nlet gr=g.createLinearGradient(0,0,0,-r);gr.addColorStop(0,color);gr.addColorStop(1,'#fff3bf00')\nfor(let i=0;i<18;i++){g.fillStyle=gr;g.beginPath();g.moveTo(0,0);g.lineTo(-r*.1,-r);g.lineTo(r*.1,-r);g.fill();g.rotate(Math.PI/9)}\ng.restore()\n}\nfunction stage(o,n,x,y,w,h){\ng.save();g.translate(x,y);let scale=Math.min(w/o.w,h/o.h);g.scale(scale,scale);g.translate(-o.x,-o.y);draw(g,A,o,n);g.restore()\n}\nfunction pips(y,now,o){\n for(let j=1;j<=3;j++){\n let x=137+(j-1)*216\n slice('collection-frame',x,y,191,186,.72,now===j?tones[o.q]:'#f6d9a7')\n stage(o,j,x+96,y+75,152,108)\n label(o.stage[j-1]+' 件',x+96,y+150,26,now===j?ink[o.q]:muted)\n }}\nfunction cover(){album();actions=[];rect(0,0,900,1600,0,'#321703b0')}\nfunction info(i){\n let o=rows[i],n=lv(i),goal=n===0?1:n===1?2:5\n cover();panel(65,242,770,1131);plaque('藏品详情',167,476);close(()=>open(0))\n glow(450,532,269,tones[o.q]+'bd',tones[o.q]+'00')\n burst(450,530,280,'#fffdf1cd')\n icon(o.id,450,517,334,311)\n for(let [x,y] of [[224,516],[283,399],[644,552],[603,434]])spark(x,y,23,'#fffdf1')\n chip(grades[o.q],219,714,106,ink[o.q],27)\n label(o.name,296,714,42,text,'Hei','left',417)\n label('单件估值  '+format(o.value),450,784,32,muted)\n rect(119,830,658,2,1,'#dfb577')\n label(n===0?'未点亮':n===3?'已满级':'等级 '+n,144,889,32,text,'Hei','left')\n stars(n,356,887,21)\n label(n===3?'已集齐 5 件':o.count+' / '+goal+' 件',749,889,32,muted,'Hei','right')\n meter(141,928,616,39,o.count,goal)\n pips(1005,n,o)\n icon(o.safe?'safe':'parcel',o.safe?287:196,1262,68,68)\n if(!o.safe)icon('safe',273,1262,67,67)\n label(o.safe?'保险箱专属':'快递箱、保险箱可得',o.safe?493:532,1261,32,muted)\n}\nfunction upgrade(i){\n let o=rows[i],n=Math.max(2,lv(i))\n cover();panel(58,343,784,936);burst(450,465,355,'#ffce4c77');plaque('藏品升级',264,480)\n label(o.name,450,501,49)\n label('已收集 '+o.stage[n-1]+' 件',450,575,32,muted)\n for(let j=0;j<2;j++){\n let x=257+j*383,m=n-1+j\n shade(()=>slice('collection-frame',x-139,648,278,293,1,j?tones[o.q]:'#efce99'))\n stage(o,m,x,764,241,184)\n stars(m,x,884,22)\n if(j){spark(x+98,669,26);spark(x-105,820,23)}\n }\n icon('btn-arrow',450,797,94,94)\n label(o.region+'装饰已更新',450,1010,33)\n button('查看藏品',224,1090,452,121,()=>open(1,i))\n}\nfunction rare(i){\n let o=rows[i];bg();rect(0,0,900,1600,0,'#271034ee')\n const red=o.q===4\n glow(450,713,685,red?'#ff842e':'#ffca4a','#6b134c00')\n burst(450,707,620,'#fff3a871')\n for(let j=1;j<45;j++){let a=j*2.4,r=220+((j*97)%240),x=450+Math.cos(a)*r,y=700+Math.sin(a)*r;if(y>350&&y<1050&&x>33&&x<867)spark(x,y,6+(j%4)*5.2)}\n label('获得珍藏',450,267,83,'#ffedb6','Kai');spark(219,264,24);spark(681,264,24)\n chip(red?'红色藏品':'金色藏品',450,380,210,red?'#b1372b':'#a76712',32)\n g.save();g.translate(450,930);g.scale(1,.18);glow(0,0,285,'#ffe2a5','#ffc88c00');g.restore()\n shade(()=>icon(o.id,450,685,454,449,false),36,16,'#65240580')\n label(o.name,450,1059,57,'#fff2cd')\n label('收藏估值  '+format(o.value),450,1152,39,'#ffe092')\n if(o.safe){icon('safe',330,1242,56,56);label('保险箱专属',500,1242,32,'#ffedd1')}\n button('收下藏品',215,1361,470,130,()=>open(1,i))\n}\nconst loot=createLoot(rows)\nlet dry={gold:0,red:0},stock=rows.map(o=>o.count),opened=null,boxes=0,type='lucky'\nlet revealed=0,timer\nfunction revealNext(){\n clearTimeout(timer)\n const a=opened.drops\n if(revealed===a.length)return\n const delay=[270,390,640,970,1450][rows[a[revealed]].q]\n timer=setTimeout(()=>{revealed++;render();revealNext()},delay)\n}\nfunction pull(){\n if(opened)return\n let out=loot.open(type,dry,stock)\n opened={...out,before:stock}\n opened.drops.sort((i,j)=>rows[i].q-rows[j].q)\n revealed=preview?0:opened.drops.length\n if(preview)revealNext()\n dry=out.dry;stock=out.stock;boxes++\n rows.forEach((o,i)=>o.count=stock[i]);render()\n}\nfunction showRewards(){\n let best=opened.drops.reduce((a,b)=>rows[a].q>=rows[b].q?a:b)\n let up=opened.drops.find(i=>opened.before[i]>0&&[2,5].some(t=>opened.before[i]<t&&stock[i]>=t))\n if(rows[best].q>=3)open(3,best)\n else if(up!==undefined)open(2,up)\n else open(0)\n}\nfunction lucky(){\n let special=type==='lucky'\n bg();panel(48,235,804,1196)\n plaque(opened?'开箱收获':special?'幸运保险箱':'保险箱',162,530)\n if(!opened){\n  chip(special?'完成 30 单奖励':'普通保险箱',450,394,330,'#914e25',33)\n  glow(450,694,342,'#ffcb30','#ffd13800');burst(450,694,343,'#fffef7fa')\n  shade(()=>icon('vault',450,689,455,429,false),29,22)\n  for(let [x,y,s] of [[192,672,28],[260,524,21],[666,485,33],[712,778,22],[602,883,15]])spark(x,y,s,'#fffdf1')\n  label(special?'至少获得 1 件紫色或更高品质藏品':'随机获得 3 至 5 件藏品',450,1011,39,special?ink[2]:text)\n  label(special?'金色、红色藏品掉落概率提升':'有机会获得保险箱专属藏品',450,1082,32,muted)\n  button('开启保险箱',197,1191,506,134,pull)\n }else{\n  let a=opened.drops\n  label('获得 '+a.length+' 件藏品',450,397,39)\n  let top=a.length===4?2:3\n  a.forEach((i,j)=>{\n   let line=j<top?0:1,k=line?j-top:j,n=line?a.length-top:top\n   let x=450-n*242/2+k*242+8,y=(a.length===3?648:478)+line*310\n   if(j>=revealed){\n    slice('collection-frame',x,y,226,265,.97,'#efd5ac')\n    icon('safe',x+113,y+132,112,112);return\n   }\n   card(i,x,y,226,265)\n   if(revealed<a.length)actions.pop()\n   if(!opened.before[i]&&a.indexOf(i)===j)chip('新',x+188,y+31,60,'#bd4329',25)\n  })\n  if(revealed<a.length){\n   label('正在查看藏品…',450,1144,29,muted)\n   button('全部揭晓',197,1210,506,134,()=>{clearTimeout(timer);revealed=a.length;render()});return\n  }\n  label('已放入藏品屋',450,1144,29,muted)\n  button('查看收获',197,1210,506,134,showRewards)\n }\n}\nfunction render(){\n stopNav()\n actions=[];g.clearRect(0,0,900,1600)\n let i=state.id\n switch(state.screen){case 0:album();break;case 1:info(i);break;case 2:upgrade(i);break;case 3:rare(i);break;case 4:lucky();break;case 5:home();break;case 6:case 7:tabPreview();break}\n}\nfunction open(screen,i=state.id){\n if(preview && isTab(screen) && isTab(state.screen) && screen!==state.screen &&\n    typeof requestAnimationFrame==='function' && !globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches)\n   navFrom=navWeights?.slice()\n state.screen=screen;state.id=i;if(screen===4){state.q=-1;state.page=0}\n render()}\nfunction demo(s,mode='lucky'){\n clearTimeout(timer)\n type=mode==='safe'?'safe':'lucky'\n if(mode==='gold')dry={gold:19,red:19}\n if(mode==='red')dry={gold:10,red:49}\n opened=null;rows.forEach((o,i)=>o.count=stock[i])\n state={screen:s,id:[24,24,24,28,27][s],page:0,q:-1}\n if(s===5){\n  state.scene=mode;state.resume=mode==='resume'\n  if(mode==='max'||mode==='empty')rows.forEach(o=>o.count=mode==='max'?5:0)\n }\n if(s===2)rows[24].count=5\n if(s===3)rows[28].count=Math.max(1,rows[28].count)\n render()\n}\nfunction hit(x,y){\n let a=actions.find(o=>x>=o.x&&x<=o.x+o.w&&y>=o.y&&y<=o.y+o.h);if(a)a.run()\n}\nreturn {demo,hit,check:()=>({...state,dry,boxes,opened})}\n}".replace('/*HUD*/',hud)
let ctrl=Function('c','A','rows','spec','canvas','preview',deco+';'+paint+';return app(c,A,rows,spec,canvas,preview)')(createCanvasDummy(),A,rows,spec,createCanvas,false)
function createCanvasDummy(){return surface=createCanvas(900,1600)}
let pics=[],names=['藏品屋','藏品详情','藏品升级','珍贵藏品','幸运保险箱']
for(let [i,t] of names.entries()){
ctrl.demo(i)
let b=surface.toBuffer('image/png')
fs.writeFileSync(t+'.png',b)
pics.push({input:await sharp(b).resize(324,576).png().toBuffer(),left:i*336,top:0})
}
await sharp({create:{width:1668,height:576,channels:3,background:'#ffeace'}}).composite(pics).png().toFile('五屏对比.png')
let homes=[]
for(const [mode,file] of [['empty','主页-初始'],['current','主页-成长中'],['max','主页-满级夜景'],['resume','主页-继续订单']]){
 ctrl.demo(5,mode)
 let b=surface.toBuffer('image/png')
 fs.writeFileSync(file+'.png',b)
 if(mode!=='resume')homes.push({input:await sharp(b).resize(396,704).png().toBuffer(),left:homes.length*408,top:0})
}
await sharp({create:{width:1212,height:704,channels:3,background:'#ffebcc'}}).composite(homes).png().toFile('主页成长对比.png')
const duo=await Promise.all(['主页-成长中','藏品屋'].map(async (name,i)=>({input:await sharp(name+'.png').resize(504,896).toBuffer(),left:i*520,top:0})))
await sharp({create:{width:1024,height:896,channels:3,background:'#ffedd0'}}).composite(duo).png().toFile('主页与藏品屋.png')
const bars=[]
ctrl.demo(5)
for(const [j,x] of [153,405,603,801].entries()){
 ctrl.hit(x,1490)
 const crop=await sharp(surface.toBuffer('image/png')).extract({left:0,top:1380,width:900,height:220}).png().toBuffer()
 bars.push({input:crop,left:0,top:j*230})
}
await sharp({create:{width:900,height:910,channels:3,background:'#fff3ce'}}).composite(bars).png().toFile('底部导航四态.png')
ctrl.demo(5)
names.push('主页')
const page=`<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><title>巷口回收站 · 收藏系统</title>
<style>*{box-sizing:border-box}body{margin:0;display:flex;min-height:100dvh;justify-content:center;align-items:center;gap:40px;background:radial-gradient(ellipse at 44% 20%,#744931,#311c17);color:#fff2cb;font:16px/1.6 "Microsoft YaHei",sans-serif}main{display:flex;flex-direction:column;align-items:center}canvas{width:min(58vw,calc((100dvh - 28px)*.5625));display:block;box-shadow:0 8px 38px #24150ca1;border-radius:20px;cursor:pointer;touch-action:manipulation}aside{width:300px}section{display:flex;gap:6px}section button{font-size:14px;padding:9px}output{font-size:13px;color:#ffdf9f;display:block;margin:10px 0}hr{border:none;border-top:1px solid #ffffff40;margin:18px 0}h1{font-size:23px}button{cursor:pointer;padding:12px 16px;border:0;border-radius:14px;color:#74401a;background:#ffefc8;font:bold 16px sans-serif}button.on{background:#ffca49;box-shadow:inset 0 0 0 2px #ffedac}nav{display:grid;grid-template-columns:1fr 1fr;gap:9px}nav button:last-child{order:-1}p{font-size:14px;opacity:.88}small{color:#ffd58c}@media(max-width:760px){body{display:block}canvas{width:min(100vw,calc((100dvh - 212px)*.5625));border-radius:0}aside{display:flex;flex-direction:column;width:100%;padding:8px 4px}h1,p,small,hr{display:none}section,output{justify-content:center;text-align:center}section{margin-top:8px}nav{display:grid;grid-template-columns:repeat(3,1fr);gap:4px;justify-content:center}button{font-size:13px;padding:12px 5px;flex:1;max-width:102px;white-space:nowrap}}</style>
<main><canvas width="900" height="1600"></canvas></main><aside><small>巷口回收站　/　界面预览</small><h1>小屋与收藏</h1><nav></nav><hr><p>点击底部入口，当前项会放大，其他入口自动让位。任务和商店仅演示导航选中效果。试开保险箱后回到主页，查看木架变化。</p><section><button>普通箱</button><button>金色保底</button><button>红色保底</button></section><output></output><p>点击「幸运保险箱」模拟下一次 30 单奖励。刷新页面恢复样例库存与计数。</p></aside>
<script>
const rows=${JSON.stringify(rows)},spec=${JSON.stringify(spec)},data=${JSON.stringify(data)},A={};
${deco}
${paint}
const screenNames=${JSON.stringify(names)},c=document.querySelector("canvas"),nav=document.querySelector("nav");
Promise.all(Object.keys(data).map(async k=>{let im=new Image();im.src=data[k];await im.decode();A[k]=im})).then(()=>{
 let ctrl=app(c,A,rows,spec,(w,h)=>{let z=document.createElement('canvas');z.width=w;z.height=h;return z},true);
 function sync(){let {screen:s,dry,boxes}=ctrl.check();document.querySelector('output').textContent='试开 '+boxes+' 箱　未出金及以上 '+dry.gold+' / 20　未出红 '+dry.red+' / 50';[...nav.children].forEach((b,i)=>b.classList.toggle('on',s===i))}
 screenNames.forEach((n,i)=>{let b=document.createElement('button');b.textContent=n;b.onclick=()=>{ctrl.demo(i);sync()};nav.append(b)})
 document.querySelectorAll('section button').forEach((b,i)=>b.onclick=()=>{ctrl.demo(4,['safe','gold','red'][i]);sync()})
 c.onclick=e=>{let b=c.getBoundingClientRect();ctrl.hit((e.clientX-b.left)*900/b.width,(e.clientY-b.top)*1600/b.height);sync()};ctrl.demo(5);sync()
})
</script></html>`
new Function(page.split('<script>')[1].split('</script>')[0])
fs.writeFileSync('收藏系统交互预览.html',page)
let assert=require('assert')
ctrl.demo(4,'red');ctrl.hit(450,1261)
assert.equal(ctrl.check().dry.red,0)
assert.ok(ctrl.check().opened.drops.some(i=>rows[i].q===4))
fs.writeFileSync('红色保底示例.png',surface.toBuffer('image/png'))
ctrl.hit(450,1261);assert.equal(ctrl.check().screen,3);assert.equal(ctrl.check().boxes,1)
ctrl.hit(433,1431);assert.equal(ctrl.check().screen,1)
ctrl.demo(4,'gold');ctrl.hit(450,1261);assert.equal(ctrl.check().dry.gold,0)
assert.ok(ctrl.check().opened.drops.some(i=>rows[i].q>=3))
ctrl.demo(4,'safe');ctrl.hit(450,1261);assert.equal(ctrl.check().boxes,3)
ctrl.demo(2);ctrl.hit(407,1166);assert.equal(ctrl.check().screen,1)
ctrl.hit(781,263);assert.equal(ctrl.check().screen,0)
ctrl.demo(0);ctrl.hit(300,1298);assert.equal(ctrl.check().page,3);ctrl.hit(128,638);assert.equal(ctrl.check().id,27)
ctrl.demo(0)
for(let j=0;j<6;j++){ctrl.hit(115+126*j,450);assert.equal(ctrl.check().q,j-1)}
ctrl.demo(0)
for(let j=0;j<30;j++){let p=Math.floor(j/9);while(ctrl.check().page!==p)ctrl.hit(612,1298);ctrl.hit(193+(j%3)*251,620+Math.floor((j%9)/3)*249);assert.equal(ctrl.check().id,j);ctrl.hit(782,270);assert.equal(ctrl.check().page,p)}
console.log("PASS detail 30, six filters, upgrade, safe, lucky and pity")
for(const mode of ['empty','max','current','resume']){
 ctrl.demo(5,mode);ctrl.hit(450,210);assert.equal(ctrl.check().screen,5)
 for(const [pos,dest] of [[113,5],[338,6],[788,7],[563,0],[113,5],[563,0]]){
  ctrl.hit(pos,1510);assert.equal(ctrl.check().screen,dest)
 }
 ctrl.hit(724,310);assert.equal(ctrl.check().screen,0)
 ctrl.hit(160,364);assert.equal(ctrl.check().screen,0)
 ctrl.hit(77,91);assert.equal(ctrl.check().screen,5)
}
ctrl.demo(0);ctrl.hit(484,449);assert.equal(ctrl.check().q,2)
ctrl.hit(116,1450);ctrl.hit(587,1500);assert.equal(ctrl.check().q,2)
ctrl.demo(5,'resume');ctrl.hit(563,1450);ctrl.hit(610,1288);assert.equal(ctrl.check().page,1)
ctrl.hit(612,1372);assert.equal(ctrl.check().screen,0);assert.equal(ctrl.check().page,1)
ctrl.hit(113,1450);assert.equal(ctrl.check().resume,true);ctrl.hit(563,1450);assert.equal(ctrl.check().page,1)
ctrl.hit(338,1490);assert.equal(ctrl.check().screen,6);ctrl.hit(787,1550);assert.equal(ctrl.check().screen,7)
for(const [i,dest] of [5,6,0,7].entries()){
 for(const [j,result] of [5,6,0,7].entries()){
  const left=198*j+(j>i?108:0),width=i===j?306:198
  for(const xpos of [left+1,left+width/2,left+width-1]){
   ctrl.demo(dest);ctrl.hit(xpos,1480);assert.equal(ctrl.check().screen,result)
  }
 }
}
console.log('PASS 48 dynamic nav boundary and center checks')
console.log('PASS four tabs, resume state, preserved album filter and back')
let grid=createCanvas(1050,920),u=grid.getContext("2d")
for(let j=0;j<6;j++)for(let i=0;i<6;i++)u.drawImage(A['alley-paving'],i*180,j*180,180,180)
let crops=[['collection-panel',32,28,986,568],['collection-panel',78,89,371,216],['collection-frame',520,85,194,218],['collection-frame',747,85,194,218],['collection-meter',84,377,870,42],['collection-fill',89,383,559,31],['collection-action',151,637,741,139]]
for(let [n,x,y,w,h] of crops){
 let [l,b,r,t]=spec[n].borderLBRTop,im=A[n],a=[0,l,im.width-r,im.width],d=[0,t,im.height-b,im.height],p=[0,l,w-r,w],q=[0,t,h-b,h]
 for(let j=0;j<3;j++)for(let i=0;i<3;i++)u.drawImage(im,a[i],d[j],a[i+1]-a[i],d[j+1]-d[j],x+p[i],y+q[j],p[i+1]-p[i],q[j+1]-q[j])
}
fs.writeFileSync('九宫拉伸和平铺实测.png',grid.toBuffer('image/png'))

})().catch(e=>{console.error(e);process.exitCode=1})
