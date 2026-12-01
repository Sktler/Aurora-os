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
body{margin:0;font-family:Segoe UI,system-ui,sans-serif;background:#0B0E14;color:#fff;display:flex;flex-direction:column;height:100vh;height:100dvh;font-size:var(--fs)}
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
#state{font-size:.8em;padding:4px 10px;border-radius:12px;background:#171C28;color:#b8c0d0;display:none}
#state.listening{background:#4FD8E8;color:#0B0E14;animation:pulse 1.2s infinite}
#state.thinking{background:#F0C85C;color:#0B0E14}#state.speaking{background:#6BE675;color:#0B0E14}
@keyframes pulse{0%,100%{box-shadow:0 0 0 0 rgba(79,216,232,.7)}50%{box-shadow:0 0 0 8px rgba(79,216,232,0)}}
#off{display:none;background:#F0745C;color:#0B0E14;text-align:center;padding:6px;font-size:.85em;font-weight:600}
#toast{position:fixed;left:50%;bottom:80px;transform:translateX(-50%);background:#171C28;border:1px solid #4FD8E8;border-radius:10px;padding:10px 16px;display:none}
</style></head><body>
<header><span class="dot" id="dot"></span><h1 id="title">Aurora</h1><span id="state">Idle</span><button class="ib" id="stop" style="display:none">■</button></header>
<div id="off">PC disconnected — reconnecting…</div>
<div id="pair"><p>Scan the QR code on your PC with your phone's camera to connect.</p>
<input id="pin" type="hidden"><button id="go" style="display:none">Connect</button><button id="scan" class="ib" type="button">📷 Scan QR code</button><input id="shot" type="file" accept="image/*" capture="environment" style="display:none"><div id="err"></div>
<video id="cam" playsinline muted style="display:none;width:100%;max-width:360px;margin-top:12px;border-radius:12px"></video></div>

<div class="view" id="vhome">
  <div class="card"><h2>Aurora</h2><div id="hs">Loading…</div></div>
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
  <form id="f"><button type="button" class="ib" id="mic" aria-label="Voice input">♩</button><input type="text" id="t" placeholder="Message Aurora" autocomplete="off"><button aria-label="Send">➤</button></form>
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
    <div class="row"><span>"Hey Aurora" on this phone</span><button class="ib" id="ww">Off</button></div>
    <small id="secnote" style="color:#F0745C"></small>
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
  <button data-v="vdiag"><span>✚</span>Diagnostics</button>
</nav>
<div id="toast"></div>
<script>
const LS=(()=>{try{localStorage.setItem('_','1');return localStorage}catch(e){const m={};return{getItem:k=>k in m?m[k]:null,setItem:(k,v)=>{m[k]=String(v)},removeItem:k=>{delete m[k]}}}})();
let token=LS.getItem('t');
const $=id=>document.getElementById(id);
const P=(p,b)=>fetch(p,{method:'POST',headers:{Authorization:'Bearer '+token},body:JSON.stringify(b||{})});
let fs=+(LS.getItem('fs')||16),tts=LS.getItem('tts')==='1';
function applySettings(){document.documentElement.style.setProperty('--fs',fs+'px');$('tts').textContent=tts?'On':'Off';$('ww').textContent=wake?'On':'Off';LS.setItem('fs',fs);LS.setItem('tts',tts?'1':'0')}
applySettings();
function toast(t){const e=$('toast');e.textContent=t;e.style.display='block';setTimeout(()=>e.style.display='none',2200)}
function add(c,t){const d=document.createElement('div');d.className='m '+c;d.textContent=t;$('log').appendChild(d);$('log').scrollTop=1e9;return d}
let mode='idle',micOn=false,wake=LS.getItem('ww')==='1',rec=null,busy=false,speaking=false;
function setMode(){mode=speaking?'speaking':busy?'thinking':micOn?'listening':'idle';const s=$('state');s.className=mode;
  s.textContent={idle:wake?'Waiting for "Hey Aurora"':'Idle',listening:'Listening…',thinking:'Thinking…',speaking:'Speaking…'}[mode];s.style.display=token?'inline-block':'none'}
function speak(t){if(tts&&window.speechSynthesis){speechSynthesis.cancel();const u=new SpeechSynthesisUtterance(t);u.onstart=()=>{speaking=true;setMode()};u.onend=u.onerror=()=>{speaking=false;setMode()};speechSynthesis.speak(u)}}
async function syncLoop(){
  while(token){
    try{const r=await P('/sync',{listening:micOn||wake,mode});if(r.status===401)return unpair();const j=await r.json();$('off').style.display='none';
      $('dot').className='dot'+(j.aiReady==='true'?' ok':'')}
    catch{$('off').style.display='block';$('dot').className='dot'}
    await new Promise(r=>setTimeout(r,2000));
  }
}
const titles={vhome:'Aurora',vchat:'Chat',vhist:'History',vset:'Settings',vdiag:'Diagnostics'};
function go(v){document.querySelectorAll('.view').forEach(e=>e.classList.toggle('on',e.id===v));
  document.querySelectorAll('nav button').forEach(b=>b.classList.toggle('on',b.dataset.v===v));$('title').textContent=titles[v];
  if(v==='vhist')loadHistory();if(v==='vset')loadSettings();if(v==='vdiag'||v==='vhome')loadStatus();if(v==='vchat')$('log').scrollTop=1e9}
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
function unpair(explicit){LS.removeItem('t');token=null;if(explicit)LS.removeItem('k');location.reload()}
function show(){$('pair').style.display='none';$('nav').style.display='flex';$('stop').style.display='inline-block';loadHistory();go('vchat');loadStatus();setMode();syncLoop();if(wake)startRec()}
async function pair(pin){
  $('err').textContent='Connecting…';
  try{
    const r=await fetch('/pair',{method:'POST',body:JSON.stringify({pin})});
    const j=await r.json();
    if(!r.ok){if(pin.length>=32)LS.removeItem('k');$('err').textContent=(j.error||'Could not connect.')+' Re-scan the QR code on your PC.';return}
    if(pin.length>=32)LS.setItem('k',pin);
    token=j.token;LS.setItem('t',token);history.replaceState(null,'',location.pathname);$('err').textContent='';show();
  }catch(e){$('err').textContent='Cannot reach Aurora on your PC. Make sure Aurora is open with the phone link started, then re-scan the QR code.'}
}
async function send(t){
  if(!t)return;go('vchat');add('u',t);const w=add('a','…');busy=true;setMode();
  try{const r=await P('/chat',{message:t});
  const j=await r.json();w.textContent=j.reply||j.error||'No reply.';if(r.status==401)return unpair();busy=false;setMode();speak(w.textContent)}
  catch{w.textContent='Lost connection to your PC.'}
  busy=false;setMode();
}
$('go').onclick=()=>pair($('pin').value.trim());
const loadQr=async()=>{if(window.jsQR)return;await new Promise(res=>{const e=document.createElement('script');e.src='/jsqr.js';e.onload=res;e.onerror=res;document.head.appendChild(e)})};
const rawToPin=raw=>{const mm=raw.match(/(?:pin|key)=([0-9A-Fa-f]{6,64})/)||raw.match(/^\d{6}$/);return mm?(mm[1]||mm[0]):null};
$('shot').onchange=async()=>{
  const f=$('shot').files[0];if(!f)return;$('err').textContent='Reading QR code…';
  try{
    const bm=await(window.createImageBitmap?createImageBitmap(f):new Promise((ok,no)=>{const im=new Image();im.onload=()=>ok(im);im.onerror=no;im.src=URL.createObjectURL(f)}));const k=Math.min(1,1000/Math.max(bm.width,bm.height));const cv=document.createElement('canvas');cv.width=Math.round(bm.width*k);cv.height=Math.round(bm.height*k);const cx=cv.getContext('2d',{willReadFrequently:true});cx.drawImage(bm,0,0,cv.width,cv.height);
    let raw=null;
    if('BarcodeDetector' in window){try{const r=await new BarcodeDetector({formats:['qr_code']}).detect(cv);if(r.length)raw=r[0].rawValue}catch{}}
    if(!raw){await loadQr();if(window.jsQR){const d=cx.getImageData(0,0,cv.width,cv.height);const q=jsQR(d.data,d.width,d.height);if(q)raw=q.data}}
    const p=raw&&rawToPin(raw);
    if(p){pair(p)}else $('err').textContent='No QR code found. Retake the photo closer, with the whole code in view.';
  }catch(e){$('err').textContent='Could not read that photo. Try again.'}
  $('shot').value='';
};
$('scan').onclick=async()=>{
  const v=$('cam');
  if(!window.isSecureContext||!navigator.mediaDevices){$('shot').click();return}
  try{
    const s=await navigator.mediaDevices.getUserMedia({video:{facingMode:'environment'}});
    v.srcObject=s;v.setAttribute('playsinline','');v.muted=true;v.style.display='block';await v.play();
    $('err').textContent='Point the camera at the QR code on your PC…';
    const stop=()=>{s.getTracks().forEach(t=>t.stop());v.style.display='none'};
    const det='BarcodeDetector' in window?new BarcodeDetector({formats:['qr_code']}):null;
    if(!det)await loadQr();
    if(!det&&!window.jsQR){stop();$('shot').click();return}
    const cv=document.createElement('canvas'),cx=cv.getContext('2d',{willReadFrequently:true});
    const found=raw=>{const p=rawToPin(raw);if(!p)return false;stop();pair(p);return true};
    const tick=async()=>{
      if(v.style.display==='none')return;
      try{
        if(det){const r=await det.detect(v);for(const b of r)if(found(b.rawValue))return}
        else if(v.videoWidth){const k=Math.min(1,800/Math.max(v.videoWidth,v.videoHeight));cv.width=Math.round(v.videoWidth*k);cv.height=Math.round(v.videoHeight*k);cx.drawImage(v,0,0,cv.width,cv.height);const d=cx.getImageData(0,0,cv.width,cv.height);const q=jsQR(d.data,d.width,d.height);if(q&&found(q.data))return}
      }catch{}
      setTimeout(tick,250)};
    tick();
  }catch(e){$('shot').click()}
};
$('f').onsubmit=e=>{e.preventDefault();const t=$('t').value.trim();$('t').value='';send(t)};
document.querySelectorAll('.chip').forEach(c=>c.onclick=()=>send(c.textContent));
document.querySelectorAll('[data-ask]').forEach(c=>c.onclick=()=>send(c.dataset.ask));
document.querySelectorAll('nav button').forEach(b=>b.onclick=()=>go(b.dataset.v));
$('stop').onclick=()=>{if(window.speechSynthesis)speechSynthesis.cancel();speaking=false;setMode()};
$('rf').onclick=loadStatus;
$('fm').onclick=()=>{fs=Math.max(12,fs-2);applySettings()};
$('fp').onclick=()=>{fs=Math.min(28,fs+2);applySettings()};
$('tts').onclick=()=>{tts=!tts;applySettings();if(tts)speak('Reading replies aloud.')};
$('clr').onclick=async()=>{if(confirm('Clear this chat?')){await P('/clear');loadHistory()}};
$('unl').onclick=async()=>{if(confirm('Unlink this phone?')){await P('/unlink');unpair(true)}};
const SR=window.SpeechRecognition||window.webkitSpeechRecognition;
const secure=window.isSecureContext;
if(!secure){const n=$('secnote');n.textContent='Chat works here. For the mic and wake word, ';const a=document.createElement('a');a.href='https://'+location.host+'/#key='+(LS.getItem('k')||'');a.textContent='open the secure link';a.style.color='#4FD8E8';n.appendChild(a);n.appendChild(document.createTextNode(' and accept the certificate warning once.'))}
function startRec(){
  if(!SR||!secure||rec)return;
  const r=new SR();rec=r;r.lang=navigator.language||'en-US';r.continuous=wake;r.interimResults=false;
  r.onstart=()=>{micOn=true;setMode()};
  r.onresult=e=>{for(let i=e.resultIndex;i<e.results.length;i++){if(!e.results[i].isFinal)continue;const t=e.results[i][0].transcript.trim();
    if(wake){const m=t.match(/^(?:hey|hi|okay|ok)[, ]+aurora[,. ]*(.*)$/i);if(m){if(m[1])send(m[1]);else toast('Listening — go ahead');}}
    else send(t)}};
  r.onerror=e=>{if(e.error==='not-allowed'||e.error==='service-not-allowed'){wake=false;LS.setItem('ww','0');applySettings();toast('Mic blocked. Allow microphone access.')}};
  r.onend=()=>{micOn=false;rec=null;setMode();if(wake&&token)setTimeout(startRec,300)};
  try{r.start()}catch{rec=null}
}
if(!SR)$('mic').style.display='none';else $('mic').onclick=()=>{if(!secure)return toast('Voice needs https. Re-scan the QR code.');if(rec){wake=false;rec.stop()}else{wake=false;startRec()}};
$('ww').onclick=()=>{if(!SR||!secure)return toast('Needs https and a supported browser');wake=!wake;LS.setItem('ww',wake?'1':'0');applySettings();if(wake){if(rec)rec.abort();setTimeout(startRec,100)}else if(rec)rec.stop();setMode()};
const m=location.hash.match(/(?:pin|key)=([0-9A-Fa-f]{6,64})/);
if(m){$('pin').value=m[1];pair(m[1])}else if(token)show();else if(LS.getItem('k'))pair(LS.getItem('k'));
</script></body></html>
""";
    }
}
