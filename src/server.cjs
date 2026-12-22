'use strict'
const http = require('node:http'),
  fs = require('node:fs'),
  path = require('node:path'),
  crypto = require('node:crypto')
const { execFile } = require('node:child_process')
const QR = require('qrcode')
const relayClient = require('./relay-client.cjs')
const { pcTerminal, deviceKey } = require('./pc-terminal.cjs')
const { starter, kinds, commands, phoneSteps } = require('./model')
const secret = () => crypto.randomBytes(32).toString('base64url')
const digest = (s) => crypto.createHash('sha256').update(s).digest('hex')
const assert = (ok, msg = 'Invalid request', status = 400) => {
  if (!ok) throw Object.assign(Error(msg), { status })
}
const id = (s) =>
  typeof s === 'string' && /^[a-z0-9-]{1,48}$/i.test(s) && !Object.hasOwn(Object.prototype, s)
const valid = (s, n) => typeof s === 'string' && s.length <= n
const isCustom = n => n.kind === 'cmd' && n.value.startsWith('custom:')
function validFlows(flows, previous = []) {
  assert(Array.isArray(flows) && flows.length <= 30, 'Keep up to 30 workflows.')
  const ids = new Set()
  for (const f of flows) {
    assert(f && id(f.id) && !ids.has(f.id) && valid(f.title, 55) && f.title.trim())
    ids.add(f.id)
    assert(
      Array.isArray(f.nodes) && f.nodes.length <= 40 && f.nodes[0]?.kind === 'start',
      'Use one trigger and up to 39 actions.',
    )
    assert(Array.isArray(f.edges) && f.edges.length < f.nodes.length)
    const nodes = new Set(),
      parent = new Map()
    for (const [i, n] of f.nodes.entries()) {
      assert(
        n &&
          id(n.id) &&
          !nodes.has(n.id) &&
          typeof n.kind === 'string' &&
          Object.hasOwn(kinds, n.kind) &&
          (i === 0 || n.kind !== 'start'),
      )
      nodes.add(n.id)
      assert([n.x, n.y].every((x) => Number.isFinite(x) && Math.abs(x) < 100000) && valid(n.value, 500))
      if (n.kind === 'script') assert(n.value.trim(), 'Choose a script before adding this step.')
      if (n.kind === 'browser') assert(phoneSteps(n.value), 'Invalid phone script.')
      if (isCustom(n)) assert(n.value.slice(7).trim() && !/[\x00-\x1f\x7f\u202a-\u202e\u2066-\u2069]/.test(n.value), 'Use one line of CMD text.')
      else if (n.kind === 'cmd') assert(Object.hasOwn(commands,n.value) ||
        previous.find(old => old.id===f.id)?.nodes.some(old => old.id===n.id && old.kind==='cmd' && old.value===n.value),
        'Choose a current Windows action.')
      if (n.kind === 'start') assert(n.value === '' || n.value === 'mobile')
      if (n.kind === 'wait') assert(Number.isInteger(+n.value) && +n.value >= 1 && +n.value <= 60)
    }
    for (const edge of f.edges) {
      assert(Array.isArray(edge) && edge.length === 2)
      const [a, b] = edge
      assert(nodes.has(a) && nodes.has(b) && !parent.has(b) && b !== f.nodes[0].id)
      parent.set(b, a)
      let x = a
      while (x) {
        assert(x !== b, 'Loop detected')
        x = parent.get(x)
      }
    }
  }
  assert(
    Buffer.byteLength(JSON.stringify(flows)) <= 250000,
    'Workspace is full. Remove unused workflows.',
  )
  return flows.map((f) => ({
    id: f.id,
    title: f.title,
    edges: f.edges,
    nodes: f.nodes.map(({ id, kind, x, y, value }) => ({ id, kind, x, y, value })),
  }))
}
const win = path.join(process.env.SystemRoot, 'System32')
// Fixed Windows actions. Phone requests supply only a catalog ID.
const mediaKey = code =>
  "Add-Type -Namespace Synk -Name Audio -MemberDefinition '[System.Runtime.InteropServices.DllImport(\"user32.dll\")] public static extern void keybd_event(byte key, byte scan, uint flags, System.UIntPtr extra);'; " +
  '[Synk.Audio]::keybd_event('+code+',0,0,[UIntPtr]::Zero); [Synk.Audio]::keybd_event('+code+',0,2,[UIntPtr]::Zero); "Media key sent"'
