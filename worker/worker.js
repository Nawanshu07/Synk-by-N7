import { DurableObject } from 'cloudflare:workers'

const id = /^[a-zA-Z0-9_-]{43}$/
const json = (status, data = {}) => Response.json(data, {status, headers:{'cache-control':'no-store'}})
const validBox = (box, max) => typeof box === 'string' && box.length <= max && /^[a-zA-Z0-9_-]{40,}$/.test(box)

export default {
  async fetch(req, env) {
    const path = new URL(req.url).pathname
    if (req.headers.has('origin')) return json(403)
    if (path === '/healthz' && req.method === 'GET') return json(200,{ok:true})
    if (path === '/host' && req.headers.get('upgrade')?.toLowerCase() === 'websocket') {
      const owner = req.headers.get('x-synk-owner')
      const epoch = req.headers.get('x-synk-epoch')
      if (!id.test(owner) || !id.test(epoch)) return json(400)
      const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(owner))
      const channel = btoa(String.fromCharCode(...new Uint8Array(digest))).replaceAll('+','-').replaceAll('/','_').slice(0,43)
      return env.CHANNELS.getByName(channel).fetch(req)
    }
    if (path !== '/exchange' || req.method !== 'POST') return json(404)
    if (req.headers.get('content-type') !== 'application/json') return json(415)
    if (!req.headers.has('content-length') || Number(req.headers.get('content-length')) > 410000) return json(413)
    const data = await req.json().catch(()=>null)
    if (typeof data?.channel !== 'string' || !id.test(data.channel)) return json(400)
    return env.CHANNELS.getByName(data.channel).fetch(req.url,{method:'POST',body:JSON.stringify(data)})
  }
}

// Each paired PC gets a hibernatable socket. No storage, alarms or idle timers.
export class Channel extends DurableObject {
  pending = new Map()
  async fetch(req) {
    if (req.method === 'GET') {
      const pair = new WebSocketPair()
      const ws = pair[1]
      for (const old of this.ctx.getWebSockets()) this.drop(old)
      this.ctx.acceptWebSocket(ws)
      ws.serializeAttachment({epoch:req.headers.get('x-synk-epoch')})
      ws.send(JSON.stringify({ready:true}))
      return new Response(null,{status:101,webSocket:pair[0]})
    }
    const { epoch, box } = await req.json()
    const ws = this.ctx.getWebSockets().find(s=>s.readyState===1)
    if (!ws) return json(503)
    const session = ws.deserializeAttachment()
    if (epoch !== session.epoch) return json(409,session)
    if (!validBox(box,409600)) return json(400)
    if (this.pending.size >= 12) return json(429)
    const request = crypto.randomUUID()
    return new Promise(resolve => {
      const timer = setTimeout(()=>finish(504),30000)
      const finish = (status,data) => {
        clearTimeout(timer)
        this.pending.delete(request)
        resolve(json(status,data))
      }
      this.pending.set(request,{ws,finish})
      try { ws.send(JSON.stringify({request,box})) } catch { finish(503) }
    })
  }
  webSocketMessage(ws, raw) {
    if (typeof raw !== 'string' || raw.length > 4200000) return this.drop(ws)
    let msg
    try { msg = JSON.parse(raw) } catch { return this.drop(ws) }
    if (msg?.retire) return this.drop(ws)
    const pending = this.pending.get(msg?.request)
    if (pending?.ws !== ws) return
    if (validBox(msg.box,4194304)) pending.finish(200,{box:msg.box})
    else pending.finish(400)
  }
  drop(ws) {
    for (const p of this.pending.values()) if (p.ws === ws) p.finish(503)
    try { ws.close(1000) } catch {}
  }
  webSocketClose(ws) { this.drop(ws) }
  webSocketError(ws) { this.drop(ws) }
}
