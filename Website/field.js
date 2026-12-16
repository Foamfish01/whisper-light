'use strict';
// Uses the same three journeys and the same score as the prologue in valley.js.
(()=>{
const theater=$('#theater'), film=$('#theater video');
const chapters=[[0,'初入山谷'],[22.6,'灯矢'],[39.73,'舆图'],[47.18,'采集制灯'],[61.03,'远行'],[96.43,'余烬'],[117.98,'野塔'],[125.43,'烬天']];
function stamp(t){return [Math.floor(Math.round(t)/60),Math.round(t)%60].map(n=>String(n).padStart(2,'0')).join(':')}
let resume=false,seekTo=0;
function playAt(t){
  if(!theater.open){
    resume=!score.paused;
    score.pause(); theater.showModal(); animate();
  }
  seekTo=t;
  if(!film.src || film.error){
    $('#filmError').hidden=true;
    film.src='media/patrol-flight.mp4';
  }
  if(film.readyState>=1)film.currentTime=t;
  film.play().catch(()=>{}); // Native controls remain usable if autoplay is denied.
}
film.onloadedmetadata=()=>{film.currentTime=seekTo};
film.onerror=()=>{$('#filmError').hidden=false};
theater.addEventListener('close',()=>{film.pause();if(resume)soundOn();resume=false;if(location.hash==='#film')history.replaceState(null,'',location.pathname+location.search)});
$('#feature').onclick=()=>playAt(0);
const cues=chapters.map(([t,name])=>{
  const b=document.createElement('button');
  b.innerHTML='<small>'+stamp(t)+'</small>'+name;
  b.onclick=()=>playAt(t);$('#reels').append(b);return b;
});
film.ontimeupdate=()=>{
  const i=chapters.findLastIndex(([t])=>t<=film.currentTime+.018);
  cues.forEach((b,j)=>b.setAttribute('aria-pressed',String(j===i)));
};
// LastLightPlayer.Exploration and LastLightDrift. Loot is wood, stone, glow.
const patrol=[
 ['赤翎巡林者','赤羽掠过木梯时，先横移让开。它折返时会沿途留下一道焰痕。',[6,2,4],61.04,62.99],
 ['回廊风主','第一道风环掠过后还会回卷。等风环折返，再向回廊中央靠近。',[2,6,5],80.69,82.99],
 ['负灯岩翁','岩拳会接连落下。避过第一拳，给自己留出再退一步的空地。',[5,2,4],73.37,75.3],
 ['寒钟司祭','霜圈会追着脚步再落一次。第二次落霜后，停步蓄光反击。',[2,5,5],89.14,91.04],
 ['金锁门卫','看准门卫抬臂蓄力的瞬间，用灯矢破甲。',[2,6,4],104.14,106.06],
 ['青穹翼王','跃过迎面扩散的风环，落地后立刻侧移，避开接下来的落雷。',[3,4,6],110.31,112.24]
];
const labels=['木料','石料','辉光'];
const amounts=x=>x.map((n,i)=>labels[i]+' '+n).join('　');
const list=[],names=['归途有灯','雾里听钟','青火守夜'];
function page(group,name,img,loc,note,more,t,link,label){
  list.push({group,name,img,loc,note,more,t,link,label});
}
patrol.forEach(([enemy,hint,drop,start,attack],i)=>{
  const j=Math.floor(i/2),[place,instruction]=journeys[j].places[i%2], loot=amounts(drop)+([1,5].includes(i)?'　另有篝火':'');
  page(0,enemy,'warden-'+i,'据点守卫　/　'+place,hint,'宝箱　'+loot,attack,place,'前往'+place);
  page(1,place,'patrol-'+i,'远行委托　/　'+names[j],instruction,'宝箱　'+loot,start,enemy,'查看'+enemy);
});
page(0,'火凤凰 · 烬天','warden-6','终章　/　初始塔西北坡','领完十五份委托报酬，烬天现身。避开俯冲，趁它露出胸口的光核时打出满蓄灯矢。','生命 1380　·　露心时满蓄伤害 × 2.55',125.44,'野外瞭望塔','查看电台所在的塔屋');
[['噬露灵','它会浮在半空吸取光能。趁它蓄势时，用蓄光灯矢打断。',96.44],['烬羽雏凤','双翼收拢后会沿直线俯冲。向侧面闪开，再转身瞄准。',99.9],['苔岩小傀','岩块在身前合拢时，退到地面岩圈外，等它砸下再反击。',97.6],['霜晶小傀','冰霜从脚下向外扩散。看准霜环边缘，及时避开。',98.76]].forEach(([name,hint,t],i)=>
  page(0,name,'warden-'+(7+i),'余烬　/　已驱雾的林地',hint,'净地偶遇　·　击败可得辉光',t,'辉光','查看辉光用途'));
page(1,'野外瞭望塔','haven','旅途据点　/　山谷各处','进塔休整，存好物资。电台能领取委托报酬，床边的工坊可以制作灯具。','野外共六座　·　长途补给',118,'工坊','计算制灯材料');
page(2,'辉光','cache','据点宝箱　/　净地余烬','开箱、领取委托报酬或击败余烬都能得到辉光。三处住屋的家书，首次读也各得一份。','制灯、提升属性、补缀灯芯和购买图页',27.7,'工坊','计算制灯材料');
page(2,'木料','wood','采集　/　林地','用斧头采集木料。野外补给箱也有储备，鹿角树屋的箱子里就有六份。','制作挂灯只需木料和辉光各一份。',47.18,'工坊','计算制灯材料');
page(2,'石料','rock','采集　/　矿石','用锤子开采石料。去落星回廊或守夜石门，各可从箱里带回六份。','修桥、重燃驿火或建造石灯塔',48.93,'工坊','计算制灯材料');
const find=$('#findPage'),book=$('#codex'),leaves=$('#leaves'),tabs=all('[data-type]');
let pool=[],category=0,current=0;
function draw(n,scroll=true){
  current=(n+pool.length)%pool.length;
  const x=pool[current],pic=$('#subject');
  pic.alt=x.name;pic.src='media/'+x.img+'.webp'+(x.img.startsWith('patrol-')?'?v=night':'');
  $('#origin').textContent=x.loc;$('#species').textContent=x.name;
  $('#tale').textContent=x.note;$('#yield').textContent=x.more;
  $('#pair span').textContent=x.label;
  $('#sceneJump span').textContent='实拍　'+stamp(x.t);
  $('#sceneJump').onclick=()=>playAt(x.t);
  $('#pair').onclick=()=>x.link==='工坊'?browse(3):openPage(x.link);
  [...leaves.children].forEach((b,i)=>b.setAttribute('aria-pressed',String(i===current)));
  const b=leaves.children[current];
  leaves.scrollTo({left:b.offsetLeft-(leaves.clientWidth-b.offsetWidth)/2,behavior:scroll&&!reduce.matches?'smooth':'instant'});
  if(scroll&&!reduce.matches)pic.animate([{opacity:.38,transform:'scale(1.026)'},{opacity:1,transform:'none'}],{duration:410});
}
function browse(type,target='',query=''){
  category=type;
  if(!query)find.value='';
  const data=type===3;
  tabs.forEach((b,i)=>b.setAttribute('aria-pressed',String(!query&&i===type)));
  $('#ledger').hidden=!data;
  pool=list.filter(x=>query?[x.name,x.loc,x.note,x.more,x.link].join(' ').includes(query):x.group===type);
  if(query)pool.sort((a,b)=>Number(b.name===query)-Number(a.name===query)||Number(b.name.includes(query))-Number(a.name.includes(query)));
  $('#leafView').hidden=data||!pool.length;$('#noLeaf').hidden=data||!!pool.length;
  if(data||!pool.length)return;
  leaves.replaceChildren(...pool.map((x,i)=>{
    const b=document.createElement('button');
    b.innerHTML='<img loading="lazy" width="256" height="144" src="media/t-'+x.img+'.webp" alt=""><span>'+x.name+'</span>';
    b.onclick=()=>draw(i);return b;
  }));
  $('#backPage').disabled=$('#nextPage').disabled=pool.length===1;
  draw(Math.max(0,pool.findIndex(x=>x.name===target)),false);
}
function openPage(name){const page=list.find(x=>x.name===name);browse(page.group,name)}
find.oninput=()=>browse(category===3&&find.value.trim()?0:category,'',find.value.trim());
$('#noLeaf button').onclick=()=>{browse(category);find.focus()};
tabs.forEach((b,i)=>b.onclick=()=>browse(i));
$('#backPage').onclick=()=>draw(current-1);
$('#nextPage').onclick=()=>draw(current+1);
swipe($('.illum'),dir=>draw(current+dir));
leaves.onkeydown=e=>{
  if(!['ArrowLeft','ArrowRight'].includes(e.key))return;
  e.preventDefault();draw(current+(e.key==='ArrowRight'?1:-1));
  leaves.children[current].focus({preventScroll:true});
};
$('#visitBook').onclick=()=>{openPage(patrol[siteIndex][0]);book.scrollIntoView()};
$('#seeFight').onclick=()=>playAt(patrol[siteIndex][3]);
browse(0);

// Counts are drawn from LastLightPlayer.BuildLights. The rows are per lamp.
const recipes=[['篝火',2,1,1,11],['挂灯',1,0,1,8],['石灯塔',3,5,2,25]];
const qty=recipes.map(([name,w,s,g,r])=>{
 const row=document.createElement('div');
 row.innerHTML='<div>'+name+' <small>驱雾半径 '+r+' 米</small><p>'+amounts([w,s,g])+'</p></div><button aria-label="减少'+name+'">−</button><input type="number" min="0" max="99" value="0" inputmode="numeric" aria-label="'+name+'数量"><button aria-label="增加'+name+'">＋</button>';
 $('#recipes').append(row);
 const i=row.querySelector('input');
 row.querySelectorAll('button').forEach((b,j)=>b.onclick=()=>{i.value=Number(i.value)+(j?1:-1);calculate()});
 i.oninput=calculate;i.onchange=()=>{if(!i.value)i.value=0;calculate()};
 return i;
});
function calculate(){
 const counts=qty.map(i=>{
  const v=Math.min(99,Math.max(0,Math.floor(Number(i.value)||0)));
  if(i.value!=='')i.value=v;
  i.previousElementSibling.disabled=v===0;i.nextElementSibling.disabled=v===99;return v;
 });
 $('#cost').textContent=amounts(labels.map((_,j)=>recipes.reduce((sum,r,k)=>sum+r[j+1]*counts[k],0)));
}
$('#zero').onclick=()=>{qty.forEach(i=>i.value=0);calculate()};
calculate();
const tables=[
 [['地点',...labels],patrol.map((p,i)=>[journeys[Math.floor(i/2)].places[i%2][0],...p[2]]),'点地点查看图鉴。落星回廊和苍晶塔还各有一份篝火。'],
 [['灯火','每秒恢复','补满 100 点'],[['随身提灯',1.5],['冷光灯',3],['暖灯、挂灯',6],['篝火',8],['点亮的古塔',16]].map(([n,r])=>[n,r+' 点',+(100/r).toFixed(2)+' 秒']),'按基础回能估算，未计施法后约 1.5 秒的等待。多盏灯重叠时取最快的一盏。'],
 [['图页','辉光','或木料','或石料'],[1,2,3,4,5,6].map(n=>['第 '+n+' 页',n,n*2,n*2]),'三种支付方式任选一种。优先绘制当前位置，净地免费显现，第六页解锁全图。'],
 [['等级','本级辉光','累计辉光'],[2,3,4,6,8].map((v,i,a)=>[i+1,v,a.slice(0,i+1).reduce((s,x)=>s+x)]),'生命、光能、耐力各自升级。满级分别为 200 点、200 点、12 秒。']
];
const sheet=$('#sheet');
function renderTable(column=0,dir=-1){
 const i=sheet.selectedIndex,[cols,rows,note]=tables[i];
 $('#tableTitle').textContent=sheet.options[i].textContent;
 $('#ledger thead').innerHTML='<tr>'+cols.map((c,j)=>'<th scope="col"'+(j&&j===column?' aria-sort="'+(dir===1?'ascending':'descending')+'"':'')+'>'+(j?'<button>'+c+' <span aria-hidden="true">'+(column===j?(dir===1?'↑':'↓'):'↕')+'</span></button>':c)+'</th>').join('')+'</tr>';
 all('#ledger th button').forEach((b,k)=>b.onclick=()=>{
   renderTable(k+1,column===k+1?-dir:-1);
   all('#ledger th button')[k].focus({preventScroll:true});
 });
 const sorted=column?[...rows].sort((a,b)=>dir*(parseFloat(a[column])-parseFloat(b[column]))):rows;
 $('#ledger tbody').innerHTML=sorted.map(row=>'<tr>'+row.map((x,j)=>'<td>'+(!i&&!j?'<button>'+x+'</button>':x)+'</td>').join('')+'</tr>').join('');
 all('#ledger td button').forEach(b=>b.onclick=()=>openPage(b.textContent));
 $('#remarks').textContent=note;
}
sheet.onchange=()=>renderTable();renderTable();
if(location.hash==='#film')playAt(0);
})();