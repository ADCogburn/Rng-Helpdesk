// Serves web/dist and forwards /api/* (prefix stripped) to the API, like the production Worker
// and the Vite dev proxy. Used only by the PR preview workflow. No dependencies.
// Usage: node serve.mjs <dist dir> <port> <api port>
import { createServer, request } from 'node:http'
import { createReadStream, existsSync, statSync } from 'node:fs'
import { extname, join, normalize, resolve } from 'node:path'

const [dist, port, apiPort] = [resolve(process.argv[2]), Number(process.argv[3]), Number(process.argv[4])]
const types = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json',
  '.svg': 'image/svg+xml', '.png': 'image/png', '.jpg': 'image/jpeg', '.ico': 'image/x-icon',
  '.webp': 'image/webp', '.woff2': 'font/woff2', '.map': 'application/json',
}

createServer((req, res) => {
  if (req.url === '/api' || req.url?.startsWith('/api/')) {
    const upstream = request(
      { host: '127.0.0.1', port: apiPort, method: req.method, path: req.url.slice(4) || '/', headers: { ...req.headers, host: `127.0.0.1:${apiPort}` } },
      (r) => {
        res.writeHead(r.statusCode ?? 502, r.headers)
        r.pipe(res)
      },
    )
    upstream.on('error', () => {
      res.writeHead(502).end('API not reachable')
    })
    req.pipe(upstream)
    return
  }
  const path = normalize(decodeURIComponent(new URL(req.url, 'http://x').pathname))
  let file = join(dist, path)
  if (!file.startsWith(dist) || !existsSync(file) || statSync(file).isDirectory()) file = join(dist, 'index.html')
  res.writeHead(200, { 'content-type': types[extname(file)] ?? 'application/octet-stream' })
  createReadStream(file).pipe(res)
}).listen(port, '127.0.0.1', () => console.log(`Preview server on http://127.0.0.1:${port}`))
