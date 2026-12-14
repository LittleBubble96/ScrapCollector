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
let paint="function app(c,A,rows,spec,canvas,preview){\nconst g=c.getContext('2d'), text='#6c351c',light='#fff8dc', muted='#955d32'\nconst tones=['#a9d979','#78c6fa','#c7a0f7','#ffcd5f','#ff8877'],ink=['#426521','#225d91','#78439c','#9a490c','#ac2927'],grades=['绿色','蓝色','紫色','金色','红色']\nlet state={screen:0,id:24,choice:27,page:0,q:-1},actions=[],chosen=false\nlet caches={}\nfunction rect(x,y,w,h,r,f,s,l=1){g.beginPath();g.roundRect(x,y,w,h,r);if(f){g.fillStyle=f;g.fill()}if(s){g.lineWidth=l;g.strokeStyle=s;g.stroke()}}\nfunction label(t,x,y,sz,col=text,font='Hei',align='center',max=890){\n g.fillStyle=col;g.font=(preview?(font==='Kai'?'bold '+sz+'px KaiTi,STKaiti,serif':'bold '+sz+'px \"Microsoft YaHei\",sans-serif'):sz+'px '+font);g.textAlign=align;g.textBaseline='middle';g.fillText(t,x,y,max)}\nfunction shade(fn,blur=13,dy=8,color='#73290e58'){g.save();g.shadowColor=color;g.shadowBlur=blur;g.shadowOffsetY=dy;fn();g.restore()}\nfunction icon(n,x,y,w,h,d=true,flip=false){\n let im=A[n],s=Math.min(w/im.width,h/im.height)\n g.save();g.translate(x,y);if(flip)g.scale(-1,1)\n let put=()=>g.drawImage(im,-im.width*s/2,-im.height*s/2,im.width*s,im.height*s);if(d)shade(put,10,7);else put();g.restore()\n}\nfunction slice(n,x,y,w,h,k=1,tint=''){\n let key=[n,w,h,k,tint].join('/'),u=caches[key]\n if(!u){\n u=canvas(w,h);let v=u.getContext('2d'),im=A[n],[l,b,r,t]=spec[n].borderLBRTop\n k=Math.min(k,(w-1)/(l+r),(h-1)/(t+b))\n let a=[0,l,im.width-r,im.width],d=[0,t,im.height-b,im.height],p=[0,Math.round(l*k),w-Math.round(r*k),w],q=[0,Math.round(t*k),h-Math.round(b*k),h]\n for(let j=0;j<3;j++)for(let i=0;i<3;i++)v.drawImage(im,a[i],d[j],a[i+1]-a[i],d[j+1]-d[j],p[i],q[j],p[i+1]-p[i],q[j+1]-q[j])\n if(tint){v.globalCompositeOperation='source-atop';let gr=v.createLinearGradient(0,0,0,h);gr.addColorStop(0,tint+'55');gr.addColorStop(1,tint+'cc');v.fillStyle=gr;v.fillRect(0,0,w,h);v.globalCompositeOperation='source-over'}\n caches[key]=u\n }\n g.drawImage(u,x,y)\n}\nfunction click(x,y,w,h,run){actions.push({x,y,w,h,run})}\nfunction star(x,y,r,fill=true){\n g.save();g.translate(x,y);g.beginPath();for(let i=0;i<10;i++){let a=i*Math.PI/5-Math.PI/2,s=i%2?r*.55:r;g.lineTo(Math.cos(a)*s,Math.sin(a)*s)}g.closePath()\n g.lineWidth=r*.15;g.lineJoin='round';g.strokeStyle=fill?'#c07413':'#ac7144';g.stroke();g.fillStyle=fill?'#ffcd26':'#dbb185';g.fill();g.restore()\n}\nfunction spark(x,y,s,color='#fff8ca'){\n g.save();g.translate(x,y);g.fillStyle=color;g.beginPath();g.moveTo(0,-s);g.quadraticCurveTo(1,-1,s*.72,0);g.quadraticCurveTo(1,1,0,s);g.quadraticCurveTo(-1,1,-s*.72,0);g.quadraticCurveTo(-1,-1,0,-s);g.closePath();g.fill();g.restore()\n}\nfunction bg(){\n for(let i=0;i<3;i++)for(let j=0;j<4;j++)g.drawImage(A['alley-paving'],i*450,j*450,450,450)\n rect(0,0,900,1600,0,'#ffe1a944');g.drawImage(A.sunlight,0,0,900,900)\n icon('flower-bottom-left',66,1463,170,300,false);icon('flower-bottom-right',843,1463,165,300,false)\n}\nfunction plaque(t,y,w=492){shade(()=>slice('order-bg',450-w/2,y,w,142,.98))\n label(t,450,y+69,58,'#602708','Kai','center',w-136)}\nfunction panel(x,y,w,h,k=1){shade(()=>slice('collection-panel',x,y,w,h,k),21,14)}\nfunction button(t,x,y,w,h,fn){shade(()=>slice('collection-action',x,y,w,h,1));label(t,x+w/2,y+h/2-7,Math.min(46,h*.38));if(fn)click(x,y,w,h,fn)}\nfunction back(fn){icon('btn-arrow',89,94,96,96,true,true);click(16,20,137,145,fn)}\nfunction close(fn){slice('prop-label-bg',745,224,93,91,.9);g.save();g.translate(788,265);g.strokeStyle='#a74322';g.lineWidth=11;g.lineCap='round';g.beginPath();g.moveTo(-14,-14);g.lineTo(14,14);g.moveTo(-14,14);g.lineTo(14,-14);g.stroke();g.restore();click(714,185,154,155,fn)}\nfunction meter(x,y,w,h,n,total){slice('collection-meter',x,y,w,h);if(n>0)slice('collection-fill',x+5,y+6,Math.max(h-10,Math.round((w-10)*n/total)),h-11)}\nfunction format(x){return x.toLocaleString('en-US')}\nfunction lv(i){let n=rows[i].count;return n<1?0:n<2?1:n<5?2:3}\nfunction stars(n,x,y,s=18){for(let j=0;j<3;j++)star(x+(j-1)*s*2.65,y,s,n>j)}\nfunction chip(t,x,y,w,color,font=25){rect(x-w/2,y-22,w,44,21,color);label(t,x,y,font,light)}\nfunction card(i,x,y,w,h,pick=false,sel=false){\n let o=rows[i],gray=!o.count&&!pick\n shade(()=>slice('collection-frame',x,y,w,h,.97,gray?'#d6b99c':tones[o.q]),5,4)\n if(sel)rect(x-3,y-3,w+6,h+6,30,null,'#ed8c12',8)\n if(sel)rect(x+3,y+3,w-6,h-6,26,null,'#fffcbe',5)\n if(gray){\n let im=A[o.id],m=canvas(im.width,im.height),q=m.getContext('2d');q.drawImage(im,0,0);q.globalCompositeOperation='source-in';q.fillStyle='#936c53';q.fillRect(0,0,m.width,m.height);A.sh=m;icon('sh',x+w/2,y+h*.36,w*.70,h*.5,false)\n label('?',x+w/2,y+h*.37,49,'#fff5ce')\n }else icon(o.id,x+w/2,y+h*.36,w*.73,h*.52)\n if(o.safe){icon('safe',x+28,y+29,48,49)}\n label(o.name,x+w/2,y+h*.715,29,gray?'#855d44':text,'Hei','center',w-18)\n if(pick)label(o.count?o.count+' / 5':'未获得',x+w/2,y+h*.87,25,ink[o.q])\n else if(gray)label('未获得',x+w/2,y+h*.864,23,'#8b5b3a')\n else stars(lv(i),x+w/2,y+h*.86,17)\n if(sel){g.beginPath();g.arc(x+w-24,y+23,26,0,7);g.fillStyle='#559931';g.fill();g.strokeStyle=light;g.lineWidth=4;g.stroke();g.beginPath();g.moveTo(x+w-37,y+23);g.lineTo(x+w-26,y+34);g.lineTo(x+w-10,y+11);g.lineWidth=7;g.stroke()}\n click(x,y,w,h,()=>{if(pick){state.choice=i;render()}else open(1,i)})\n}\nfunction tabs(y){\n let a=['全部',...grades]\n a.forEach((n,j)=>{let x=74+j*126,on=state.q===j-1\n if(on)slice('remain-bg',x,y,119,70,.65);else slice('prop-label-bg',x,y+1,121,71,.56)\n label(n,x+58,y+32,29,on?light:j===0?text:ink[j-1])\n click(x,y,123,74,()=>{state.q=j-1;state.page=0;render()})})\n}\nfunction pager(y,count){\n let p=state.page\n label((p+1)+' / '+count,450,y,34)\n if(count>1)for(let a of [-1,1]){\n let x=450+a*153;icon('btn-arrow',x,y,76,76,false,a<0)\n click(x-60,y-54,120,110,()=>{state.page=(p+a+count)%count;render()})\n }}\nfunction album(pick=false){\n bg();if(pick)back(()=>{state.q=-1;state.page=0;open(0)});if(state.screen===0||pick)plaque(pick?'自选藏品':'藏品屋',115,450)\n let list=rows.map((o,i)=>i).filter(i=>(state.q<0||rows[i].q===state.q)&&(!pick||lv(i)<3))\n panel(33,287,834,1244)\n if(!pick){\n let cnt=rows.filter(o=>o.count).length,s=rows.map((o,i)=>lv(i)).reduce((x,y)=>x+y,0)\n icon('book',132,343,144,144)\n label('已点亮  '+cnt+' / 30',239,350,36,text,'Hei','left')\n chip('繁荣度  '+s,707,356,195,'#975427',28)\n meter(240,395,552,36,cnt,30)\n }else{\n icon('safe',139,344,138,144)\n label('完成 30 单奖励',240,354,38,text,'Hei','left')\n label('任选 1 件，包含保险箱专属藏品',240,408,29,muted,'Hei','left')\n }\n tabs(467)\n if(pick)list.reverse();let limit=pick?6:9\n let sub=list.slice(state.page*limit,(state.page+1)*limit)\n sub.forEach((i,j)=>card(i,83+j%3*251,563+Math.floor(j/3)*(pick?265:274),232,pick?246:256,pick,pick&&i===state.choice))\n pager(pick?1134:1434,Math.max(1,Math.ceil(list.length/limit)))\n if(pick){\n if(!sub.includes(state.choice))state.choice=sub[0]??-1;let k=state.choice,o=rows[k]\n rect(84,1195,731,102,26,'#ecd19a')\n if(o){icon(o.id,147,1243,93,95);label(o.name,219,1246,32,text,'Hei','left')\n label(o.count===0?'首次点亮':lv(k)<[0,1,2,2,2,3][o.count+1]?'领取后升级':'进度 +1',778,1246,28,'#945017','Hei','right')}\n else label('请选择一件藏品',450,1246,32)\n if(o)button('确认领取',213,1332,474,125,claim)\n else label('选中后可领取',450,1388,30,muted)\n }}\nfunction glow(x,y,r,c1,c2){let grad=g.createRadialGradient(x,y,0,x,y,r);grad.addColorStop(0,c1);grad.addColorStop(1,c2);g.fillStyle=grad;g.fillRect(x-r,y-r,r*2,r*2)}\nfunction burst(x,y,r,color){\ng.save();g.translate(x,y)\nlet gr=g.createLinearGradient(0,0,0,-r);gr.addColorStop(0,color);gr.addColorStop(1,'#fff3bf00')\nfor(let i=0;i<18;i++){g.fillStyle=gr;g.beginPath();g.moveTo(0,0);g.lineTo(-r*.1,-r);g.lineTo(r*.1,-r);g.fill();g.rotate(Math.PI/9)}\ng.restore()\n}\nfunction stage(o,n,x,y,w,h){\ng.save();g.translate(x,y);let scale=Math.min(w/o.w,h/o.h);g.scale(scale,scale);g.translate(-o.x,-o.y);draw(g,A,o,n);g.restore()\n}\nfunction pips(y,now,o){\n for(let j=1;j<=3;j++){\n let x=137+(j-1)*216\n slice('collection-frame',x,y,191,186,.72,now===j?tones[o.q]:'#f6d9a7')\n stage(o,j,x+96,y+75,152,108)\n label(o.stage[j-1]+' 件',x+96,y+150,26,now===j?ink[o.q]:muted)\n }}\nfunction cover(){album();actions=[];rect(0,0,900,1600,0,'#321703b0')}\nfunction info(i){\n let o=rows[i],n=lv(i),goal=n===0?1:n===1?2:5\n cover();panel(65,242,770,1131);plaque('藏品详情',167,476);close(()=>open(0))\n glow(450,532,269,tones[o.q]+'bd',tones[o.q]+'00')\n burst(450,530,280,'#fffdf1cd')\n icon(o.id,450,517,334,311)\n for(let [x,y] of [[224,516],[283,399],[644,552],[603,434]])spark(x,y,23,'#fffdf1')\n chip(grades[o.q],219,714,106,ink[o.q],27)\n label(o.name,296,714,42,text,'Hei','left',417)\n label('单件估值  '+format(o.value),450,784,32,muted)\n rect(119,830,658,2,1,'#dfb577')\n label(n===0?'未点亮':n===3?'已满级':'等级 '+n,144,889,32,text,'Hei','left')\n stars(n,356,887,21)\n label(n===3?'已集齐 5 件':o.count+' / '+goal+' 件',749,889,32,muted,'Hei','right')\n meter(141,928,616,39,o.count,goal)\n pips(1005,n,o)\n icon(o.safe?'safe':'parcel',o.safe?287:196,1262,68,68)\n if(!o.safe)icon('safe',273,1262,67,67)\n label(o.safe?'保险箱专属':'快递箱、保险箱可得',o.safe?493:532,1261,32,muted)\n}\nfunction upgrade(i){\n let o=rows[i],n=Math.max(2,lv(i))\n cover();panel(58,343,784,936);burst(450,465,355,'#ffce4c77');plaque('藏品升级',264,480)\n label(o.name,450,501,49)\n label('已收集 '+o.stage[n-1]+' 件',450,575,32,muted)\n for(let j=0;j<2;j++){\n let x=257+j*383,m=n-1+j\n shade(()=>slice('collection-frame',x-139,648,278,293,1,j?tones[o.q]:'#efce99'))\n stage(o,m,x,764,241,184)\n stars(m,x,884,22)\n if(j){spark(x+98,669,26);spark(x-105,820,23)}\n }\n icon('btn-arrow',450,797,94,94)\n label(o.region+'装饰已更新',450,1010,33)\n button('查看藏品',224,1090,452,121,()=>open(1,i))\n}\nfunction rare(i){\n let o=rows[i];bg();rect(0,0,900,1600,0,'#271034ee')\n const red=o.q===4\n glow(450,713,685,red?'#ff842e':'#ffca4a','#6b134c00')\n burst(450,707,620,'#fff3a871')\n for(let j=1;j<45;j++){let a=j*2.4,r=220+((j*97)%240),x=450+Math.cos(a)*r,y=700+Math.sin(a)*r;if(y>350&&y<1050&&x>33&&x<867)spark(x,y,6+(j%4)*5.2)}\n label('获得珍藏',450,267,83,'#ffedb6','Kai');spark(219,264,24);spark(681,264,24)\n chip(red?'红色藏品':'金色藏品',450,380,210,red?'#b1372b':'#a76712',32)\n g.save();g.translate(450,930);g.scale(1,.18);glow(0,0,285,'#ffe2a5','#ffc88c00');g.restore()\n shade(()=>icon(o.id,450,685,454,449,false),36,16,'#65240580')\n label(o.name,450,1059,57,'#fff2cd')\n label('收藏估值  '+format(o.value),450,1152,39,'#ffe092')\n if(o.safe){icon('safe',330,1242,56,56);label('保险箱专属',500,1242,32,'#ffedd1')}\n button('收下藏品',215,1361,470,130,()=>open(1,i))\n}\nfunction claim(){\n let i=state.choice,o=rows[i];if(!o||o.count>=5||chosen)return\n chosen=true;let last=lv(i);o.count++\n state.page=Math.floor(i/9);state.q=-1;open(last===0&&o.q>=3?3:lv(i)>last&&last>0?2:1,i)\n}\nfunction render(){\n actions=[];g.clearRect(0,0,900,1600)\n let i=state.id\n switch(state.screen){case 0:album();break;case 1:info(i);break;case 2:upgrade(i);break;case 3:rare(i);break;case 4:album(true);break}\n}\nfunction open(screen,i=state.id){state.screen=screen;state.id=i;if(screen===4){state.q=-1;state.page=0}\n render()}\nlet defaults=rows.map(o=>o.count)\nfunction demo(s){\n chosen=false;rows.forEach((o,i)=>o.count=defaults[i])\n state={screen:s,id:[24,24,24,28,27][s],choice:27,page:0,q:-1}\n if(s===2)rows[24].count=5\n if(s===3)rows[28].count=1\n render()\n}\nfunction hit(x,y){\n let a=actions.find(o=>x>=o.x&&x<=o.x+o.w&&y>=o.y&&y<=o.y+o.h);if(a)a.run()\n}\nreturn {demo,hit,check:()=>({...state})}\n}"
let ctrl=Function('c','A','rows','spec','canvas','preview',deco+';'+paint+';return app(c,A,rows,spec,canvas,preview)')(createCanvasDummy(),A,rows,spec,createCanvas,false)
function createCanvasDummy(){return surface=createCanvas(900,1600)}
let pics=[],names=['藏品屋','藏品详情','藏品升级','珍贵藏品','自选藏品']
for(let [i,t] of names.entries()){
ctrl.demo(i)
let b=surface.toBuffer('image/png')
fs.writeFileSync(t+'.png',b)
pics.push({input:await sharp(b).resize(324,576).png().toBuffer(),left:i*336,top:0})
}
await sharp({create:{width:1668,height:576,channels:3,background:'#ffeace'}}).composite(pics).png().toFile('五屏对比.png')
const page=`<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"><title>巷口回收站 · 收藏系统</title>
<style>*{box-sizing:border-box}body{margin:0;display:flex;min-height:100dvh;justify-content:center;align-items:center;gap:40px;background:radial-gradient(ellipse at 44% 20%,#744931,#311c17);color:#fff2cb;font:16px/1.6 "Microsoft YaHei",sans-serif}main{display:flex;flex-direction:column;align-items:center}canvas{width:min(58vw,calc((100dvh - 28px)*.5625));display:block;box-shadow:0 8px 38px #24150ca1;border-radius:20px;cursor:pointer;touch-action:manipulation}aside{width:250px}h1{font-size:23px}button{cursor:pointer;padding:12px 16px;border:0;border-radius:14px;color:#74401a;background:#ffefc8;font:bold 16px sans-serif}button.on{background:#ffca49;box-shadow:inset 0 0 0 2px #ffedac}nav{display:grid;gap:9px}p{font-size:14px;opacity:.88}small{color:#ffd58c}@media(max-width:760px){body{display:block}canvas{width:min(100vw,calc((100dvh - 64px)*.5625));border-radius:0}aside{display:flex;flex-direction:column;width:100%;padding:8px 4px}h1,p,small{display:none}nav{display:flex;gap:4px;justify-content:center}button{font-size:13px;padding:12px 5px;flex:1;max-width:102px;white-space:nowrap}}</style>
<main><canvas width="900" height="1600"></canvas></main><aside><small>巷口回收站　/　界面预览</small><h1>收藏系统</h1><nav></nav><p>点击藏品可查看详情。切换上方场景时会重置演示数据。</p><p>试试进入自选藏品，领取留声机看升级，或领取祈福钟看首次获得效果。</p></aside>
<script>
const rows=${JSON.stringify(rows)},spec=${JSON.stringify(spec)},data=${JSON.stringify(data)},A={};
${deco}
${paint}
const screenNames=${JSON.stringify(names)},c=document.querySelector("canvas"),nav=document.querySelector("nav");
Promise.all(Object.keys(data).map(async k=>{let im=new Image();im.src=data[k];await im.decode();A[k]=im})).then(()=>{
 let ctrl=app(c,A,rows,spec,(w,h)=>{let z=document.createElement('canvas');z.width=w;z.height=h;return z},true);
 function sync(){let s=ctrl.check().screen;[...nav.children].forEach((b,i)=>b.classList.toggle('on',s===i))}
 screenNames.forEach((n,i)=>{let b=document.createElement('button');b.textContent=n;b.onclick=()=>{ctrl.demo(i);sync()};nav.append(b)})
 c.onclick=e=>{let b=c.getBoundingClientRect();ctrl.hit((e.clientX-b.left)*900/b.width,(e.clientY-b.top)*1600/b.height);sync()};ctrl.demo(0);sync()
})
</script></html>`
new Function(page.split('<script>')[1].split('</script>')[0])
fs.writeFileSync('收藏系统交互预览.html',page)
let assert=require('assert')
ctrl.demo(4);ctrl.hit(720,931);ctrl.hit(491,1389);assert.equal(ctrl.check().screen,2);assert.equal(rows[24].count,5)
ctrl.hit(407,1166);assert.equal(ctrl.check().screen,1)
ctrl.hit(781,263);assert.equal(ctrl.check().screen,0)
ctrl.demo(4);ctrl.hit(455,632);ctrl.hit(428,1395);assert.equal(ctrl.check().screen,3);assert.equal(rows[28].count,1)
ctrl.hit(433,1431);assert.equal(ctrl.check().screen,1)
ctrl.demo(0);ctrl.hit(300,1420);assert.equal(ctrl.check().page,3);ctrl.hit(128,700);assert.equal(ctrl.check().id,27)
ctrl.demo(0)
for(let j=0;j<6;j++){ctrl.hit(115+126*j,511);assert.equal(ctrl.check().q,j-1)}
ctrl.demo(0)
for(let j=0;j<30;j++){let p=Math.floor(j/9);while(ctrl.check().page!==p)ctrl.hit(612,1430);ctrl.hit(193+(j%3)*251,690+Math.floor((j%9)/3)*274);assert.equal(ctrl.check().id,j);ctrl.hit(782,270);assert.equal(ctrl.check().page,p)}
console.log("PASS detail 30, six filters, upgrade and rare selection")
let grid=createCanvas(1050,920),u=grid.getContext("2d")
for(let j=0;j<6;j++)for(let i=0;i<6;i++)u.drawImage(A['alley-paving'],i*180,j*180,180,180)
let crops=[['collection-panel',32,28,986,568],['collection-panel',78,89,371,216],['collection-frame',520,85,194,218],['collection-frame',747,85,194,218],['collection-meter',84,377,870,42],['collection-fill',89,383,559,31],['collection-action',151,637,741,139]]
for(let [n,x,y,w,h] of crops){
 let [l,b,r,t]=spec[n].borderLBRTop,im=A[n],a=[0,l,im.width-r,im.width],d=[0,t,im.height-b,im.height],p=[0,l,w-r,w],q=[0,t,h-b,h]
 for(let j=0;j<3;j++)for(let i=0;i<3;i++)u.drawImage(im,a[i],d[j],a[i+1]-a[i],d[j+1]-d[j],x+p[i],y+q[j],p[i+1]-p[i],q[j+1]-q[j])
}
fs.writeFileSync('九宫拉伸和平铺实测.png',grid.toBuffer('image/png'))

})().catch(e=>{console.error(e);process.exitCode=1})
