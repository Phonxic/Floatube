import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
const extension = new URL('../../chrome-extension/extension/', import.meta.url).pathname.replace(/^\/(\w:)/, '$1');
const {videoUrl, readVideo, pauseVideo} = await import(pathToFileURL(extension+'core.mjs'));
let passed = 0;
function check(name, action) { action(); passed++; console.log('PASS '+name); }
for (const [url, seconds, expected] of [
  ['https://www.youtube.com/watch?v=M7lc1UVf-VE',42.9,42],
  ['https://youtu.be/M7lc1UVf-VE?t=1m30s',null,90],
  ['https://www.youtube.com/shorts/M7lc1UVf-VE',0,0],
  ['https://www.youtube.com/live/M7lc1UVf-VE?start=12',null,12],
  ['https://music.youtube.com/watch?v=M7lc1UVf-VE',-10,0],
  ['https://www.youtube.com/watch?v=M7lc1UVf-VE',9999999,604800],
]) check('normalize '+url,()=>assert.equal(videoUrl(url,seconds),`https://www.youtube.com/watch?v=M7lc1UVf-VE&t=${expected}`));
for (const url of ['https://youtube.com.evil.test/watch?v=M7lc1UVf-VE','file:///test','javascript:alert(1)','https://www.youtube.com/watch?v=bad','https://user:pass@youtube.com/watch?v=M7lc1UVf-VE','https://youtube.com:444/watch?v=M7lc1UVf-VE','https://www.youtube.com/','https://youtu.be/M7lc1UVf-VE/extra'])
  check('reject '+url,()=>assert.equal(videoUrl(url),null));
let video={currentTime:12.9,paused:false,ended:false,pause(){this.paused=true}};
globalThis.location={href:'https://www.youtube.com/watch?v=M7lc1UVf-VE'};
globalThis.document={querySelector:()=>video};
check('read time and play state',()=>assert.deepEqual(readVideo(),{url:location.href,seconds:12.9,play:true}));
check('do not pause a different page',()=>{pauseVideo('https://example.com');assert.equal(video.paused,false)});
check('pause original page',()=>{pauseVideo(location.href);assert.equal(video.paused,true)});
check('missing video fallback',()=>{video=null;assert.equal(readVideo().seconds,null)});
let clicked, sent=[], badges=[], created=[], injections=[], failNative=false;
globalThis.chrome={action:{onClicked:{addListener:fn=>clicked=fn},setBadgeText:async x=>badges.push(x),setBadgeBackgroundColor:async()=>{},setTitle:async()=>{}},
  runtime:{getURL:p=>'chrome-extension://test/'+p,sendNativeMessage:async(name,message)=>{sent.push({name,message});if(failNative)throw Error('not installed');return {ok:true}}},
  scripting:{executeScript:async spec=>{injections.push(spec);if(spec.args)return [];return [{result:{url:location.href,seconds:58.7,play:true}}]}},
  tabs:{create:async spec=>created.push(spec)}};
await import(pathToFileURL(extension+'background.js'));
await clicked({id:1,url:location.href});
check('toolbar sends canonical URL and play state',()=>assert.deepEqual(sent[0],{name:'com.floatube.player',message:{action:'open',url:'https://www.youtube.com/watch?v=M7lc1UVf-VE&t=58',play:true}}));
check('pauses after successful native launch',()=>assert.equal(injections.at(-1).func.name,'pauseVideo'));
check('success has no setup tab',()=>assert.equal(created.length,0));
sent=[];injections=[];failNative=true;
await clicked({id:2,url:location.href});
check('missing host opens help page',()=>assert.match(created.at(-1).url,/setup.html\?error=not%20installed/));
check('missing host keeps original playback',()=>assert.equal(injections.length,1));
sent=[];injections=[];
await clicked({id:3,url:'https://example.com/'});
check('non-YouTube never reads page or calls host',()=>{assert.equal(sent.length,0);assert.equal(injections.length,0)});
console.log(JSON.stringify({passed}));
