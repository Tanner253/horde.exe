// A first visit, measured: opens the local web build in a browser profile that has never seen it, so every
// shader is compiled from nothing, and reports how long it loads and where it freezes.
//   node cold.mjs [url] [keepProfileDir]
import { spawn } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
const url = process.argv[2] || 'http://localhost:8123/?probe';
const steps = (process.argv[3] || 'Begin;View:80;wait:4;Report;Spawn:1000;wait:6;Report;Spawn:2500;wait:6;Report;Boom;wait:3;Report;Spectre;wait:4;Report').split(';');
const dir = mkdtempSync(join(tmpdir(), 'horde-cold-'));
const port = 9400 + Math.floor(Math.random() * 200);
const chrome = spawn('C:/Program Files/Google/Chrome/Application/chrome.exe', [`--remote-debugging-port=${port}`, `--user-data-dir=${dir}`, '--no-first-run', '--no-default-browser-check', '--window-size=1920,1080', '--headless=new', '--mute-audio', '--autoplay-policy=no-user-gesture-required', '--disable-background-timer-throttling', '--disable-renderer-backgrounding', 'about:blank'], { stdio: 'ignore' });
const nap = s => new Promise(r => setTimeout(r, s * 1000));
let ws, id = 0; const wait = new Map(), lines = [];
const send = (method, params = {}) => new Promise((res, rej) => { const k = ++id; wait.set(k, res); ws.send(JSON.stringify({ id: k, method, params })); });
const run = async e => { const r = await send('Runtime.evaluate', { expression: e, awaitPromise: true, returnByValue: true }); return r.result?.result?.value ?? r.result?.exceptionDetails?.exception?.description; };
try {
  let page; for (let i = 0; i < 40 && !page; i++) { await nap(0.5); try { page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === 'page'); } catch {} }
  ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
  ws.onmessage = m => { const d = JSON.parse(m.data); if (d.id) { wait.get(d.id)?.(d); wait.delete(d.id); } else if (d.method === 'Runtime.consoleAPICalled') { const s = d.params.args.map(a => a.value ?? a.description ?? '').join(' ').trim(); if (/probe\]|EXCEPTION|rror/.test(s)) lines.push(s.slice(0, 400)); if (/probe\]/.test(s)) console.log(s.slice(0, 400)); } };
  await send('Runtime.enable'); await send('Page.enable'); await send('Emulation.setDeviceMetricsOverride', { width: 1920, height: 1080, deviceScaleFactor: 1, mobile: false });
  await send('Page.addScriptToEvaluateOnNewDocument', { source: `window.P=[];window.F=[];window.T0=performance.now();let last=T0;(function t(){const n=performance.now();if(n-last>250)F.push([Math.round((last-T0)/100)/10,Math.round(n-last)]);last=n;requestAnimationFrame(t)})();
  const G=WebGL2RenderingContext.prototype,src=new Map(),of=new Map();for(const k of ['shaderSource','attachShader','linkProgram','getProgramParameter','getShaderParameter']){const f=G[k];G[k]=function(a,b){const s=performance.now();const r=f.apply(this,arguments);const d=performance.now()-s;if(k==='shaderSource')src.set(a,b);if(k==='attachShader')of.set(a,[...(of.get(a)||[]),b]);if(d>60){const sh=k.includes('Shader')?[a]:of.get(a)||[];P.push([Math.round((s-T0)/100)/10,k,Math.round(d),sh.map(x=>{const t=src.get(x)||'';return (t.includes('_CrowdTint')||t.includes('CrowdProps')||t.includes('_Clips')?'CROWD ':'')+(t.includes('_HordeThermal')?'HT ':'')+(t.includes('_Ripple')?'FXCARD ':'')+(t.includes('gl_InstanceID')?'inst ':'')+t.length}).join(' + ')])}return r}}` });
  const t0 = Date.now(); await send('Page.navigate', { url });
  for (let i = 0; i < 300; i++) { await nap(0.5); if (await run("!!window.game && document.querySelector('#load').style.display === 'none'")) break; }
  console.log('PLAYABLE after', (Date.now() - t0) / 1000, 's'); await nap(3); console.log('freezes while loading [start s, ms]:', JSON.stringify(await run('F.splice(0)')), 'compiles:', JSON.stringify(await run('P.splice(0)')));
  for (const s of steps) { const [m, v] = s.split(':'); if (m === 'wait') { await nap(+v); continue; } if (m === 'shot') { const r = await send('Page.captureScreenshot', { format: 'png' }); writeFileSync(v.replace('~', ':'), Buffer.from(r.result.data, 'base64')); continue; } if (m === 'js') { console.log(await run(v)); continue; }
    await run(v === undefined ? `game.SendMessage('Probe','${m}')` : `game.SendMessage('Probe','${m}','${v}')`); if (m === 'Report') console.log('   freezes', JSON.stringify(await run('F.splice(0)')), '\n   compiles', JSON.stringify(await run('P.splice(0)')).slice(0, 900)); }
  console.log('errors:', [...new Set(lines.filter(l => /EXCEPTION|[Ee]rror/.test(l)))].slice(0, 8));
} finally { try { await send('Browser.close'); } catch {} await nap(1); chrome.kill(); await nap(1); try { rmSync(dir, { recursive: true, force: true }); } catch {} process.exit(0); }
