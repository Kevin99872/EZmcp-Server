// Renders the launch videos with headless Edge. No dependencies.
//   node docs/launch/tools/render-demo.mjs [zh] [en]               video/EZmcp-Server-demo-<lang>.mp4, .srt and chapters
//   node docs/launch/tools/render-demo.mjs --stills=3,20,40 [zh]   single frames, into the temp folder
// EDGE overrides the browser path, DEMO_TMP the folder for throwaway files.
import { createServer } from 'node:http'
import { spawn } from 'node:child_process'
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, extname, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { scenes } from './demo-scenes.js'

const here = dirname(fileURLToPath(import.meta.url)), out = resolve(here, '../video')
const edge = process.env.EDGE || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe'
const tmp = process.env.DEMO_TMP || tmpdir()
const args = process.argv.slice(2), stills = args.find((a) => a.startsWith('--stills='))?.slice(9)
const langs = args.filter((a) => a === 'zh' || a === 'en'); if (!langs.length) langs.push('zh', 'en')
mkdirSync(out, { recursive: true }); mkdirSync(tmp, { recursive: true })

const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.json': 'application/json', '.webp': 'image/webp', '.svg': 'image/svg+xml' }
const waiting = {}
const server = createServer(async (req, res) => {
  const path = new URL(req.url, 'http://localhost').pathname
  try {
    if (req.method === 'POST') {
      const [, name] = path.match(/^\/save\/((?:zh|en)\.mp4|still-(?:zh|en)-[\d.]+\.jpg|(?:done|error)-(?:zh|en))$/) ?? []
      if (!name) return res.writeHead(400).end('bad name')
      const parts = []; for await (const c of req) parts.push(c)
      const body = Buffer.concat(parts), [state, lang] = name.split('-')
      if (state === 'done') waiting[lang].ok()
      else if (state === 'error') waiting[lang].bad(new Error(body.toString()))
      else writeFileSync(name.endsWith('.mp4') ? join(out, `EZmcp-Server-demo-${name}`) : join(tmp, name), body)
      return res.end('ok')
    }
    if (!/^\/(demo\.html|demo-scenes\.js|mp4\.js|icon\.svg|shots\/[a-z-]+\.(webp|json))$/.test(path)) return res.writeHead(404).end()
    const file = path === '/icon.svg' ? resolve(here, '../../../assets/icon.svg') : join(here, path)
    res.writeHead(200, { 'content-type': types[extname(file)] }).end(readFileSync(file))
  } catch (e) { res.writeHead(500).end(String(e)) }
})
await new Promise((ok) => server.listen(0, '127.0.0.1', ok))

async function render(lang) {
  const profile = mkdtempSync(join(tmp, `ezmcp-demo-${lang}-`))
  const url = `http://127.0.0.1:${server.address().port}/demo.html?lang=${lang}${stills ? `&stills=${stills}` : ''}`
  const p = spawn(edge, ['--headless=new', '--no-first-run', `--user-data-dir=${profile}`, '--window-size=1920,1080', url], { stdio: 'ignore' })
  let timer
  try {
    await new Promise((ok, bad) => {
      waiting[lang] = { ok, bad }; p.on('error', bad)
      timer = setTimeout(() => bad(new Error('timed out after 5 minutes')), 300000)
    })
  } finally {
    clearTimeout(timer); p.kill()
    try { rmSync(profile, { recursive: true, force: true, maxRetries: 10, retryDelay: 300 }) } catch {}
  }
  if (stills) return
  // subtitles and YouTube chapters come from the same script as the picture
  const i = lang === 'zh' ? 0 : 1, pad = (n, w = 2) => String(n).padStart(w, '0')
  const stamp = (t) => `${pad(Math.floor(t / 3600))}:${pad(Math.floor(t / 60) % 60)}:${pad(Math.floor(t % 60))},${pad(Math.round(t % 1 * 1000), 3)}`
  let at = 0; const srt = [], chapters = []
  for (const s of scenes) {
    const say = s.text?.[i] ?? [s.title[i], ...(s.kind === 'hook' ? s.lines.map((l) => l[i]) : [s.url])].join('\n')
    srt.push(`${srt.length + 1}\n${stamp(at)} --> ${stamp(at + s.sec - .1)}\n${say}\n`)
    if (s.chapter) chapters.push(`${Math.floor(at / 60)}:${pad(Math.floor(at % 60))} ${s.chapter[i]}`)
    at += s.sec
  }
  writeFileSync(join(out, `EZmcp-Server-demo-${lang}.srt`), srt.join('\n'))
  writeFileSync(join(out, `chapters-${lang}.txt`), chapters.join('\n') + '\n')
}
const t0 = Date.now(), results = await Promise.allSettled(langs.map(render))
results.forEach((r, i) => { if (r.status === 'rejected') { console.error(`${langs[i]}: ${r.reason.message}`); process.exitCode = 1 } })
console.log(`${langs.join(', ')}: ${((Date.now() - t0) / 1000).toFixed(0)} s`)
server.close(); server.closeAllConnections()