const documents = "$docs=[Environment]::GetFolderPath('MyDocuments'); "
const downloads = "$folder=(New-Object -ComObject Shell.Application).NameSpace('shell:Downloads').Self.Path; "
const metrics = {
  media: mediaKey(179), quieter: mediaKey(174), louder: mediaKey(175), mute: mediaKey(173),
  downloads: downloads + "Invoke-Item -LiteralPath $folder; 'Opened Downloads on the PC'",
  workspace: documents + "$dir=Join-Path $docs (Get-Date -Format yyyy-MM-dd); [IO.Directory]::CreateDirectory($dir) | Out-Null; Invoke-Item -LiteralPath $dir; $dir",
  large: downloads + "$files=Get-ChildItem -LiteralPath $folder -File | Sort-Object Length -Descending | Select-Object -First 5; if(!$files){'Downloads is empty'}; $files | ForEach-Object {'{0:N1} MB  {1}' -f ($_.Length/1MB),$_.Name}",
  snip: "Start-Process 'ms-screenclip:'; 'Select an area on your PC'",
  startup: "Start-Process 'ms-settings:startupapps'; 'Opened Startup Apps on the PC'",
  sound: "Start-Process 'ms-settings:sound'; 'Choose the audio device on your PC'",
  report: documents + "$file=Join-Path $docs ('Battery-'+(Get-Date -Format yyyyMMdd-HHmmss-fff)+'.html'); & powercfg.exe /batteryreport /output $file; if($LASTEXITCODE){throw 'Battery report unavailable'}",
  rebootcheck: "if((Test-Path 'HKLM:/SOFTWARE/Microsoft/Windows/CurrentVersion/WindowsUpdate/Auto Update/RebootRequired') -or (Test-Path 'HKLM:/SOFTWARE/Microsoft/Windows/CurrentVersion/Component Based Servicing/RebootPending')){'Windows Update: restart pending'}else{'Windows Update: no pending restart flag'}",
  // Compatibility for previously saved workflow nodes only.
  disk: "Get-PSDrive -PSProvider FileSystem | Select-Object Name,@{Name='Free GB';Expression={[math]::Round($_.Free/1GB,1)}} | Format-Table -AutoSize",
  battery:
    "$b=Get-CimInstance Win32_Battery; if($b){$b.EstimatedChargeRemaining.ToString()+'%'}else{'No battery detected'}",
  uptime:
    "(New-TimeSpan -Start (Get-CimInstance Win32_OperatingSystem).LastBootUpTime).ToString('d\\d\\ hh\\:mm\\:ss')",
  memory:
    "[math]::Round((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1MB,2).ToString()+' GB available'",
  cpu: "(Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average.ToString()+'% CPU'",
  tasks:
    "Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 8 Name,@{Name='MB';Expression={[math]::Round($_.WorkingSet64/1MB)}} | Format-Table -AutoSize",
}
const presets = {
  ipconfig: 'ipconfig.exe',
  wifi: 'netsh.exe wlan show interfaces',
  ver: 'ver',
  hostname: 'hostname.exe',
  whoami: 'whoami.exe',
  time: 'time /t',
  date: 'date /t',
}
function execute(file, args) {
  return new Promise((resolve, reject) =>
    execFile(
      path.join(win, file),
      args,
      { timeout: 30000, maxBuffer: 65536, windowsHide: true, cwd: win },
      (e, out, stderr) => {
        if (e)
          return reject(
            Error((stderr || 'Command failed or exceeded 30 seconds or 64 KB.').slice(0, 1200)),
          )
        resolve(out.trim().slice(0, 1800) || 'Completed')
      },
    ).stdin.end(),
  )
}
function scriptHash(file) {
  assert(
    valid(file, 240) && /^[a-z]:\\[a-z0-9 ._\\-]+\.(bat|cmd)$/i.test(file) && !file.includes('..'),
    'Use a local .cmd or .bat path with letters, numbers, spaces, hyphens or underscores.',
  )
  try {
    assert(fs.statSync(file).size < 1048576)
    return digest(fs.readFileSync(file))
  } catch {
    assert(false, 'Could not read the script. Check its path and size (under 1 MB).')
  }
}
function createHub(
  dir,
  web,
  port = 47831,
  requestShutdown = () => execute('shutdown.exe', ['/s', '/t', '0']),
  dispatch = () => {},
) {
  fs.mkdirSync(dir, { recursive: true })
  const file = path.join(dir, 'workspace.json')
  const db = fs.existsSync(file)
    ? JSON.parse(fs.readFileSync(file, 'utf8'))
    : { rev: 1, flows: [starter], runs: [], scripts: [], pc: [], phone: [], power: false }
  // Old builds saved empty script placeholders. Never silently bypass a missing step.
  for (const flow of db.flows) {
    const empty = new Set(flow.nodes.filter(n=>n.kind==='script' && !n.value.trim()).map(n=>n.id))
    if (!empty.size) continue
    flow.nodes = flow.nodes.filter(n=>!empty.has(n.id))
    flow.edges = flow.edges.filter(([a,b])=>!empty.has(a) && !empty.has(b))
    db.rev++
  }
  for (const r of db.runs) if (r.status === 'Running') r.status = 'Interrupted'
  let change = 0,
    job = null
  const save = () => {
    change++
    fs.writeFileSync(file + '.new', JSON.stringify(db))
    fs.renameSync(file + '.new', file)
  }
  save()
  const pcKey = secret(),
    session = crypto.randomUUID()
  let invite,
    seq = 0,
    seen = 0,
    active = null,
    shutdown = 0,
    timer,
    author
  let lan, relay, expiry, binding = false, closed = false
  function startRelay(pair) {
    relay = relayClient.connect(pair, action, () => change++)
  }
  const terminal = pcTerminal(db, () => change++)
  const addresses = () =>
    Object.entries(require('node:os').networkInterfaces())
      .flatMap(([name, list]) =>
        list
          .filter(
            (x) =>
              x.family === 'IPv4' &&
              !x.internal &&
              /^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)/.test(
                x.address,
              ),
          )
          .map((x) => ({ name, ip: x.address,
            internet: /tailscale/i.test(name) && /^100\./.test(x.address) })),
      )
      .sort((a, b) => Number(/wi-?fi/i.test(b.name)) - Number(/wi-?fi/i.test(a.name)))
  function stopLan() {
    change++
    relay?.stop()
    relay = null
    terminal.stop()
    clearTimeout(expiry)
    if (lan) {
      lan.close()
      lan.closeIdleConnections()
      lan = null
    }
  }
  async function startLan(ip) {
    assert(!binding && !closed, 'Connection is starting. Try again shortly.')
    binding = true
    try { return await bindLan(ip) } finally { binding = false }
  }
  async function bindLan(ip) {
    stopLan()
    const file = path.join(dir, 'phone-tls.json')
    let keys = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')) : null
    if (keys?.ip !== ip || Date.parse(new crypto.X509Certificate(keys.cert).validTo) <= Date.now()) {
      const result = await require('selfsigned').generate([{ name: 'commonName', value: 'Synk' }], {
        keySize: 2048,
        algorithm: 'sha256',
        days: 365,
        extensions: [{ name: 'subjectAltName', altNames: [{ type: 7, ip }] }],
      })
      keys = { ip, cert: result.cert, key: result.private }
      fs.writeFileSync(file, JSON.stringify(keys))
    }
    const listener = require('node:https').createServer({ ...keys, minVersion: 'TLSv1.2' }, handle)
    await new Promise((ok, fail) => {
      listener.once('error', fail)
      listener.listen(47832, ip, ok)
    })
    if (closed || !addresses().some(x => x.ip === ip)) {
      listener.close()
      throw Error('Network changed')
    }
    listener.on('error', () => { if (lan === listener) stopLan() })
    lan = listener
    change++
    return digest(new crypto.X509Certificate(keys.cert).raw)
  }
  let mobileFlows = [], mobileRun = null, lastStart = 0
  function desktopUpdate(packet) {
    if (Array.isArray(packet.available)) mobileFlows = packet.available
    else if (mobileRun && packet.request === mobileRun.request) {
      mobileRun.status = packet.status
      mobileRun.running = false
    } else return
    change++
  }
  const flowKey = f => digest(JSON.stringify([
    f.id, f.nodes.map(n=>[n.id,n.kind,n.value,n.kind==='script'?db.scripts.find(s=>s.name===n.value)?.hash:null]), f.edges
  ]))
  db.commandGrants ||= []
  const approved = f => db.commandGrants.includes(flowKey(f))
  const stamp = () => session + '-' + change + '-' + (Date.now() - seen < 5500)
  const state = (pc) => ({
    session,
    stamp: stamp(),
    job: !pc && job ? { id: job.id, lines: job.lines } : null,
    seq: ++seq,
    rev: db.rev,
    author,
    flows: db.flows,
    eventKeys: Object.fromEntries(db.flows.map(f => [f.id,flowKey(f)])),
    commandApprovals: db.flows.filter(f=>f.nodes.some(isCustom) && approved(f)).map(f=>f.id),
    mobileFlows, mobileRun,
    runs: db.runs,
    messages: pc ? db.pc : db.phone,
    pc,
    paired: !!db.pair,
    cmd: terminal.status(pc),
    online: !!db.pair && Date.now() - seen < 5500,
    power: db.power,
    scripts: db.scripts.map((s) => s.name),
    shutdown,
    lanIp: pc ? db.lanIp : undefined,
    internet: !!db.internet,
    viaRelay: !!db.relay,
    paused: pc && !!db.relay?.paused,
    listening: pc && (!!lan?.listening || !!relay?.ready),
    addresses: pc ? addresses() : undefined,
    url: pc ? db.url : undefined,
  })
  function send(device, text, buzz, r) {
    const entry = { id: crypto.randomUUID(), text, time: Date.now(), buzz, from: r.title }
    db[device].unshift(entry)
    db[device].length = Math.min(40, db[device].length)
  }
  function cancel() {
    clearTimeout(timer)
    shutdown = 0
  }
  async function run(flow, r, pc, confirmed) {
    async function visit(n, input) {
      if (active !== r || r.cancelled) throw Error('Run stopped.')
      change++
      r.steps[n.id] = 'live'
      const output = n.value.replaceAll('{{output}}', () => input).slice(0, 1800)
      let skipped = false
      let result = input,
        detail = ''
      switch (n.kind) {
        case 'start':
          detail = 'Started on ' + r.by
          break
        case 'cmd':
          if (isCustom(n)) {
            assert(approved(flow), 'Command permission changed. Review it on the PC.',403)
            result = detail = await execute('cmd.exe', ['/d','/c',n.value.slice(7)])
            break
          }
          assert(Object.hasOwn(metrics,n.value) || Object.hasOwn(presets,n.value), 'Choose a Windows action.')
          result = detail = Object.hasOwn(metrics, n.value)
            ? await execute('WindowsPowerShell/v1.0/powershell.exe', [
                '-NoProfile',
                '-NonInteractive',
                '-Command',
                "$ErrorActionPreference='Stop'; " + metrics[n.value],
              ])
            : await execute('cmd.exe', ['/d', '/c', presets[n.value]])
          break
        case 'script': {
          const s = db.scripts.find((s) => s.name === n.value)
          assert(s, 'Select an approved script on the PC.')
          assert(scriptHash(s.file) === s.hash, 'Script changed. Revoke and approve it again on the PC.')
          result = detail = await execute('cmd.exe', ['/d', '/c', s.file])
          break
        }
        case 'wait':
          await new Promise((resolve) => setTimeout(resolve, Number(n.value) * 1000))
          detail = 'Waited ' + n.value + 's'
          break
        case 'desktop':
          send('pc', output, false, r)
          detail = 'Sent to PC inbox'
          break
        case 'browser': {
          assert(
            db.pair && Date.now() - seen < 5500,
            'Open the paired phone browser to run this script.',
          )
          result = detail = await new Promise((resolve, reject) => {
            const expire = setTimeout(() => {
              job = null
              change++
              reject(Error('No phone response. Keep the phone page open.'))
            }, 10000)
            job = {
              id: crypto.randomUUID(),
              lines: phoneSteps(n.value),
              finish: (text) => {
                clearTimeout(expire)
                job = null
                change++
                if (text) resolve(text)
                else reject(Error('Phone disconnected.'))
              },
            }
          })
          break
        }
        case 'phone':
        case 'buzz':
          if (!db.pair) {
            skipped = true
            detail = 'Skipped · pair a phone in Devices'
            break
          }
          send('phone', n.kind === 'buzz' ? 'Vibration requested' : output, n.kind === 'buzz', r)
            detail = Date.now() - seen < 5500 ? 'Sent to phone' : 'Phone offline'
          break
        case 'log':
          detail = output || 'Empty entry'
          break
        case 'power':
          assert(confirmed && (pc || db.power), 'Shutdown permission required.')
          assert(!shutdown, 'Shutdown already scheduled.')
          shutdown = Date.now() + 60000
          timer = setTimeout(async () => {
            shutdown = 0
            change++
            try {
              await requestShutdown()
            } catch {
              r.status = 'Failed'
              r.lines.push({ name: 'Shutdown', text: 'Windows declined shutdown.' })
              save()
            }
          }, 60000)
          detail = 'Shutdown requested in 60 seconds. Cancel in Commands.'
          break
      }
      if (active !== r || r.cancelled) throw Error('Run stopped.')
      r.lines.push({ name: kinds[n.kind][0], text: detail })
      r.steps[n.id] = skipped ? 'skipped' : 'done'
      for (const [a, b] of flow.edges)
        if (a === n.id)
          await visit(
            flow.nodes.find((x) => x.id === b),
            result,
          )
    }
    try {
      await visit(flow.nodes[0], '')
      r.status = 'Completed'
    } catch (e) {
      r.status = 'Failed'
      r.lines.push({ name: 'Stopped', text: e.message })
      for (const k in r.steps) if (r.steps[k] === 'live') r.steps[k] = 'failed'
    } finally {
      if (active === r) active = null
      save()
    }
  }
  function launch(p, pc) {
    assert(!active, 'A workflow is already running.')
    assert(p.rev === db.rev, 'Workflow changed. Review it and try again.', 409)
    let flow = db.flows.find((f) => f.id === p.flow)
    if (!flow) {
      assert(['cmd', 'power', 'script'].includes(p.action) && valid(p.value || '', 32))
      if (p.action === 'cmd') assert(typeof p.value === 'string' && Object.hasOwn(commands, p.value))
      flow = {
        title:
          p.action === 'cmd'
            ? commands[p.value]
            : p.action === 'script'
              ? 'Script · ' + p.value
              : 'Shut down PC',
        edges: [],
        nodes: [{ id: 'direct', kind: p.action, value: p.value || '' }],
      }
    } else assert(flow.edges.length === flow.nodes.length - 1, 'Connect every node before running.')
    if (flow.nodes.some(isCustom)) assert(approved(flow), 'Approve this workflow in Devices on your PC.',403)
    const power = flow.nodes.filter((x) => x.kind === 'power')
    if (power.length) {
      assert(
        power.length === 1 && flow.edges.every((e) => e[0] !== power[0].id),
        'Use a single shutdown node at the end of a branch.',
      )
      assert(
        p.confirmed === true && (pc || db.power),
        'Confirm shutdown and enable phone access on the PC first.',
        403,
      )
    }
    for (const n of flow.nodes)
      if (n.kind === 'script')
        assert(
          db.scripts.some((s) => s.name === n.value),
          'Choose an approved script before running.',
        )
    const r = {
      time: Date.now(),
      id: crypto.randomUUID(),
      flow: flow.id,
      flowKey: flow.id ? flowKey(flow) : undefined,
      title: flow.title,
      rev: db.rev,
      by: pc ? 'PC' : 'Phone',
      steps: {},
      lines: [],
      status: 'Running',
    }
    db.runs.unshift(r)
    db.runs.length = Math.min(db.runs.length, 30)
    active = r
    save()
    run(flow, r, pc, p.confirmed).catch((e) => console.error(e.message))
  }
  async function action(name, p, auth, local, android, remote = false) {
    if (name === 'pair') {
      assert(
        invite &&
          !!invite.relay === remote &&
          Date.now() < invite.until &&
          typeof p.code === 'string' &&
          invite.code === p.code &&
          !db.pair,
        'Invalid or expired code. Scan a new QR code.',
        401,
      )
      const token = secret()
      db.cmdKey = android && (invite.ip || remote) && p.cmdKey ? deviceKey(p.cmdKey) : null
      db.relay = invite.relay
      db.cmdGrant = null
      db.lanIp = invite.ip
      db.internet = !!invite.internet
      invite = null
      clearTimeout(expiry)
      db.commandGrants = []
      db.pair = digest(token)
      db.power = false
      seen = Date.now()
      db.phone = []
      save()
      return { token, cmd: !!db.cmdKey }
    }
    const pc = local && auth === pcKey
    assert(pc || (db.pair && !!db.relay === remote && !db.relay?.paused && digest(auth) === db.pair), 'Pair this device first.', 401)
    if (!pc) seen = Date.now()
    if (name === 'cmdaccess') {
      assert(pc, 'Only this PC can approve CMD.', 403)
      if (p.allow) assert(Date.now()-seen < 5500, 'Reconnect the phone to approve CMD.')
      terminal.approve(p)
      try { save() } catch (error) { db.cmdGrant=null; throw error }
      return state(true)
    }
    if (name.startsWith('cmd')) {
      assert(android && !pc, 'Use the paired Android connection.', 403)
      return terminal.handle(name,p)
    }
    if (name === 'mobile') {
      assert(!pc && db.pair, 'Only the paired phone can start a mobile trigger.', 403)
      const item = mobileFlows.find(x => x.id === p.id)
      assert(item && Object.keys(p).length === 1, 'Workflow unavailable. Refresh CMD.', 409)
      assert(!mobileRun?.running && Date.now() - lastStart > 1500, 'Wait for the current request to finish.', 429)
      lastStart = Date.now()
      mobileRun = { name: item.name, request: secret(), running: true, status: 'Running…' }
      change++
      dispatch(item.id, mobileRun.request)
      return state(pc)
    }
    if (name === 'sshinfo') {
      // Only the paired PC's public host keys, never private keys or account credentials.
      const root = path.join(process.env.ProgramData || 'C:\\ProgramData', 'ssh')
      const keys = []
      for (const kind of ['ecdsa', 'rsa']) {
        try {
          const [type, key] = fs.readFileSync(path.join(root, 'ssh_host_' + kind + '_key.pub'), 'utf8').trim().split(/\s+/)
          if (['ecdsa-sha2-nistp256', 'ssh-rsa'].includes(type) && /^[A-Za-z0-9+/]+=*$/.test(key)) keys.push(type+' '+key)
        } catch {}
      }
      return { host: require('node:os').hostname(), keys, installed: fs.existsSync(path.join(win, 'OpenSSH', 'sshd.exe')) }
    }
    if (name === 'desktop-notify') {
      assert(pc, 'Only the desktop can send automation notifications.', 403)
      assert(db.pair && valid(p.text, 1800) && p.text, 'Pair a phone before sending notifications.')
      send('phone', p.text, false, { title: 'Windows automation' })
      save()
      return { ok: true }
    }
    if (name === 'state') return p.stamp === stamp() ? { unchanged: true } : state(pc)
    if (name === 'result') {
      assert(!pc && job && job.id === p.id && valid(p.text, 500) && p.text, 'Request expired.')
      job.finish(p.text)
      return { ok: true }
    }
    if (name === 'save') {
      assert(p.rev === db.rev, 'Another device edited this workspace. Latest changes loaded.', 409)
      const flows = validFlows(p.flows, db.flows)
      for (const f of flows) for (const n of f.nodes) if(n.kind==='script')
        assert((pc && p.script?.name===n.value) || db.scripts.some(s=>s.name===n.value) || db.flows.find(old=>old.id===f.id)?.nodes.some(old=>old.id===n.id && old.kind==='script' && old.value===n.value),'Select an available script.')
      if (p.script) {
        assert(pc, 'Only the PC can select a local script.', 403)
        const { file, name } = p.script
        assert(valid(name,32) && name && name.trim() === name && flows.some(f => f.nodes.some(n => n.kind === 'script' && n.value === name)), 'Invalid script name.')
        const hash = scriptHash(file)
        const existing = db.scripts.find(s => s.name === name)
        if (existing) assert(existing.file === file && existing.hash === hash, 'Name already in use. Choose another name.')
        else {
          assert(db.scripts.length < 30, 'Remove an unused script in Commands first.')
          db.scripts.push({ name, file, hash })
        }
      }
      db.flows = flows
      db.commandGrants = flows.filter(approved).map(flowKey)
      db.rev++
      author = pc ? 'pc' : 'phone'
    } else if (name === 'run') launch(p, pc)
    else if (name === 'unpair') {
      mobileRun = null
      db.commandGrants = []
      db.pair = null
      db.cmdKey = db.cmdGrant = null
      delete db.lanIp
      delete db.internet
      delete db.relay
      stopLan()
      db.phone = []
      db.power = false
      invite = null
      seen = 0
      cancel()
      job?.finish(null)
      if (active?.by === 'Phone') active.cancelled = true
    } else if (name === 'cancel') {
      cancel()
    } else {
      assert(pc, 'Only the PC can change permissions.', 403)
      if (name === 'workflow-command') {
        const flow = db.flows.find(f=>f.id === p.flow)
        assert(flow && flow.nodes.some(isCustom) && flowKey(flow) === p.key,'Workflow changed. Review the latest command.',409)
        db.commandGrants = db.commandGrants.filter(k=>k!==p.key)
        if (p.allow === true) db.commandGrants.push(p.key)
      } else if (name === 'cancelinvite') {
        assert(!db.pair && !binding)
        invite = null
        stopLan()
      } else if (name === 'relaypause') {
        assert(db.pair && db.relay && typeof p.paused === 'boolean')
        db.relay.paused = p.paused
        seen = 0
        stopLan()
        if (!p.paused) startRelay(db.relay)
      } else if (name === 'relay') {
        assert(!db.pair && !binding, 'Disconnect the current phone first.')
        stopLan()
        const pair = relayClient.invitation(), code = secret()
        const until = Date.now() + 120000
        invite = { relay: pair, code, internet: true, until }
        startRelay(pair)
        expiry = setTimeout(() => { invite = null; stopLan() }, 120000)
        const link = ['SYN2', pair.channel, pair.key, code].join('|')
        return { link, relay: true, until, image: await QR.toDataURL(link, { width: 410, margin: 3 }) }
      } else if (name === 'lan') {
        const adapter = addresses().find(x => x.ip === p.ip)
        assert(!db.pair && adapter && (!p.internet || adapter.internet), 'Choose an available network.')
        invite = null
        let pin
        try {
          pin = await startLan(p.ip)
        } catch (e) {
          assert(false, 'Cannot open the local connection. Check port 47832 and try again.')
        }
        const code = secret()
        invite = { code, ip: p.ip, internet: adapter.internet, until: Date.now() + 120000 }
        expiry = setTimeout(() => {
          invite = null
          stopLan()
        }, 120000)
        const link = ['AUT1', p.ip, pin, code].join('|')
        return {
          link,
          lan: true,
          until: invite.until,
          image: await QR.toDataURL(link, { width: 480, margin: 4 }),
        }
      } else if (name === 'invite') {
        assert(!db.pair, 'Disconnect the current phone first.')
        let u
        try {
          u = new URL(p.url)
        } catch {
          assert(false, 'Enter the private HTTPS address.')
        }
        assert(
          u.protocol === 'https:' &&
            u.hostname.endsWith('.ts.net') &&
            u.pathname === '/' &&
            !u.username &&
            !u.password,
          'Use the private https://…ts.net address printed by Tailscale Serve.',
        )
        stopLan()
        db.url = u.origin
        const code = secret()
        invite = { code, until: Date.now() + 120000 }
        save()
        const link = u.origin + '/#pair=' + code
        return { link, until: invite.until, image: await QR.toDataURL(link, { width: 410, margin: 3 }) }
      } else if (name === 'permission') {
        db.power = !!db.pair && p.enabled === true
        if (!db.power) cancel()
      } else if (name === 'approve') {
        assert(
          valid(p.name, 32) && p.name.trim() === p.name && p.name,
          'Give the script a name without leading or trailing spaces.',
        )
        assert(
          db.scripts.length < 30 && !db.scripts.some((s) => s.name === p.name),
          'Choose a unique name. Limit 30 scripts.',
        )
        const file = p.path?.trim().replace(/^"|"$/g, '')
        db.scripts.push({ name: p.name, file, hash: scriptHash(file) })
      } else if (name === 'forget') db.scripts = db.scripts.filter((s) => s.name !== p.name)
      else assert(false, 'Unknown action', 404)
    }
    save()
    return state(pc)
  }
  const assets = new Map(
    fs
      .readdirSync(web)
      .filter((x) => /\.(html|woff2|css|js|svg|png)$/.test(x))
      .map((x) => ['/' + x, fs.readFileSync(path.join(web, x))]),
  )
  const handle = async (req, res) => {
    res.setHeader('Cache-Control', 'no-store')
    res.setHeader(
      'Content-Security-Policy',
      "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'self'",
    )
    res.setHeader('Referrer-Policy', 'no-referrer')
    res.setHeader('X-Content-Type-Options', 'nosniff')
    const json = (code, o) => {
      res.writeHead(code, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify(o))
    }
    try {
      const local = !req.socket.encrypted && req.headers.host === '127.0.0.1:' + server.address().port
      if (req.socket.encrypted)
        assert(req.method === 'POST' && req.socket.server === lan, 'Local pairing inactive', 403)
      const url = req.url === '/' ? '/index.html' : req.url
      if (url === '/favicon.ico') {
        res.writeHead(204)
        res.end()
        return
      }
      if (req.method === 'GET' && assets.has(url)) {
        res.setHeader(
          'Content-Type',
          {
            html: 'text/html; charset=utf-8',
            css: 'text/css',
            js: 'text/javascript',
            woff2: 'font/woff2',
            svg: 'image/svg+xml',
            png: 'image/png',
          }[url.split('.').pop()],
        )
        res.end(assets.get(url))
        return
      }
      assert(
        req.method === 'POST' &&
          url.startsWith('/api/') &&
          req.headers['content-type'] === 'application/json',
        'Invalid request',
        403,
      )
      const origin = req.headers.origin
      assert(
        !origin ||
          (origin === 'http://127.0.0.1:' + server.address().port && local) ||
          origin === db.url,
        'Unknown origin',
        403,
      )
      let parts = [],
        length = 0
      for await (const chunk of req) {
        length += chunk.length
        assert(length <= 300000, 'Request too large', 413)
        parts.push(chunk)
      }
      const body = JSON.parse(Buffer.concat(parts).toString())
      assert(body && typeof body === 'object')
      const auth = (req.headers.authorization || '').replace(/^Bearer /, '')
      json(
        200,
        await action(
          url.slice(5),
          body,
          auth,
          local && (!origin || origin.startsWith('http://127.0.0.1:')),
          !!req.socket.encrypted && req.socket.server === lan && !origin,
        ),
      )
    } catch (e) {
      json(e.status || 400, {
        error: e.status ? e.message : 'Request failed. Check the hub and try again.',
      })
    }
  }
  const server = http.createServer(handle)
  // VPN adapters often appear after Windows starts Synk. Never fall back to a
  // different interface or change the address pinned by an existing pairing.
  let lastAdapters = ''
  function syncAdapters() {
    const adapters = addresses()
    const signature = JSON.stringify(adapters)
    if (signature !== lastAdapters) { lastAdapters = signature; change++ }
    if (closed || binding || !db.pair || !db.lanIp) return
    const match = adapters.find(x => x.ip === db.lanIp && (!db.internet || x.internet))
    if (match?.internet && !db.internet) { db.internet = true; change++ }
    if (!match) {
      if (lan) { stopLan(); change++ }
      return
    }
    if (!lan) startLan(match.ip).then(() => {
      if (!db.pair || db.lanIp !== match.ip) stopLan()
    }).catch(() => {})
  }
  const networkTimer = setInterval(syncAdapters, 4000)
  networkTimer.unref()
  server.on('close', () => { closed = true; clearInterval(networkTimer); stopLan() })
  if (db.pair && db.relay && !db.relay.paused) startRelay(db.relay)
  syncAdapters()
  server.listen(port, '127.0.0.1')
  return { server, pcKey, desktopUpdate }
}
module.exports = { createHub }
if (require.main === module) {
  const { server, pcKey, desktopUpdate } = createHub(
    process.env.SYNK_TEST_DIR || path.join(process.env.LOCALAPPDATA, 'AutomationHub'),
    path.join(__dirname, 'web'),
    process.env.SYNK_TEST_DIR ? 0 : 47831,
    undefined,
    (id, request) => console.log('mobile ' + id + ' ' + request),
  )
  server.on('listening', () => console.log('http://127.0.0.1:' + server.address().port + '/#pc=' + pcKey))
  require('node:readline').createInterface({ input: process.stdin }).on('line', line => {
    desktopUpdate(JSON.parse(Buffer.from(line, 'base64').toString('utf8')))
  })
  process.stdin.on('end', () => process.exit())
}
