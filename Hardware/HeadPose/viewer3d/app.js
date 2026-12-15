'use strict';
const $ = id => document.getElementById(id);
const colors = ['#ff8585', '#78dfac', '#81b4ff'];
const token = document.querySelector('meta[name="viewer-token"]').content;
let state = null, frozen = null, paused = false, stopped = false, networkOK = false;
let lastGeneration = -1, lastSeq = -1, lastTrailTime = -1, lastPoll = 0;
let directionTrail = [], camera = {az: -1.0, el: .55, distance: 6.2}, dragging = null;
const scene = $('scene'), ctx = scene.getContext('2d');
const dot = (a,b) => a.reduce((s,v,i)=>s+v*b[i],0);
const add = (a,b) => a.map((v,i)=>v+b[i]);
const scale = (a,s) => a.map(v=>v*s);
function rotate(q,v) {
  const [w,x,y,z]=q, [a,b,c]=v;
  return [(1-2*(y*y+z*z))*a+2*(x*y-w*z)*b+2*(x*z+w*y)*c,
    2*(x*y+w*z)*a+(1-2*(x*x+z*z))*b+2*(y*z-w*x)*c,
    2*(x*z-w*y)*a+2*(y*z+w*x)*b+(1-2*(x*x+y*y))*c];
}
function fit(canvas) {
  const r=canvas.getBoundingClientRect(), d=Math.min(devicePixelRatio||1,2);
  const w=Math.max(1,Math.round(r.width*d)),h=Math.max(1,Math.round(r.height*d));
  if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h;}
  const c=canvas.getContext('2d'); c.setTransform(d,0,0,d,0,0);
  return [r.width,r.height];
}
function signed(v,n=1){return (v>=0?'+':'')+v.toFixed(n);}
function resetCamera(){camera={az:-1.0,el:.55,distance:6.2};}
$('home').onclick=resetCamera; scene.ondblclick=resetCamera;
scene.onpointerdown=e=>{dragging=[e.clientX,e.clientY];scene.setPointerCapture(e.pointerId);};
scene.onpointermove=e=>{if(!dragging)return;camera.az-=(e.clientX-dragging[0])*.008;camera.el=Math.max(-.1,Math.min(1.45,camera.el+(e.clientY-dragging[1])*.006));dragging=[e.clientX,e.clientY];};
scene.onpointerup=scene.onpointercancel=()=>{dragging=null;};
scene.addEventListener('wheel',e=>{e.preventDefault();camera.distance=Math.max(3.5,Math.min(12,camera.distance*Math.exp(e.deltaY*.001)));},{passive:false});
async function control(action){
  try{
    const r=await fetch('/api/control',{method:'POST',headers:{'Content-Type':'application/json','X-Viewer-Token':token},body:JSON.stringify({action}),signal:AbortSignal.timeout(3000)});
    const result=await r.json();if(!r.ok)throw Error(result.error);
    if(action==='shutdown'){stopped=true;networkOK=false;$('status').textContent='已退出';$('message').textContent='数据服务已停止，CSV 已保存，串口已释放。可以关闭此页面。';for(const b of document.querySelectorAll('button'))b.disabled=true;}
  }catch(e){$('message').textContent=e.message;$('message').classList.add('error');}
}
$('calibrate').onclick=()=>control('calibrate');$('zero').onclick=()=>control('zero');
$('record').onclick=()=>control('record');$('reconnect').onclick=()=>control('reconnect');
$('stop').onclick=()=>control('shutdown');
$('pause').onclick=()=>{paused=!paused;frozen=paused?state:null;$('pause').textContent=paused?'继续画面':'暂停画面';};
function readings(id,values){$(id).replaceChildren(...values.map((v,i)=>{const s=document.createElement('span');s.style.color=colors[i];s.textContent='XYZ'[i]+' '+signed(v,3);return s;}));}
function updateUI(d){
  const mode={live:'实时传感器',demo:'模拟演示',replay:'CSV 回放'}[d.mode];
  $('mode').textContent=mode;$('mode').className='tag'+(d.mode==='live'?'':' demo');
  const labels={streaming:'数据接收中',connecting:'连接中',waiting:'等待 IMU 数据',disconnected:'设备未连接',stale:'数据已中断',finished:'回放结束',error:'读取失败'};
  $('status').textContent=labels[d.state]||d.state;$('dot').className='dot '+(d.state==='streaming'?'live':'warn');
  $('port').textContent=d.mode==='live'?(d.port||'USB'):d.mode==='demo'?'模拟源':'CSV 文件';
  $('hz').textContent=d.state==='streaming'?d.hz.toFixed(1):'—';
  $('age').textContent=d.age_ms===null?'—':d.age_ms>9999?'> 9999':d.age_ms;
  $('samples').textContent=d.count.toLocaleString();$('gaps').textContent=d.gaps.toLocaleString();
  $('cal-label').textContent=d.sample?.calibrated?'已校准':d.sample?'静止校准中':'等待数据';
  $('progress').style.width=(d.calibration_progress*100)+'%';
  $('cal-detail').textContent=d.sample?.calibrated?'陀螺仪零偏已估计。现在可以转动传感器。':'请保持静止约 3 秒；移动会重新开始计时。';
  $('record').disabled=d.mode!=='live';$('reconnect').disabled=d.mode!=='live';
  $('zero').disabled=!d.sample;$('calibrate').disabled=d.state==='finished';
  $('record').textContent=d.recording?'停止记录':'开始记录';
  $('record-state').textContent=d.mode!=='live'?'演示 / 回放不写入实测文件':d.recording?'● 正在保存 CSV':'○ 记录未开始或已停止';
  $('record-path').textContent=d.record_path?d.record_path.split(/[\\/]/).pop():'';$('record-path').title=d.record_path;
  $('message').textContent=d.message+`  |  坏行 ${d.malformed} · 设备时序重置 ${d.resets}`;
  $('message').classList.toggle('error',['error','disconnected','stale'].includes(d.state));
}
async function poll(){
  if(stopped)return;
  try{
    const r=await fetch('/api/state',{cache:'no-store',signal:AbortSignal.timeout(2000)});if(!r.ok)throw Error('HTTP '+r.status);
    state=await r.json();networkOK=true;lastPoll=performance.now();updateUI(state);
    if(lastGeneration!==state.generation){directionTrail=[];lastGeneration=state.generation;lastSeq=-1;lastTrailTime=-1;}
    const s=state.sample;
    if(s&&state.state==='streaming'&&!paused&&s.seq!==lastSeq&&(lastTrailTime<0||s.t-lastTrailTime>=.035)){
      lastSeq=s.seq;lastTrailTime=s.t;directionTrail.push({p:rotate(s.q,[1.7,0,0]),t:s.t});
      directionTrail=directionTrail.filter(p=>s.t-p.t<8).slice(-240);
    }
  }catch(e){networkOK=false;$('status').textContent='数据服务已断开';$('dot').className='dot warn';$('message').textContent='无法连接本地服务。请重新运行 start_3d_viewer.cmd。';$('message').classList.add('error');}
  setTimeout(poll,33);
}
function drawScene(d){
  const [w,h]=fit(scene);ctx.clearRect(0,0,w,h);
  const {az,el,distance}=camera, view=[Math.cos(el)*Math.cos(az),Math.cos(el)*Math.sin(az),Math.sin(el)];
  const right=[-Math.sin(az),Math.cos(az),0],up=[-Math.sin(el)*Math.cos(az),-Math.sin(el)*Math.sin(az),Math.cos(el)];
  const focal=Math.min(w,h)*1.2;
  function project(v){const depth=distance-dot(v,view);return [w*.5+dot(v,right)*focal/depth,h*.53-dot(v,up)*focal/depth,depth];}
  function line(a,b,color,width=1,dash=[]){const p=project(a),q=project(b);ctx.beginPath();ctx.setLineDash(dash);ctx.moveTo(...p.slice(0,2));ctx.lineTo(...q.slice(0,2));ctx.strokeStyle=color;ctx.lineWidth=width;ctx.stroke();ctx.setLineDash([]);}
  function label(v,text,color,size=12){const p=project(v);ctx.font=`${size}px Consolas, "Microsoft YaHei", sans-serif`;ctx.textAlign='center';ctx.fillStyle=color;ctx.fillText(text,p[0],p[1]);}
  function arrow(a,b,color,name){line(a,b,color,2);const p=project(a),q=project(b),angle=Math.atan2(q[1]-p[1],q[0]-p[0]);ctx.fillStyle=color;ctx.beginPath();ctx.moveTo(q[0],q[1]);ctx.lineTo(q[0]-10*Math.cos(angle-.35),q[1]-10*Math.sin(angle-.35));ctx.lineTo(q[0]-10*Math.cos(angle+.35),q[1]-10*Math.sin(angle+.35));ctx.closePath();ctx.fill();if(name)label(add(b,[0,0,.12]),name,color);}
  // World floor and fixed reference axes.
  for(let i=-6;i<=6;i++){const k=i*.5;line([-3,k,-1.1],[3,k,-1.1],i===0?'#3a506b':'#24354a');line([k,-3,-1.1],[k,3,-1.1],i===0?'#3a506b':'#24354a');}
  const origin=[-1.35,-1.3,-1.1];
  [[.7,0,0],[0,.7,0],[0,0,.7]].forEach((v,i)=>arrow(origin,add(origin,v),colors[i],'XYZ'[i]+'w'));
  const s=d?.sample,q=s?.q||[1,0,0,0];
  if($('trail').checked&&directionTrail.length>1){for(let i=1;i<directionTrail.length;i++){ctx.globalAlpha=.08+.5*i/directionTrail.length;line(directionTrail[i-1].p,directionTrail[i].p,colors[0],2);}ctx.globalAlpha=1;}
  // Painter's algorithm on transformed cuboids; q maps sensor body -> world.
  let faces=[];
  function box(center,size,palette){const vertices=[];for(const z of [-1,1])for(const y of [-1,1])for(const x of [-1,1])vertices.push(rotate(q,add(center,[x*size[0]/2,y*size[1]/2,z*size[2]/2])));
    [[0,2,3,1],[4,5,7,6],[0,1,5,4],[2,6,7,3],[0,4,6,2],[1,3,7,5]].forEach((indices,i)=>{const vs=indices.map(j=>vertices[j]);faces.push({vs,color:palette[i%palette.length],depth:vs.reduce((s,v)=>s+project(v)[2],0)/4});});}
  box([0,0,0],[2.05,1.35,.1],['#123e3a','#276e62','#1b514a']);
  box([-.08,0,.16],[.88,.78,.23],['#617789','#b6c5cc','#81959f']);
  box([-.75,0,.1],[.35,1.15,.1],['#111b25','#293540','#172431']);
  box([1.04,0,.08],[.22,.5,.17],['#5a6c7a','#c5d0d5','#899dab']);
  for(const y of [-.54,.54])for(let i=0;i<6;i++)box([-.37+i*.19,y,.09],[.075,.13,.04],['#8b6e3b','#d8b573','#b18e52']);
  faces.sort((a,b)=>b.depth-a.depth).forEach(f=>{ctx.beginPath();f.vs.forEach((v,i)=>{const p=project(v);i?ctx.lineTo(p[0],p[1]):ctx.moveTo(p[0],p[1]);});ctx.closePath();ctx.fillStyle=f.color;ctx.fill();ctx.strokeStyle='#0a142044';ctx.lineWidth=.7;ctx.stroke();});
  label(rotate(q,[-.08,0,.3]),'IMU','#152736',14);
  [[1.7,0,0],[0,1.45,0],[0,0,1.25]].forEach((v,i)=>arrow([0,0,0],rotate(q,v),colors[i],'XYZ'[i]));
  if(s&&$('vector').checked){const norm=Math.hypot(...s.linear);if(norm>.12){const length=Math.min(2.4,norm*.25);arrow([0,0,0],scale(s.linear,length/norm),'#65eadb','a');}}
  ctx.textAlign='left';ctx.font='11px "Microsoft YaHei",sans-serif';ctx.fillStyle='#91a4ba';
  ctx.fillText(s?`去重力加速度估计  ${Math.hypot(...s.linear).toFixed(2)} m/s²`:'传感器坐标示意',22,h-18);
  let message='';
  if(stopped)message='已退出 · 串口已释放';
  else if(!networkOK||performance.now()-lastPoll>2500)message='数据服务未连接';
  else if(paused)message='画面已暂停 · 采集与记录继续';
  else if(!s)message=d?.state==='disconnected'?'未检测到可用传感器':'等待 IMU 数据';
  else if(d.state==='stale'||d.state==='disconnected')message='数据中断 · 保留最后姿态';
  else if(d.state==='finished')message='回放结束';
  else if(d.state==='error')message='读取失败 · 保留最后姿态';
  $('stage-message').textContent=message;$('stage-message').classList.toggle('hidden',!message);
}
function chart(canvas,history,offset,minimum){
  const [w,h]=fit(canvas),c=canvas.getContext('2d');c.clearRect(0,0,w,h);
  if(!history?.length)return;
  const end=history.at(-1)[0],rows=history.filter(v=>end-v[0]<=6),bound=Math.max(minimum,...rows.flatMap(v=>v.slice(offset,offset+3).map(Math.abs)))*1.12;
  const left=44,right=w-8,top=12,bottom=h-18,mid=(top+bottom)/2;
  c.font='10px Consolas,monospace';c.fillStyle='#849bb3';c.textAlign='right';
  for(const f of [-1,0,1]){const y=mid-f*(bottom-top)/2;c.strokeStyle=f===0?'#3a5068':'#233449';c.beginPath();c.moveTo(left,y);c.lineTo(right,y);c.stroke();c.fillText((f*bound).toFixed(1),left-7,y+3);}
  c.textAlign='center';for(let i=0;i<=6;i+=2)c.fillText(i===6?'现在':`${i-6}s`,left+(right-left)*i/6,h-3);
  c.save();c.beginPath();c.rect(left,top,right-left,bottom-top);c.clip();
  for(let axis=0;axis<3;axis++){c.beginPath();let prev=null;for(const row of rows){const x=left+(1+(row[0]-end)/6)*(right-left),y=mid-row[offset+axis]/bound*(bottom-top)/2;if(prev===null||row[0]-prev>.12)c.moveTo(x,y);else c.lineTo(x,y);prev=row[0];}c.strokeStyle=colors[axis];c.lineWidth=1.5;c.stroke();}c.restore();
}
let previousCharts=0;
function render(now){
  const d=paused?frozen:state;drawScene(d);
  if(now-previousCharts>66){const s=d?.sample;if(s){['roll','pitch','yaw'].forEach((id,i)=>$(id).textContent=signed(s.euler[i]));readings('acc-values',s.acc);readings('gyro-values',s.gyro);}chart($('acc-chart'),d?.history,1,11);chart($('gyro-chart'),d?.history,4,.2);previousCharts=now;}
  requestAnimationFrame(render);
}
poll();requestAnimationFrame(render);
