'use strict';
const $ = s => document.querySelector(s);
const all = s => [...document.querySelectorAll(s)];
const reduce = matchMedia('(prefers-reduced-motion: reduce)');
const github = 'https://github.com/Foamfish01/whisper-light';
const menu = $('.mobile');
const header = $('header');
const navLinks = all('nav a');
const sections = navLinks.map(a => $(a.hash));

function setMenu(open) {
  header.classList.toggle('open',open);
  menu.setAttribute('aria-expanded',String(open));
}
menu.onclick = () => setMenu(!header.classList.contains('open'));
document.addEventListener('click', e => { if (!menu.contains(e.target)) setMenu(false); });
document.addEventListener('keydown', e => { if (e.key === 'Escape') setMenu(false); });
let previous = -1;
function markPosition() {
  header.classList.toggle('scrolled',scrollY>30);
  let index = sections.findLastIndex(s=>s.getBoundingClientRect().top<innerHeight*.4);
  if (innerHeight+scrollY>=document.documentElement.scrollHeight-4) index=sections.length-1;
  if (index!==previous) {
    navLinks.forEach((link,i)=>i===index?link.setAttribute('aria-current','location'):link.removeAttribute('aria-current'));
    previous=index;
  }
}
addEventListener('scroll',markPosition,{passive:true});
addEventListener('resize',markPosition);
markPosition();

// Window light stays on the painted watchtower as the crop changes.
const hero=$('.hero'), canvas=$('#flies'), scene=$('.scene');
const ctx=canvas.getContext('2d');
let w,h,frame=0,visible=true,lastDraw=0;
const sparks=Array.from({length:62},(_,i)=>({
 x:Math.random(), y:i%4? .52+Math.random()*.47 : .025+Math.random()*.29,
 speed:.10+Math.random()*.32, phase:Math.random()*Math.PI*2, size:.55+Math.random()*1.8
}));
let hand={x:0,y:0,a:0};
function fit() {
  w=canvas.clientWidth;h=canvas.clientHeight;
  const dpi=Math.min(devicePixelRatio,1.65);
  canvas.width=w*dpi; canvas.height=h*dpi;
  ctx.setTransform(dpi,0,0,dpi,0,0);
  const wide=scene.clientWidth,tall=scene.clientHeight;
  const scale=Math.max(wide/1672,tall/941);
  const crop=getComputedStyle($('.vista')).objectPosition.split(' ').map(parseFloat);
  scene.style.setProperty('--x', (scale*1220+(wide-1672*scale)*crop[0]/100)+'px');
  scene.style.setProperty('--y', (scale*340+(tall-941*scale)*crop[1]/100)+'px');
  markPosition();
}
new ResizeObserver(fit).observe(hero);
function paint(time) {
  frame=requestAnimationFrame(paint);
  if (time-lastDraw<32) return;
  lastDraw=time;
  const t=time*.001;
  ctx.clearRect(0,0,w,h);
  ctx.globalCompositeOperation='lighter';
  if(hand.a>.015) {
    const halo=ctx.createRadialGradient(hand.x,hand.y,0,hand.x,hand.y,126);
    halo.addColorStop(0,'rgba(255,196,86,'+hand.a*.12+')');
    halo.addColorStop(1,'rgba(246,164,50,0)');
    ctx.fillStyle=halo;ctx.fillRect(hand.x-126,hand.y-126,252,252);
    hand.a*=.96;
  }
  ctx.shadowColor='#ffc34b';
  for(const p of sparks) {
    const u=t*p.speed+p.phase;
    const x=p.x*w+28*Math.sin(u)+8*Math.sin(u*2.6);
    const y=p.y*h+19*Math.cos(u*1.15)+6*Math.sin(u*3.2);
    const a=(.5+.5*Math.cos(u*3.3))*.8;
    if(a<.04) continue;
    const star=p.y<.36;
    if(!star && x<w*.47 && y<h*.72) continue;
    ctx.globalAlpha=a;
    ctx.fillStyle=star?'#fff2cc':'#ffcd53';ctx.shadowBlur=star?5:10;
    ctx.beginPath();ctx.arc(x,y,p.size*(star ? .57 : 1),0,Math.PI*2);ctx.fill();
    if(star && a>.66) {
      ctx.fillRect(x-.4,y-4,.8,8);ctx.fillRect(x-4,y-.4,8,.8);
    }
  }
  ctx.shadowBlur=0;ctx.globalAlpha=1;
}
hero.addEventListener('pointermove',e=>{
  const rect=hero.getBoundingClientRect();
  hand={x:e.clientX-rect.left,y:e.clientY-rect.top,a:1};
});
function animate() {
  cancelAnimationFrame(frame);
  if (visible && hero.dataset.sky!=='day' && !document.hidden && !reduce.matches && !$('dialog[open]')) frame=requestAnimationFrame(paint);
}
new IntersectionObserver(([entry])=>{visible=entry.isIntersecting;animate()}).observe(hero);
document.addEventListener('visibilitychange',animate);
reduce.addEventListener('change',()=>{fit();animate()});
fit();animate();

