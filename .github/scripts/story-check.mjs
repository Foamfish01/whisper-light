// Run from the Unity repository root. Only project files are read.
import { readFileSync, readdirSync } from 'node:fs';
import assert from 'node:assert/strict';

const read = path => readFileSync(path, 'utf8').replace(/^\uFEFF/, '').replaceAll('\r', '');
const source = read('Assets/LastLight/Scripts/LastLightInterface.Moon.cs');
const html = read('Website/index.html');
const js = read('Website/valley.js');
const instructions = read('Distribution/开始游戏.txt');
const title = source.match(/GameTitle\s*=\s*"([^"]+)"/)[1];
const version = read('ProjectSettings/ProjectSettings.asset').match(/^\s*bundleVersion:\s*(\S+)/m)[1];
assert.ok(instructions.split('\n')[0].trim().endsWith(version), 'Distribution header and Unity version differ');
const pitch = html.match(/<meta property="og:description" content="([^"]+)"/)[1];
for (const [path, text] of [['首页', html.replace(/<meta [^>]+>/g,'').replace(/<br\s*\/?>/g,'')], ['启动说明', instructions], ['玩家手册',read('Docs/游戏说明书.md')], ['README',read('README.md')]]) {
  assert.ok(text.includes(title), path+' lacks the Unity game title');
  assert.ok(text.includes(pitch), path+' and the site summary differ');
}
const lines = JSON.parse('['+source.match(/StoryLines\s*=\s*\{([^}]+)\}/)[1]+']');
const times = source.match(/StoryHolds\s*=\s*\{([^}]+)\}/)[1].split(',').map(n=>Math.round(parseFloat(n)*1000));
const cues = Array.from(js.match(/const story\s*=\s*\[([\s\S]*?)\];/)[1].matchAll(/\[(\d+),\s*'([^']+)'\]/g),m=>[Number(m[1]),m[2]]);
assert.ok(lines.length>0);
assert.equal(times.length,lines.length);
assert.deepEqual(cues, lines.map((line,i)=>[times[i],line.replaceAll('\n','')]), 'Check each caption and its duration in milliseconds');
const images = readdirSync('Website/media').filter(n=>/^story\d+\.webp$/.test(n)).sort();
assert.deepEqual(images,lines.map((_,i)=>'story'+i+'.webp').sort());
console.log(title,version,lines.length+' cues',times.reduce((a,b)=>a+b,0)+' ms',pitch);

// The deploy job checks out only these files and Website. Keep the new paths covered.
const imagesOnSite = new Set(readdirSync('Website/media'));
for(const part of ['patrol','dawn']) {
  for (let i=0;i<6;i++) assert.ok(imagesOnSite.has(part+'-'+i+'.webp'),part+' '+i);
}
for(const key of ['day','ember'])assert.ok(imagesOnSite.has('sky-'+key+'.webp'));
const album = js.match(/const album=\[([\s\S]+?)\];/)[1];
for(const [,key] of album.matchAll(/\['([^']+)',/g)){
  for(const prefix of ['', 'thumb-']) assert.ok(imagesOnSite.has(prefix+key+'.webp'),prefix+key);
}
const tasks=Number(instructions.match(/任务簿里的\s*(\d+)\s*项委托/)[1]);
for(const doc of ['README.md','Docs/游戏说明书.md']) assert.match(read(doc),new RegExp(tasks+' *项委托'),doc);
assert.ok(html.includes('/releases/download/v'+version+'/JuYueGuiShan-'+version+'-Windows-x64.zip'));
for(const s of [html, js, instructions, read('README.md'), read('Docs/游戏说明书.md')])
  assert.doesNotMatch(s,/点亮两座废塔|两塔都点亮后|请把山下两座塔|两座废塔重燃/);
const num='零一二三四五六七八九';
if(tasks>=10 && tasks<100) {
  const count=(tasks<20?'':num[Math.floor(tasks/10)])+'十'+(tasks%10?num[tasks%10]:'');
  assert.ok(html.split(count+'份委托').length>=3,'Check the commission count on the cover and in the finale');
}
