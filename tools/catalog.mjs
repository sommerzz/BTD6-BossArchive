import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const dir = process.argv[2] || '.cache';
fs.mkdirSync(dir,{recursive:true});
const read = name => fs.readFileSync(path.join(dir,name),'utf8');
const site='https://btd6data.com';
async function fetchText(url) {
  const resp=await fetch(url);
  if(!resp.ok) throw Error(url+' '+resp.status);
  return resp.text();
}
if(process.argv.includes('--download')) {
  const save=async (name,url)=>fs.writeFileSync(path.join(dir,name),await fetchText(url));
  const asset=(await fetchText(site+'/bosses')).match(/src="(\/assets\/index-[\w-]+\.js)"/)[1];
  await save('archive-site.js',site+asset);
  await save('history.json',site+'/api/history/boss?limit=50');
  for(let year=2021;year<=2025;year++)
    await save('events-'+year+'.html','https://www.bloonswiki.com/Event_history:Boss_Bloon_Event/'+year);
  const keys=JSON.parse(read('history.json')).body.flatMap(e=>['standard','elite'].map(d=>
    'k='+encodeURIComponent('/btd6/bosses/'+e.id+'/metadata/'+d)));
  for(let i=0;i<keys.length;i+=8)
    await save('metadata-'+i+'.txt',site+'/api/batch?'+keys.slice(i,i+8).join('&'));
}
// Read only the public historic table, never evaluate remote JavaScript.
const js=read('archive-site.js'), p=js.indexOf('2021-07-24');
const older=JSON.parse(js.slice(js.lastIndexOf('[[',p),js.indexOf(']]',p)+2).replaceAll('\x60','"'));
const current=JSON.parse(read('history.json')).body;
const meta={};
for(let i=0;i<2*current.length;i+=8) for(const line of read('metadata-'+i+'.txt').trim().split(/\r?\n/)){
  const {k,s,b}=JSON.parse(line);
  if(s!==200||!b?.body?.map) throw Error(k);
  meta[k]=b.body;
}
const rows=[],wiki=[];
const towers=meta[Object.keys(meta)[0]]._towers;
const towerNames=new Set(towers.map(t=>t.tower));
const flatten=html=>html.replace(/<style.*?<\/style>/gs,'').replace(/<br \/>/g,'|')
  .replace(/<[^>]*>/g,' ').replace(/\s+/g,' ').replace(/ *\| */g,'|').trim();
