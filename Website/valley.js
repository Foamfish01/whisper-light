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
  if (visible && !document.hidden && !reduce.matches && !$('dialog[open]')) frame=requestAnimationFrame(paint);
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
 pad:'左摇杆走近，右摇杆环顾。主手拿起提灯，按住右扳机蓄光，松开发射。十字键下展开舆图。',
 desk:'用 WASD 穿过林地，鼠标转动视角。按住 G 蓄光，松开施放。E 打开背包，Tab 展开舆图。'
};
for (const b of all('.keys button')) b.onclick=()=>{
  for(const item of all('.keys button')) item.setAttribute('aria-pressed',String(item===b));
  $('#mode').textContent=controls[b.dataset.mode];
};

const album=[
 ['wick','渡光灯','林路边，冷灯刚刚转暖。下一位过路人，会在这里借到一捧光。'],
 ['stars','塔上星河','从守灯塔望出去，群山伏在云下。星光铺满夜空，唯独少了月亮。'],
 ['tower','醒来之处','床边可以歇息，厨房的电台里，偶尔有人托你捎一封信。'],
 ['well','拾萤井','循着漂浮的萤火走到井旁，等提灯一点点蓄满。'],
 ['bell','林中旧门','藤蔓缠住了石拱，门下的灯还亮着。沿着它往前，就是另一处归火。'],
 ['chest','林路遗物','守卫散去后，翻开路旁的木箱。收好辉光，回工坊做一盏自己的灯。'],
 ['ember','缠灯兽','废塔下的守卫碎成流萤。等它散尽，去点亮塔顶的长明灯。'],
 ['atlas','山谷舆图','用辉光、木料或石料换来图页。雾退到哪里，山川就显到哪里。'],
 ['twin','双目所见','左右两眼各看见一幅略有差别的画面。戴上配套眼镜，转头望向窗外。']
];
let current=0;
const zoom=$('#zoom'),photo=$('#photo img');
for (const [i,[file,title]] of album.entries()) {
  const button=document.createElement('button'), img=new Image();
  button.setAttribute('aria-label',title);
  img.src='media/'+file+'.webp';img.alt='';img.loading='lazy';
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
 [3250,'很久以前，月亮曾经坠落过一次。'],
 [6700,'那一夜，月华碎作万千星火，散落群山。山中草木得其灵，鸟兽得其形，唯有人间，自此长夜。'],
 [4450,'后来，人们在群山之间筑起高塔，燃起长明之灯，以灯火代替月亮。'],
 [3450,'直到有一天，最后一位守灯人也消失了。'],
 [4650,'你在一座陌生的高塔中醒来。桌上放着一盏旧灯，和一封没有落款的信。'],
 [5500,'今夜山中无月。若你在水里见到它，烦请捎它回来。']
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
    $('.release').href=asset.browser_download_url;
    $('#version').textContent=release.tag_name;
    $('#size').textContent=Math.round(asset.size/1048576)+' MiB';
  }catch{/* Keep the checked-in download. */}
}
if(location.protocol!=='file:')updateRelease();
