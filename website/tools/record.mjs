// Regenerates the guide videos: `node tools/record.mjs`, open http://localhost:5199 and keep the tab visible.
// The page draws the screenshots in public/shots on a canvas, records them with MediaRecorder
// and posts public/videos/<id>-<lang>.webm and .jpg back to this server.
import { createServer } from 'node:http'
import { readFile, writeFile, mkdir } from 'node:fs/promises'
import { join, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = dirname(fileURLToPath(import.meta.url))
const pub = join(root, '..', 'public')
await mkdir(join(pub, 'videos'), { recursive: true })

createServer(async (req, res) => {
  const path = new URL(req.url, 'http://localhost').pathname
  try {
    if (req.method === 'POST') {
      const name = path.match(/^\/save\/((quick|deploy|cli)-(zh|en)\.(webm|jpg))$/)?.[1]
      if (!name) return res.writeHead(400).end()
      const chunks = []
      for await (const c of req) chunks.push(c)
      await writeFile(join(pub, 'videos', name), Buffer.concat(chunks))
      return res.end('ok')
    }
    const shot = path.match(/^\/shots\/((?:en\/)?[a-z]+\.png)$/)?.[1]
    if (shot) return res.writeHead(200, { 'content-type': 'image/png' }).end(await readFile(join(pub, 'shots', shot)))
    const file = path === '/scenes.js' ? 'scenes.js' : 'record.html'
    const type = file.endsWith('.js') ? 'text/javascript' : 'text/html'
    res.writeHead(200, { 'content-type': `${type}; charset=utf-8` }).end(await readFile(join(root, file)))
  } catch (e) {
    res.writeHead(500).end(String(e))
  }
}).listen(5199, '127.0.0.1', () => console.log('recorder on http://localhost:5199'))