function wikiRules(html,boss){
  if(!html)return null;
  // The round set ID is in a link or tooltip and disappears when stripping HTML.
  const id=html.match(/title="(?:Stats:Bloons TD 6\/Roundsets\/)?([\w,]+)">Custom rounds</)?.[1];
  const [rules,list]=html.split('Allowed towers</div>');
  if(!list || !id)throw Error('Unrecognized wiki rules for '+boss);
  const roundSets=id===boss?undefined:id.split(',');
  return {main:flatten(rules).replace(/^Challenge rules /,''),allowed:flatten(list.split('</div>')[0]),roundSets};
}
for(let y=2021;y<=2025;y++){
  const items=read('events-'+y+'.html').split('<table class="wikitable">').slice(1);
  for(const item of items){
    const [header,normal,elite]=item.split('<table class=')[0].split(/<dt>(?:Normal|Elite) rules<\/dt>/);
    const plain=flatten(header);
    const time=Date.parse(item.match(/title="([^"]+ UTC)"/)?.[1]);
    const [,boss,score]=plain.match(/Boss Bloon (\w+) Scoring ?(.*?) Availability/);
    const scores=score.split('|').map(t=>t.split(' (')[0].replaceAll(' ','').replace('FastestTime','GameTime'));
    const name=boss.toLowerCase();
    wiki.push({time,boss:name,scores,normal:wikiRules(normal,name),elite:wikiRules(elite,name)});
  }
}
function parseRules(t){
  if(!t) return null;
  const {main,allowed,roundSets}=t;
  const parts=main.match(/^(.*?) \((\w+) — (.*?)\) Max monkeys: (\w+)\|Starting cash: \$([\d,]+)\|Lives: (\d+)(?: \/ (\d+))?\|Start round: (\d+)\|End round: (\d+)/);
  if(!parts||!allowed) throw Error('Incomplete wiki rules: '+main);
  const [,label,difficulty,mode,max,cash,lives,cap,first,last]=parts;
  const mult=name=>Number(main.match(new RegExp(name+' ([0-9.]+)%'))?.[1]??100)/100;
  const _bloonModifiers={speedMultiplier:mult('Bloon speed'),moabSpeedMultiplier:mult('MOAB speed'),
    bossSpeedMultiplier:mult('Boss speed'),regrowRateMultiplier:mult('Regrow rate'),
    healthMultipliers:{bloons:mult('Ceramic health'),moabs:mult('MOAB health'),boss:mult('Boss health')},
    allCamo:main.includes('All Camo'),allRegen:main.includes('All Regrow')};
  const rules=new Map();
  for(const line of allowed.split('|').filter(Boolean)){
    const parsed=line.match(/^([A-Za-z ]+?)(?: ([0-5]-[0-5]-[0-5]))?(?: max (\d+))?$/);
    if(!parsed)throw Error(label+': invalid tower rule '+line);
    const [,name,paths,limit]=parsed;
    const tower=name==='Any Hero'?'ChosenPrimaryHero':name.replaceAll(' ','');
    if(!towerNames.has(tower)||rules.has(tower))throw Error(label+': unexpected tower '+line);
    rules.set(tower,{limit,tiers:paths?.split('-').map(Number)});
  }
  const _towers=towers.map(({tower,isHero})=>{
    const match=rules.get(tower);
    const {limit,tiers}=match??{};
    const entry={tower,isHero,max:!match?0:limit?+limit:tower==='ChosenPrimaryHero'?99:-1};
    // Wiki zero means no cap. BTD6 stores the number of tiers blocked from the top.
    tiers?.forEach((cap,i)=>{if(cap)entry['path'+(i+1)+'NumBlockedTiers']=5-cap;});
    return entry;
  });
  if(!_towers.some(t=>t.max&&!t.isHero))throw Error(label);
  // Match the special 99 marker on the first allowed hero in Open Data.
  let firstHero=true;
  for (const t of _towers) if (t.isHero && t.max) {
    t.max=firstHero?99:1;
    firstHero=false;
  }
  return {difficulty,mode:({'Double HP MOABs':'DoubleMoabHealth','CHIMPS':'Clicks'})[mode]??mode.replaceAll(' ',''),
    roundSets,startingCash:Number(cash.replaceAll(',','')),lives:+lives,maxLives:cap?+cap:mode==='CHIMPS'||main.includes('No lives lost')?+lives:5000,
    maxTowers:max==='Default'?9999:+max,maxParagons:+(main.match(/Paragon limit (\d+)/)?.[1]??9999),
    startRound:+first,endRound:+last,disableMK:main.includes('Monkey Knowledge disabled'),disableSelling:main.includes('Selling disabled'),
    removeableCostMultiplier:main.includes('Removable cost rate Free')?0:main.includes('Removable cost rate Disabled')?-1:mult('Removable cost rate'),
    abilityCooldownReductionMultiplier:mult('Ability cooldown rate'),_bloonModifiers,_towers};
}
for(const e of current){
  if(e.end>Date.now()) continue;
  const get=d=>meta['/btd6/bosses/'+e.id+'/metadata/'+d];
  const normal=get('standard'), elite=get('elite');
  if(normal.map!==elite.map)throw Error(e.id);
  rows.push({id:e.id,boss:e.bossType,n:+e.name.match(/\d+$/)[0],map:normal.map,start:e.start,end:e.end,
    count:e.totalScores_standard+e.totalScores_elite,ns:e.normalScoringType,es:e.eliteScoringType,source:'Open Data',normal,elite});
}
for(const [boss,n,map,start,end,tag] of older){
  if(rows.some(x=>x.boss===boss&&x.n===n&&n))continue;
  const w=tag==='restarted'?null:wiki.find(x=>x.boss===boss&&Math.abs(x.time-Date.parse(start))<12*3600000);
  const normal=parseRules(w?.normal),elite=parseRules(w?.elite);
  const mapId=map||(boss==='phayze'&&n===28?'Streambed':null);
  if(!mapId)throw Error('Missing map for '+start);
  rows.push({id:boss+'-'+start.slice(0,10)+(tag?'-'+tag:''),boss,n,map:mapId,start:Date.parse(start),end:Date.parse(end),
    dayOnly:!start.includes('T'),tag,ns:w?.scores[0],es:w?.scores[1]??w?.scores[0],source:normal&&elite?'Wiki':'Map only',normal,elite});
}
// Give both difficulties the same event metadata regardless of the source.
for(const event of rows){
  for(const rules of [event.normal,event.elite]){
    if(!rules)continue;
    rules.map??=event.map;
    if(rules.map!==event.map)throw Error('Map mismatch for '+event.id);
    rules.roundSets??=['default',event.boss];
    if(!rules.roundSets.includes('default'))rules.roundSets.unshift('default');
    for(const flag of ['disableDoubleCash','disableInstas','disablePowers','noContinues'])
      rules[flag]??=false;
  }
}
rows.sort((a,b)=>b.start-a.start);
const out=fileURLToPath(new URL('../archive.json',import.meta.url));
fs.writeFileSync(out,rows.map(x=>JSON.stringify(x,(k,v)=>k.endsWith('URL')||k==='creator'||k==='gameVersion'||k==='createdAt'||k==='plays'||k==='wins'||k==='losses'||k==='restarts'||k==='upvotes'||k.endsWith('Unique')||k==='_powers'||k==='leastCashUsed'||k==='leastTiersUsed'||k==='name'||(k.endsWith('BlockedTiers')&&!v)?undefined:v)).join(',\n').replace(/^/,'[')+']\n');
console.log(rows.length,rows.filter(x=>x.source==='Open Data').length,rows.filter(x=>x.source==='Wiki').length);
console.log('No rules before 2026:',rows.filter(x=>x.start<Date.UTC(2026,0,1)&&x.source==='Map only').map(x=>x.id));