const slider=$('.slider input');
slider.oninput=()=>{
  slider.parentElement.style.setProperty('--divide',slider.value+'%');
  slider.setAttribute('aria-valuetext','掌灯画面 '+slider.value+'%');
};
slider.oninput();
const controls={
 vr:$('#mode').textContent,
 pad:'左摇杆走近，右摇杆环顾。主手拿起提灯，按住右扳机蓄光，松开发射。短按十字键下升级，长按打开舆图。',
 desk:'用 WASD 穿过林地，鼠标转动视角。按住 G 蓄光，松开施放。E 打开背包，P 升级，Tab 打开舆图。'
};
for (const b of all('.keys button')) b.onclick=()=>{
  for(const item of all('.keys button')) item.setAttribute('aria-pressed',String(item===b));
  $('#mode').textContent=controls[b.dataset.mode];
};

const album=[
 ['wick','渡光灯','路边的冷光渐渐转暖。靠近灯火，等光能蓄满再进雾。'],
 ['stars','塔上星河','从瞭望塔望出去，山路隐在雾里。沿途点起的灯，远远就能看见。'],
 ['tower','醒来之处','床边可以歇息，厨房电台接收山谷各地的委托。选一封，顺着罗盘出发。'],
 ['well','拾萤井','循着漂浮的萤火走到井旁，等提灯一点点蓄满。'],
 ['bell','林中旧门','藤蔓缠住了石拱，门下的灯还亮着。沿着它往前，就是另一处归火。'],
 ['chest','林路遗物','击败守卫，开箱收好辉光。再采些木料和石料，回工坊做一盏能留在路边的灯。'],
 ['ember','缠灯兽','看到地面的橙色光圈，赶快躲开扑击。打败缠灯兽，点亮塔顶的灯，就能学会引光。'],
 ['atlas','山谷舆图','清过雾的地方自动入图。想看更远，就在脚下这片山林买一页图。'],
 ['blaze','烬天 · 火凤凰','西北坡的火光冲过树梢。它收翼俯冲时，侧身躲过火纹。等它低飞露出心口，回身蓄光。'],
 ['outpost','林海孤塔','散在山谷里的六座瞭望塔，是远行时落脚的地方。登上木梯就能找到床和电台。'],
 ['lodge','林间歇脚处','山路远，先把火生起来。回程时，还能沿着灯火传送。'],
 ['growth','守灯人','辉光能提升生命、光能与耐力。倒下后，循着骷髅找回遗物，再花一枚辉光补好一层灯芯。'],
 ['embers','星河流转','最后一战落幕，金色的余烬穿过松梢。山谷里，第一缕霞光正在升起。'],
 ['lane','晴日林道','山雾散尽，白昼长留。回到那条摸黑走过的小路，看看林间的光。'],
 ['twin','双目所见','左右两眼各看见一幅略有差别的画面。戴上配套眼镜，转头望向窗外。']
];
let current=0;
const zoom=$('#zoom'),photo=$('#photo img');
for (const [i,[file,title]] of album.entries()) {
  const button=document.createElement('button'), img=new Image();
  button.setAttribute('aria-label',title);
  img.src='media/thumb-'+file+'.webp';img.alt='';img.loading='lazy';
  button.append(img);$('.thumbs').append(button);
  button.onclick=()=>showPhoto(i);
}
function showPhoto(n) {
  current=(n+album.length)%album.length;
  const [name,title,desc]=album[current];
  photo.alt=title;photo.src='media/'+name+'.webp';
  $('.caption h3').textContent=title;
  $('.caption p').textContent=desc;
  $('.index').textContent=String(current+1).padStart(2,'0')+' / '+String(album.length).padStart(2,'0');
  all('.thumbs button').forEach((b,i)=>b.setAttribute('aria-pressed',String(i===current)));
  if(zoom.open) {
    $('#zoom img').src=photo.src;$('#zoom img').alt=title;
    $('#legend').textContent=title;
  }
  if(!reduce.matches) (zoom.open?$('#zoom img'):photo).animate([{opacity:.35},{opacity:1}],{duration:390});
}
showPhoto(0);
for(const arrow of all('[data-step]')) arrow.onclick=()=>showPhoto(current+Number(arrow.dataset.step));
$('#photo').onclick=()=>{zoom.showModal();showPhoto(current);animate()};
for(const dialog of all('dialog')) {
  dialog.querySelector('.close').onclick=()=>dialog.close();
  dialog.addEventListener('close',animate);
}
function swipe(node,move) {
  let x=0,y=0;
  node.addEventListener('touchstart',e=>{x=e.touches[0].clientX;y=e.touches[0].clientY},{passive:true});
  node.addEventListener('touchend',e=>{
    const dx=x-e.changedTouches[0].clientX,dy=y-e.changedTouches[0].clientY;
    if(Math.abs(dx)>50 && Math.abs(dx)>Math.abs(dy)*1.5)move(Math.sign(dx));
  },{passive:true});
}
swipe($('#photo'),d=>showPhoto(current+d));
swipe($('#zoom img'),d=>showPhoto(current+d));

