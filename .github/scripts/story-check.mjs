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
