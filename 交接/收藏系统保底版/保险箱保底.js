function createLoot(items, random = Math.random) {
  // 绿、蓝、紫、金、红。仅调整第一件的品质，结算时检查整箱最高品质。
  const rates = { parcel:[55,30,12,2.5,.5], safe:[35,35,21,7,2], lucky:[25,32,28,11,4] }
  const pools = {}
  for (const type of Object.keys(rates)) {
    pools[type] = rates[type].map((_,q)=>items.map((o,i)=>i)
      .filter(i=>items[i].q===q && (type!=='parcel'||!items[i].safe)))
    if(pools[type].some(p=>!p.length)) throw Error('存在空的品质池')
  }
  function milestone(wins) {
    if(!Number.isInteger(wins)||wins<1)return null
    return ({5:100,10:'parcel',15:200,20:'safe',25:300,30:'lucky'})[(wins-1)%30+1]??null
  }
  function odds(type, dry) {
    if(!Object.hasOwn(rates,type))throw Error('无效箱型')
    let [green,blue,purple,gold,red]=rates[type]
    if(type==='parcel')return rates[type].slice()
    const r = dry.red>=49 ? 100 : red+Math.max(0,dry.red-29)
    const g = Math.min(100-r,dry.gold>=19 ? 100 : gold+2*Math.max(0,dry.gold-9))
    const k = (100-r-g)/(green+blue+purple)
    return [green*k,blue*k,purple*k,g,r]
  }
  function roll(weights) {
    let x=random()*100
    for(let q=4;q>0;q--)if((x-=weights[q])<0)return q
    return 0
  }
  function open(type, dry, counts) {
    const first=odds(type,dry)
    const n=(type==='parcel'?1:3)+Math.floor(random()*3)
    const grades=Array.from({length:n},(_,i)=>roll(i===0?first:rates[type]))
    if(type==='lucky' && Math.max(...grades)<2)grades[n-1]=2
    const best=Math.max(...grades)
    const next=type==='parcel'?{...dry}:{
      gold:best>=3?0:dry.gold+1, red:best===4?0:dry.red+1
    }
    const drops=grades.map(q=>{
      const pool=pools[type][q]
      let sum=0
      for(const i of pool)sum+=counts[i]>=5?1:2
      let ticket=random()*sum
      for(const i of pool)if((ticket-=counts[i]>=5?1:2)<0)return i
      throw Error('抽样超出范围')
    })
    const stock=counts.slice()
    for(const i of drops)stock[i]=Math.min(5,stock[i]+1)
    return {dry:next,drops,stock}
  }
  return {milestone,odds,open}
}
if(typeof module!=='undefined')module.exports=createLoot