const score=$('#score'),cinema=$('#cinema');
score.volume=.57;
function audioUI() {
  for (const b of all('.sound')) {
    b.title=(score.paused?'播放':'暂停')+'原声《月下归山》';
    b.setAttribute('aria-pressed',String(!score.paused));b.setAttribute('aria-label',b.title);
  }
}
score.onplay=score.onpause=audioUI;
function soundOn(){
  score.play().catch(()=>{
    if(score.error) {
      $('#notice').textContent='原声未载入，请稍后再试';
      setTimeout(()=>$('#notice').textContent='',3500);
    }
    audioUI();
  });
}
let muted=false;
all('.sound').forEach(b=>b.onclick=()=>{
  muted=!score.paused;
  if(muted)score.pause();else soundOn();
});

// Cue lengths follow LastLightInterface.Moon, with the six original in-game frames.
const story=[
 [3250,'从前，站在瞭望塔上，能看见一路灯火通到湖边。'],
 [6700,'那晚，浓雾从湖面漫上来。先是渡口，接着是林子，路灯一盏盏灭了。'],
 [4450,'渡口等着补给，驿站断了火。山里的人把求援声送进了电台。'],
 [3450,'整条山路，只剩瞭望塔的灯还亮着。'],
 [4650,'你在塔屋醒来。桌上放着一盏提灯，灯下压着一封没有落款的信。'],
 [5500,'「电台里有十五份委托。请沿路点起灯，带大家走出雾。」']
];
let leaf=0,elapsed=0,stamp=0,running=false,animation=0,wasListening=false,wasPlaying=false;
// Reader time starts after the picture arrives. On a failed request the letter remains readable.
const frames=$('#frames');
let waiting=0;
function syncPicture(){
  const pic=frames.children[leaf];
  cinema.classList.toggle('letter-only',!pic?.naturalWidth);
}
function turn(n) {
  if(n>=story.length){cinema.close();return}
  leaf=Math.max(0,n);elapsed=0;waiting=0;stamp=performance.now();
  syncPicture();
  $('#subtitles').textContent=story[leaf][1];
  all('#frames img').forEach((image,i)=>{
    image.classList.toggle('active',i===leaf);image.setAttribute('aria-hidden',String(i!==leaf));
    const cue=$('#timeline').children[i];
    cue.style.setProperty('--t',i<leaf?'100%':'0%');
    cue.setAttribute('aria-pressed',String(i===leaf));
  });
}
function clock(t) {
  if(!running || !cinema.open)return;
  const dt=Math.min(150,Math.max(0,t-stamp));stamp=t;
  if(!frames.children[leaf].complete && waiting<6000)waiting+=dt;
  else elapsed+=dt;
  const ratio=elapsed/story[leaf][0];
  $('#timeline').children[leaf].style.setProperty('--t',Math.min(100,ratio*100)+'%');
  if(ratio>=1)turn(leaf+1);
  if(cinema.open)animation=requestAnimationFrame(clock);
}
function run(value) {
  running=value;cancelAnimationFrame(animation);stamp=performance.now();
  $('#toggle use').setAttribute('href',value?'#pause':'#play');
  $('#toggle').setAttribute('aria-label',value?'暂停':'继续播放');
  if(value)animation=requestAnimationFrame(clock);
  if(!wasListening){if(value && !muted)soundOn();else score.pause()}
}
function loadStory(){
  if(frames.children.length)return;
  story.forEach(([,line],i)=>{
    const img=new Image(),button=document.createElement('button');
    img.onload=img.onerror=()=>{if(i===leaf && cinema.open)syncPicture()};
    img.alt=line;img.fetchPriority=i?'low':'auto';img.src='media/story'+i+'.webp';frames.append(img);
    button.setAttribute('aria-label','第'+(i+1)+'幕');button.onclick=()=>turn(i);$('#timeline').append(button);
  });
}
if(!navigator.connection?.saveData)window.addEventListener('load',loadStory,{once:true});
$('#watch').onclick=()=>{
  loadStory();
  wasListening=!score.paused;
  if(!wasListening)score.currentTime=0;
  cinema.showModal();animate();turn(0);run(true);
};
cinema.addEventListener('close',()=>{run(false);wasPlaying=false});
$('#next').onclick=()=>turn(leaf+1);
$('#prev').onclick=()=>turn(leaf-1);
$('#toggle').onclick=()=>run(!running);
swipe($('#frames'),d=>turn(leaf+d));
document.addEventListener('visibilitychange',()=>{
  if(!cinema.open)return;
  if(document.hidden){wasPlaying=running;run(false)}else if(wasPlaying) run(true);
});
document.addEventListener('keydown',e=>{
  if(e.key===' ' && cinema.open){e.preventDefault();run(!running);return}
  const dir=e.key==='ArrowLeft'?-1:e.key==='ArrowRight'?1:0;
  if(!dir)return;
  if(cinema.open)turn(leaf+dir);
  else if(zoom.open || $('#gallery').contains(document.activeElement))showPhoto(current+dir);
});

