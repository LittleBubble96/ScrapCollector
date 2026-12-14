const assert=require('node:assert/strict')
const createLoot=require('./保险箱保底.js')
const items=require('./品质池.json')
const zero={gold:0,red:0}, stock=items.map(()=>0)
const fake=(v)=>createLoot(items,()=>v)
let loot=fake(.99999)
assert.deepEqual([0,5,10,15,20,25,30,31,60].map(loot.milestone),[null,100,'parcel',200,'safe',300,'lucky',null,'lucky'])
assert.equal(loot.odds('safe',{gold:9,red:29})[3],7)
assert.deepEqual(loot.odds('safe',{gold:10,red:30}).slice(3),[9,3])
assert.deepEqual(loot.odds('lucky',{gold:10,red:30}).slice(3),[13,5])
let dry=zero
for(let i=1;i<=50;i++){
  let result=loot.open(i%2?'safe':'lucky',dry,stock)
  let q=Math.max(...result.drops.map(j=>items[j].q))
  assert.equal(q,i===50?4:i%20===0?3:i%2?0:2)
  dry=result.dry
  assert.equal(dry.red,i%50)
  assert.equal(dry.gold,i===50?0:i%20)
  let parcel=fake(0).open('parcel',dry,stock)
  assert.deepEqual(parcel.dry,dry)
  assert.ok(parcel.drops.every(i=>!items[i].safe))
}
assert.deepEqual(loot.open('safe',{gold:19,red:49},stock).dry,zero)
assert.deepEqual(fake(.03).open('safe',{gold:5,red:23},stock).dry,{gold:0,red:24})
assert.deepEqual(fake(.01).open('safe',{gold:19,red:19},stock).dry,zero)
let seq=[0,.99,.99,0]
assert.deepEqual(createLoot(items,()=>seq.shift()??0).open('safe',{gold:4,red:15},stock).dry,zero)
assert.ok(fake(0).open('lucky',zero,stock).drops.every(i=>items[i].safe))
let partial=stock.slice(); partial[0]=5
assert.equal(fake(.06).open('parcel',zero,partial).stock[0],5)
assert.equal(createLoot(items,(()=>{let seq=[0,.99,.06];return ()=>seq.shift()})()).open('parcel',zero,partial).drops[0],1)
assert.ok(stock.every(v=>v===0))
console.log('通过奖励周期、整箱计数、双保底、红色优先、跨箱累计、快递箱隔离、满级降权及专属池检查')
let seed=20261213
function random(){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296}
const trials=5000
function simulate(pity){
 let pool=createLoot(items,random),lit=[],full=[],red=[],gold=[]
 for(let p=0;p<trials;p++){
   let bag=stock,dry=zero,all=false,firstGold=false,firstRed=false
   function draw(type){
     let out=pool.open(type,pity?dry:zero,bag)
     bag=out.stock; dry=out.dry
     if(!firstGold&&out.drops.some(i=>items[i].q>=3)){firstGold=true;gold.push(w)}
     if(!firstRed&&out.drops.some(i=>items[i].q===4)){firstRed=true;red.push(w)}
   }
   for(var w=1;w<=20000;w++){
     let t=random(),d=t<.2?0:t<.6?1:t<.9?2:3
     if(random()<[.25,.40,.55,.70][d])draw('parcel')
     if(random()<[.05,.10,.20,.35][d])draw('safe')
     let bonus=pool.milestone(w)
     if(typeof bonus==='string')draw(bonus)
     if(!all&&bag.every(n=>n)){lit.push(w);all=true}
     if(all&&bag.every(n=>n>=5)){full.push(w);break}
   }
 }
 function pct(a){assert.equal(a.length,trials);a.sort((x,y)=>x-y);return [.5,.9,.99].map(p=>a[Math.ceil(p*trials)-1])}
 return {首次金或红:pct(gold),首次红:pct(red),集齐:pct(lit),满级:pct(full)}
}
console.log({trials,百分位:[50,90,99],同奖励无递增和强保底:simulate(false),有保底:simulate(true)})
