namespace Aurora.App.Services
{
    internal static class PhoneLinkPage
    {
        public const string Html = """
<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Aurora</title>
<style>
:root{--fs:16px}
*{box-sizing:border-box}
body{margin:0;font-family:Segoe UI,system-ui,sans-serif;background:#0B0E14;color:#fff;display:flex;flex-direction:column;height:100dvh;font-size:var(--fs)}
header{display:flex;align-items:center;gap:10px;padding:10px 12px;background:#12161F}
header h1{flex:1;margin:0;font-size:1.15em}
.dot{width:10px;height:10px;border-radius:50%;background:#F0745C}.dot.ok{background:#6BE675}
.ib{background:#171C28;color:#fff;border:1px solid #2a3142;border-radius:10px;padding:8px 12px;font-size:1.05em;font-weight:400}
.view{display:none;flex:1;min-height:0;overflow:auto;padding:14px}
.view.on{display:flex;flex-direction:column}
#vchat{padding:0}
#log{flex:1;overflow:auto;padding:12px}
.m{max-width:88%;margin:6px 0;padding:10px 12px;border-radius:14px;white-space:pre-wrap;line-height:1.4;overflow-wrap:anywhere}
.u{background:#4FD8E8;color:#0B0E14;margin-left:auto}.a{background:#171C28}
#chips{display:flex;gap:8px;overflow-x:auto;padding:6px 10px}
.chip{flex:none;background:#171C28;color:#fff;border:1px solid #4FD8E8;border-radius:18px;padding:8px 14px;font-size:.9em;font-weight:400}
form{display:flex;gap:8px;padding:10px;background:#12161F}
input[type=text],#pin,select{flex:1;min-width:0;font-size:16px;padding:12px;border-radius:10px;border:1px solid #4FD8E8;background:#171C28;color:#fff}
button{font-size:1em;padding:12px 16px;border-radius:10px;border:0;background:#4FD8E8;color:#0B0E14;font-weight:600}
#pair{padding:24px;text-align:center}#pair input{width:70%;text-align:center;letter-spacing:6px;font-size:24px}
#err{color:#F0745C;margin-top:10px}
nav{display:none;background:#12161F;border-top:1px solid #222a3a}
nav button{flex:1;background:none;color:#b8c0d0;border-radius:0;padding:10px 2px;font-size:.75em;font-weight:400;display:flex;flex-direction:column;align-items:center;gap:2px}
nav button span{font-size:1.5em}nav button.on{color:#4FD8E8;font-weight:600}
.card{background:#12161F;border:1px solid #222a3a;border-radius:14px;padding:14px;margin-bottom:12px}
.card h2{margin:0 0 8px;font-size:1em;color:#4FD8E8}
.row{display:flex;justify-content:space-between;align-items:center;gap:10px;padding:9px 0;border-bottom:1px solid #222a3a}
.row:last-child{border:0}
label{display:block;font-size:.85em;color:#b8c0d0;margin:10px 0 4px}
.wide{width:100%;margin-top:10px;background:#171C28;color:#fff;border:1px solid #2a3142}
.danger{color:#F0745C!important}
.hist{padding:10px 0;border-bottom:1px solid #222a3a;white-space:pre-wrap;overflow-wrap:anywhere}
.hist small{display:block;color:#7f8aa3;margin-bottom:2px}
.ok{color:#6BE675}.bad{color:#F0745C}
#toast{position:fixed;left:50%;bottom:80px;transform:translateX(-50%);background:#171C28;border:1px solid #4FD8E8;border-radius:10px;padding:10px 16px;display:none}
</style></head><body>
<header><span class="dot" id="dot"></span><h1 id="title">Aurora</h1><button class="ib" id="stop" style="display:none">■ Stop</button></header>
<div id="pair"><p>Enter the 6-digit PIN shown on your PC.</p>
<input id="pin" inputmode="numeric" maxlength="6" autocomplete="off"><br><br><button id="go">Connect</button><div id="err"></div></div>

<div class="view" id="vhome">
  <div class="card"><h2>Aurora</h2><div id="hs">Loading…</div></div>
  <div class="card"><h2>Spotify</h2>
    <div id="np" style="display:flex;gap:10px;align-items:center;margin-bottom:8px"><img id="npart" alt="" style="width:56px;height:56px;border-radius:8px;display:none"><div><b id="npt">Not playing</b><br><small id="npa" style="color:#7f8aa3"></small></div></div>
    <div style="display:flex;gap:8px;margin-bottom:8px"><button class="ib" data-m="prev">⏮</button><button class="ib" data-m="play">▶</button><button class="ib" data-m="pause">⏸</button><button class="ib" data-m="next">⏭</button></div>
    <div style="display:flex;gap:8px"><input type="text" id="mq" placeholder="Song, artist or playlist" style="flex:1"><button class="ib" id="mgo">Play</button></div>
    <div id="mmsg" style="font-size:.85em;color:#b8c0d0;margin-top:6px"></div>
  </div>
  <div class="card"><h2>Quick actions</h2>
    <button class="wide" data-ask="What's the weather today?">☼ Weather</button>
    <button class="wide" data-ask="What time is it?">⏰ Time</button>
    <button class="wide" data-ask="Give me a quick summary of my day.">📅 Summarize my day</button>
    <button class="wide" data-ask="Tell me a joke.">😄 Joke</button>
    <button class="wide" data-ask="What can you do?">❓ Help</button>
  </div>
</div>

<div class="view" id="vchat">
  <div id="log"></div>
  <div id="chips"><button class="chip">What's the weather?</button><button class="chip">What time is it?</button><button class="chip">Tell me a joke</button><button class="chip">Help</button></div>
  <form id="f"><button type="button" class="ib" id="mic" aria-label="Speak">🎤</button><input type="text" id="t" placeholder="Message Aurora" autocomplete="off"><button>Send</button></form>
</div>

<div class="view" id="vhist">
  <div class="card"><h2>Chat history</h2><div id="hist"></div></div>
  <button class="wide" id="clr">🗑 Clear chat history</button>
</div>

<div class="view" id="vset">
  <div class="card"><h2>AI engine</h2>
    <label for="prov">Provider</label><select id="prov"></select>
    <div id="aiok" style="margin-top:8px"></div>
    <small style="color:#7f8aa3">API keys can only be entered on the PC.</small>
  </div>
  <div class="card"><h2>Weather</h2>
    <label for="wsrc">Source</label>
    <select id="wsrc"><option value="nws">National Weather Service</option><option value="openmeteo">Open-Meteo</option><option value="web">Web page</option></select>
    <label for="wloc">Location (city, ZIP)</label><input type="text" id="wloc" placeholder="e.g. Syracuse, NY">
    <label for="wurl">Weather web page URL</label><input type="text" id="wurl" placeholder="https://…">
  </div>
  <button id="save" class="wide" style="background:#4FD8E8;color:#0B0E14">Save settings</button>
  <div class="card" style="margin-top:12px"><h2>This phone</h2>
    <div class="row"><span>Text size</span><span><button class="ib" id="fm">A−</button> <button class="ib" id="fp">A+</button></span></div>
    <div class="row"><span>Read replies aloud</span><button class="ib" id="tts">Off</button></div>
    <div class="row"><span>Phone permissions</span><button class="ib" id="perm">Allow…</button></div>
    <div id="permres" style="font-size:.85em;color:#b8c0d0;margin:6px 0"></div>
    <button class="wide danger" id="unl">⛔ Unlink this phone</button>
  </div>
</div>

<div class="view" id="vdiag">
  <div class="card"><h2>PC status</h2><div id="st">Loading…</div></div>
  <button class="wide" id="rf">↻ Refresh</button>
</div>

<nav id="nav">
  <button data-v="vhome"><span>⌂</span>Home</button>
  <button data-v="vchat"><span>▣</span>Chat</button>
  <button data-v="vhist"><span>🕘</span>History</button>
  <button data-v="vset"><span>⚙</span>Settings</button>
  <button data-v="vdiag"><span>✚</span>Status</button>
</nav>
<div id="toast"></div>
<script>
let token=sessionStorage.getItem('t');
const $=id=>document.getElementById(id);
const P=(p,b)=>fetch(p,{method:'POST',headers:{Authorization:'Bearer '+token},body:JSON.stringify(b||{})});
let fs=+(localStorage.getItem('fs')||16),tts=localStorage.getItem('tts')==='1';
function applySettings(){document.documentElement.style.setProperty('--fs',fs+'px');$('tts').textContent=tts?'On':'Off';localStorage.setItem('fs',fs);localStorage.setItem('tts',tts?'1':'0')}
applySettings();
function toast(t){const e=$('toast');e.textContent=t;e.style.display='block';setTimeout(()=>e.style.display='none',2200)}
function add(c,t){const d=document.createElement('div');d.className='m '+c;d.textContent=t;$('log').appendChild(d);$('log').scrollTop=1e9;return d}
function speak(t){if(tts&&window.speechSynthesis){speechSynthesis.cancel();speechSynthesis.speak(new SpeechSynthesisUtterance(t))}}
const titles={vhome:'Aurora',vchat:'Chat',vhist:'History',vset:'Settings',vdiag:'Status'};
function go(v){document.querySelectorAll('.view').forEach(e=>e.classList.toggle('on',e.id===v));
  document.querySelectorAll('nav button').forEach(b=>b.classList.toggle('on',b.dataset.v===v));$('title').textContent=titles[v];
  if(v==='vhist')loadHistory();if(v==='vset')loadSettings();if(v==='vdiag'||v==='vhome')loadStatus();if(v==='vhome')music('now','');if(v==='vchat')$('log').scrollTop=1e9}
async function loadHistory(){
  try{const r=await P('/history');if(r.status==401)return unpair();const j=await r.json();const ms=j.messages||[];
  $('log').innerHTML='';ms.forEach(m=>add(m.role==='user'?'u':'a',m.content));if(!ms.length)add('a','Connected. Ask me anything.');
  const h=$('hist');h.innerHTML='';ms.slice().reverse().forEach(m=>{const d=document.createElement('div');d.className='hist';const s=document.createElement('small');s.textContent=m.role==='user'?'You':'Aurora';d.appendChild(s);d.appendChild(document.createTextNode(m.content));d.onclick=()=>{go('vchat')};h.appendChild(d)});
  if(!ms.length)h.textContent='No messages yet.'}catch{}
}
function rows(el,list){el.innerHTML='';list.forEach(([k,v,c])=>{const d=document.createElement('div');d.className='row';d.innerHTML='<span></span><b></b>';d.children[0].textContent=k;d.children[1].textContent=v;if(c)d.children[1].className=c;el.appendChild(d)})}
async function loadStatus(){
  try{const r=await P('/status');const j=await r.json();const ok=j.aiReady==='true';
  $('dot').className='dot'+(ok?' ok':'');
  const list=[['AI provider',j.provider],['AI ready',ok?'Yes':'No — set a key on the PC',ok?'ok':'bad'],['Weather',j.weather||'Auto'],['Wake word',j.wakeWord],['Local-only mode',j.localOnly==='true'?'On':'Off'],['Linked phones',j.pairedPhones]];
  rows($('st'),list);rows($('hs'),list.slice(0,3))}catch{$('st').textContent='PC not reachable.';$('hs').textContent='PC not reachable.'}
}
async function loadSettings(){
  try{const r=await P('/settings');const j=await r.json();
  $('prov').innerHTML='';(j.providers||'').split(',').forEach(p=>{const o=document.createElement('option');o.value=p;o.textContent=p;$('prov').appendChild(o)});
  $('prov').value=j.provider;$('wsrc').value=j.weatherSource;$('wloc').value=j.weatherLocation;$('wurl').value=j.weatherPageUrl;
  $('aiok').textContent=j.aiReady==='true'?'✔ Key loaded on the PC':'✖ No key for this provider on the PC';$('aiok').className=j.aiReady==='true'?'ok':'bad'}catch{toast('PC not reachable')}
}
$('save').onclick=async()=>{try{const r=await P('/settings',{provider:$('prov').value,weatherSource:$('wsrc').value,weatherLocation:$('wloc').value,weatherPageUrl:$('wurl').value});
  if(r.ok){toast('Saved on your PC');loadSettings()}else toast('Could not save')}catch{toast('PC not reachable')}};
function unpair(){sessionStorage.removeItem('t');token=null;location.reload()}
function show(){$('pair').style.display='none';$('nav').style.display='flex';$('stop').style.display='inline-block';loadHistory();go('vchat');loadStatus()}
async function pair(pin){
  const r=await fetch('/pair',{method:'POST',body:JSON.stringify({pin})});
  const j=await r.json();
  if(!r.ok){$('err').textContent=j.error||'Could not connect.';return}
  token=j.token;sessionStorage.setItem('t',token);history.replaceState(null,'',location.pathname);show();
}
async function send(t){
  if(!t)return;go('vchat');add('u',t);const w=add('a','…');
  try{const r=await P('/chat',{message:t});
  const j=await r.json();w.textContent=j.reply||j.error||'No reply.';if(r.status==401)return unpair();speak(w.textContent)}
  catch{w.textContent='Lost connection to your PC.'}
}
$('go').onclick=()=>pair($('pin').value.trim());
$('f').onsubmit=e=>{e.preventDefault();const t=$('t').value.trim();$('t').value='';send(t)};
document.querySelectorAll('.chip').forEach(c=>c.onclick=()=>send(c.textContent));
document.querySelectorAll('[data-ask]').forEach(c=>c.onclick=()=>send(c.dataset.ask));
document.querySelectorAll('nav button').forEach(b=>b.onclick=()=>go(b.dataset.v));
$('stop').onclick=()=>{if(window.speechSynthesis)speechSynthesis.cancel()};
$('rf').onclick=loadStatus;
async function music(action,query){
  try{const r=await P('/music',{action,query});if(r.status==401)return unpair();const j=await r.json();
  $('mmsg').textContent=action&&action!=='now'?(j.message||''):(j.found==='false'||!j.found?(j.message||''):'');
  $('npt').textContent=j.track||'Not playing';$('npa').textContent=j.artist?(j.artist+(j.playing==='true'?'':' (paused)')):'';
  const a=$('npart');if(j.art){a.src=j.art;a.style.display='block'}else a.style.display='none'}catch{$('mmsg').textContent='PC not reachable.'}
}
document.querySelectorAll('[data-m]').forEach(b=>b.onclick=()=>music(b.dataset.m));
$('mgo').onclick=()=>{const q=$('mq').value.trim();if(q)music('search',q)};
$('fm').onclick=()=>{fs=Math.max(12,fs-2);applySettings()};
$('fp').onclick=()=>{fs=Math.min(28,fs+2);applySettings()};
$('tts').onclick=()=>{tts=!tts;applySettings();if(tts)speak('Reading replies aloud.')};
$('clr').onclick=async()=>{if(confirm('Clear this chat?')){await P('/clear');loadHistory()}};
$('unl').onclick=async()=>{if(confirm('Unlink this phone?')){await P('/unlink');unpair()}};
$('perm').onclick=async()=>{
  const out=$('permres');
  if(!window.isSecureContext){
    if(confirm('Location, camera and microphone permissions need the secure link (your browser will show a one-time certificate warning). Open it now?'))location.href='https://'+location.host+'/#t='+token;
    return}
  const res=[];
  const step=async(name,fn)=>{out.textContent='Asking for '+name+'…';try{await fn();res.push(name+': allowed ✔')}catch(e){res.push(name+': blocked ✖')}out.textContent=res.join('  •  ')};
  await step('Location',()=>new Promise((ok,no)=>navigator.geolocation?navigator.geolocation.getCurrentPosition(ok,no,{timeout:15000}):no()));
  await step('Camera',async()=>{const s=await navigator.mediaDevices.getUserMedia({video:true});s.getTracks().forEach(t=>t.stop())});
  await step('Microphone',async()=>{const s=await navigator.mediaDevices.getUserMedia({audio:true});s.getTracks().forEach(t=>t.stop())});
  await step('Notifications',async()=>{if(!window.Notification)throw 0;if(await Notification.requestPermission()!=='granted')throw 0});
  out.textContent=res.join('  •  ')+'. If any are blocked, enable them in your browser site settings.';
};
const SR=window.SpeechRecognition||window.webkitSpeechRecognition;
if(!SR)$('mic').style.display='none';else $('mic').onclick=()=>{const r=new SR();r.lang=navigator.language||'en-US';r.onresult=e=>send(e.results[0][0].transcript);r.onerror=()=>toast('Voice input may need HTTPS on this phone. Type instead.');r.start();toast('Listening…')};
const th=location.hash.match(/t=([0-9A-Fa-f]{64})/);
if(th){token=th[1];sessionStorage.setItem('t',token);history.replaceState(null,'',location.pathname)}
const m=location.hash.match(/pin=(\d{6})/);
if(token)show();else if(m)pair(m[1]);
</script></body></html>
""";
    }
}