// The release link stays usable if the GitHub API is unreachable or rate limited.
async function updateRelease(){
  try {
    const response=await fetch('https://api.github.com/repos/Foamfish01/whisper-light/releases/latest',{signal:AbortSignal.timeout(5200),credentials:'omit'});
    if(!response.ok)return;
    const release=await response.json();
    const asset=release.assets.find(f=>/windows.*x64.*\.zip$/i.test(f.name)&&f.browser_download_url.startsWith(github+'/releases/download/'));
    if(!asset || !/^v?\d+\.\d+\.\d+$/.test(release.tag_name))return;
    const [major,minor]=release.tag_name.replace(/^v/,'').split('.').map(Number);
    if(major<1 || (major===1 && minor<1))return;
    $('.release').href=asset.browser_download_url;
    $('#version').textContent=release.tag_name;
    if(release.tag_name!=='v1.1.1')$('#packageNote').textContent='本次下载包含的内容详见版本说明。';
    $('#size').textContent=Math.round(asset.size/1048576)+' MiB';
  }catch{/* Keep the checked-in download. */}
}
if(location.protocol!=='file:')updateRelease();


// Swap the cover only once the next view is ready to paint.
const skies=all('.skies button');
let chosenSky='night';
function selectSky(key) {
  chosenSky=key;
  const apply=()=>{
    if(chosenSky!==key)return;
    hero.dataset.sky=key;
    skies.forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.sky===key)));
    all('.scene img').forEach(img=>img.setAttribute('aria-hidden',String(!img.classList.contains(key==='night'?'vista':key+'-sky'))));
    animate();
  };
  if(key==='night')return apply();
  const shot=$('.'+key+'-sky');
  if(shot.naturalWidth)return apply();
  shot.onload=()=>{shot.classList.add('ready');apply()};
  shot.src='media/sky-'+key+'.webp';
}
skies.forEach(b=>b.onclick=()=>selectSky(b.dataset.sky));
selectSky('night');

// Each field letter has two sites. A swipe continues to the next letter.
const journeys=[
  {reward:'挂灯',places:[
   ['鹿角树屋','赤羽从木梯旁掠过。击退守卫，打开树下的箱子，再提灯走近火盆。'],
   ['落星回廊','穿堂风吹不熄篝火。把箱里的篝火放在火盆六米内，再去引火。']]},
  {reward:'篝火',places:[
   ['苔灯木舍','沿山坡找一间尖顶木舍。赶走盘踞在屋前的守卫，借提灯的光点燃火盆。'],
   ['雾钟堂','堂前的火盆结了冰。举灯蓄光，朝冰层射出一支灯矢。']]},
  {reward:'石灯塔',places:[
   ['守夜石门','石门前有一尊会动的岩石。等碎石落定，提灯靠近，续上第一处归火。'],
   ['苍晶塔','塔下风急。取出箱里的篝火，在火盆六米内落下火种，再把光引回塔下。']]}
];
const letters=all('.route-list button'),stops=all('.pathbar button'),siteImg=$('.field-image img');
let siteIndex=0;
function visitSite(index,initial=false){
  siteIndex=(index+journeys.length*2)%(journeys.length*2);
  const route=Math.floor(siteIndex/2);
  const {places,reward}=journeys[route];
  const [name,desc]=places[siteIndex%2];
  letters.forEach((b,i)=>b.setAttribute('aria-pressed',String(i===route)));
  stops.forEach((b,i)=>{
    b.setAttribute('aria-pressed',String(i===siteIndex%2));
    b.lastChild.textContent=places[i][0];
  });
  $('.field-image figcaption span').textContent='远行'+'一二三'[route];
  $('.field-image figcaption span:last-child').textContent=letters[route].textContent.trim();
  $('.entry p').textContent=desc;
  $('.entry span').textContent='酬谢　'+reward+' · 4 辉光';
  siteImg.alt=name;
  if(!initial){
    siteImg.onload=()=>{
      if(!reduce.matches)siteImg.animate([{opacity:.34,transform:'scale(1.036)'},{opacity:1,transform:'scale(1)'}],{duration:550,easing:'ease-out'});
    };
    siteImg.src='media/patrol-'+siteIndex+'.webp?v=night';
    if(!reduce.matches)$('.compass-rose svg').animate([{transform:'rotate(-70deg)'},{transform:'rotate(0deg)'}],{duration:650,easing:'ease-out'});
  }
}
letters.forEach((b,i)=>b.onclick=()=>visitSite(i*2));
stops.forEach((b,i)=>b.onclick=()=>visitSite(siteIndex-siteIndex%2+i));
swipe($('.field-image'),step=>visitSite(siteIndex+step));
visitSite(0,true);

// Only fetch the sequence when a visitor is close to the finale.
const dawn=$('#dawn'),timeline=$('.time-track input'),dayRun=$('.day-run'),phaseNames=all('.phase span');
const views=[$('.dawn-images img')];
let dayStart=0,dayFrame=0,playingDay=false;
function loadDay(){
  if(views.length>1)return;
  for(let i=1;i<6;i++){
    const layer=new Image();
    layer.alt='';layer.style.opacity=0;layer.decoding='async';
    layer.onload=renderDay;
    layer.src='media/dawn-'+i+'.webp';
    views.push(layer);
    $('.dawn-images').append(layer);
  }
}
function renderDay(){
  const stage=Number(timeline.value)/1000;
  const phase=Math.round(stage*(phaseNames.length-1));
  timeline.parentElement.style.setProperty('--moment',(stage*100)+'%');
  phaseNames.forEach((el,i)=>el.classList.toggle('now',i===phase));
  timeline.setAttribute('aria-valuetext',phaseNames[phase].textContent+' '+Math.round(stage*100)+'%');
  const marks=[0,.29,.54,.72,.86,1];
  // Keep the preceding photograph opaque until the next one covers it completely.
  let last=0;
  for(let i=1;i<views.length;i++){
    if(!views[i].naturalWidth)continue;
    views[i].style.opacity=Math.max(0,Math.min(1,(stage-marks[last])/(marks[i]-marks[last])));
    last=i;
  }
}
function playDay(on){
  cancelAnimationFrame(dayFrame);
  playingDay=on;
  dayRun.setAttribute('aria-label',on?'暂停天光变化':Number(timeline.value)===1000?'重播天光变化':'播放天光变化');
  dayRun.querySelector('use').setAttribute('href',on?'#pause':'#play');
  if(!on)return;
  loadDay();
  if(Number(timeline.value)===1000)timeline.value=0;
  dayStart=performance.now()-Number(timeline.value)*14;
  const tick=now=>{
    const next=Math.max(0,Math.min(1000,Math.round((now-dayStart)/14)));
    timeline.value=next;
    renderDay();
    if(next<1000)dayFrame=requestAnimationFrame(tick);else playDay(false);
  };
  dayFrame=requestAnimationFrame(tick);
}
dayRun.onclick=()=>playDay(!playingDay);
timeline.oninput=()=>{loadDay();playDay(false);renderDay()};
timeline.onpointerdown=()=>{if(playingDay)playDay(false)};
timeline.onkeydown=e=>{
  const step={ArrowLeft:-25,ArrowRight:25,ArrowDown:-25,ArrowUp:25}[e.key];
  if(step){e.preventDefault();timeline.value=Number(timeline.value)+step;timeline.oninput()}
};
const nearby=new IntersectionObserver(([entry])=>{
  if(entry.isIntersecting){loadDay();nearby.disconnect()}
},{rootMargin:'360px'});
nearby.observe(dawn);
new IntersectionObserver(([entry])=>{if(!entry.isIntersecting&&playingDay)playDay(false)}).observe(dawn);
document.addEventListener('visibilitychange',()=>{if(document.hidden&&playingDay)playDay(false)});
renderDay();
