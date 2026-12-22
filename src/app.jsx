import React, { useState, useEffect, useRef } from 'react'
import { createRoot } from 'react-dom/client'
import {
  Workflow,
  Settings2,
  Zap,
  MonitorSmartphone,
  FolderOpen,
  SquareTerminal,
  CircleHelp,
  ChevronDown,
  Plus,
  Play,
  CloudCheck,
  Check,
  LoaderCircle,
  X,
  Pencil,
  Trash2,
  Monitor,
  Smartphone,
  Copy,
  Unplug,
  Power,
  PanelBottomOpen,
  PanelBottomClose,
  AlertCircle,
  FileCode2,
  Network,
  Timer,
  Cpu,
  MemoryStick,
  Wifi,
  Activity,
  Clock,
  User,
  Calendar,
  ArrowRight,
} from 'lucide-react'
import Editor, { Library, Tile, Btn, addNode, connect } from './Editor'
import { kinds, commands, tools, makeNode, phoneSteps } from './model'
import '@xyflow/react/dist/style.css'
import { TerminalEntry, TerminalPage, ServerCheck } from './Terminal'
import './style.css'
import './phone.css'
import { currentRun, phoneRules, FlowHome, EventForm, PCGraph, removeTriggers } from './FlowHome'
import './home.css'
import Pairing from './Pairing'
import './mobile.css'
import './studio.css'
import './pair17.css'
import Preferences from './Preferences'
import './preferences.css'
import './journal.css'
import SavedCommands from './SavedCommands'
const hash = new URLSearchParams(location.hash.slice(1))
if (location.hash) history.replaceState(null, '', '/')
const desktop = hash.get('pc') || sessionStorage.getItem('pc')
if (desktop) sessionStorage.setItem('pc', desktop)
const nativeShared = desktop && !!window.chrome?.webview && hash.get('panel') !== 'devices'
const devicePanel = desktop && hash.get('panel') === 'devices' && !!window.chrome?.webview
let token = window.Companion ? 'native' : desktop || localStorage.getItem('phone')
const requests = new Map()
window.receiveResult = (id, status, body) => {
  const cb = requests.get(id)
  if (cb) {
    requests.delete(id)
    cb(status, body)
  }
}
function nativeRequest(action, data) {
  return new Promise((ok, fail) => {
    const id = crypto.randomUUID()
    requests.set(id, (status, body) => {
      try {
        const result = JSON.parse(body)
        if (status === 200) ok(result)
        else fail(Object.assign(Error(result.error), { status }))
      } catch {
        fail(Error('Connection failed'))
      }
    })
    window.Companion.post(id, action, JSON.stringify(data))
  })
}
const api = async (action, data = {}) => {
  if (window.Companion) return nativeRequest(action, data)
  let r
  try {
    r = await fetch('/api/' + action, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + (token || '') },
      body: JSON.stringify(data),
      signal: AbortSignal.timeout(15000),
    })
  } catch {
    throw Error('Hub unavailable. Check your connection.')
  }
  const result = await r.json()
  if (!r.ok) throw Object.assign(Error(result.error), { status: r.status })
  return result
}
const now = (t) =>
  new Date(t).toLocaleString(undefined, {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  })
const nav = [
  ['flows', Workflow, 'Workflows'],
  ['devices', MonitorSmartphone, 'Devices'],
  ['cmd', SquareTerminal, 'Commands'],
  ['settings', Settings2, 'Settings'],
  ['help', CircleHelp, 'Help'],
]
const phoneNav = nav.filter(([key]) => key !== 'help')
const titles = {
  event: 'Phone trigger',
  pcgraph: 'Windows workflow',
  terminal: 'Terminal',
  ...Object.fromEntries(nav.map(([k, , name]) => [k, name])),
  add: 'Add node',
  edit: 'Node settings',
  edge: 'Connection',
  rename: 'Rename workflow',
  create: 'New workflow',
  remove: 'Delete workflow?',
  power: 'Shut down this PC?',
  script: 'Approve a script',
  unpair: 'Disconnect phone?',
}
function Modal({ title, close, children, sidebar, page, direction }) {
  const ref = useRef()
  useEffect(() => {
    if (page) {
      const back = (e) => {
        if (e.key === 'Escape' && page !== 'terminal') close()
      }
      window.addEventListener('keydown', back)
      return () => window.removeEventListener('keydown', back)
    }
    const d = ref.current
    d.showModal()
    return () => d.close()
  }, [page])
  if (page)
    return (
      <section className={'sheet phone-page page-' + page + ' ' + direction} aria-label={title}>
        <div className="row apart heading">
          <h2>{title}</h2>
          <Btn label="Close" onClick={close}>
            <X />
          </Btn>
        </div>
        {children}
      </section>
    )
  return (
    <dialog
      ref={ref}
      aria-label={title}
      className={sidebar ? 'workflow-sidebar' : undefined}
      onCancel={close}
      onClick={(e) => {
        if (e.target === ref.current) close()
      }}
    >
      <div className="sheet">
        <div className="row apart heading">
          {sidebar ? <img className="wordmark" src="/synk.svg" alt="Synk" /> : <h2>{title}</h2>}
          <Btn label="Close" onClick={close}>
            <X />
          </Btn>
        </div>
        {children}
      </div>
    </dialog>
  )
}
function Countdown({ deadline, cancel }) {
  const [now, tick] = useState(Date.now())
  useEffect(() => {
    const timer = setInterval(() => tick(Date.now()), 500)
    return () => clearInterval(timer)
  }, [])
  return (
    <div className="row countdown" role="alert">
      <Power size={16} />
      Shutting down in {Math.max(0, Math.ceil((deadline - now) / 1000))}s{' '}
      <button onClick={cancel}>Cancel shutdown</button>
    </div>
  )
}
function MobileConnection({f,id,save,close}) {
  const [parent, choose] = useState(f.edges.find(e => e[1] === id)?.[0] || '')
  function descends(x) {
    while (x) {
      if (x === id) return true
      x = f.edges.find((e) => e[1] === x)?.[0]
    }
    return false
  }
  return <form onSubmit={e => {
    e.preventDefault()
    if (parent) connect(f,save,parent,id)
    else save({...f,edges:f.edges.filter(e => e[1] !== id)})
    close()
  }}>
        <label>
          Connection
          <select value={parent} onChange={(e) => choose(e.target.value)}>
            <option value="">Disconnected</option>
            {f.nodes.map(
              (x, i) =>
                !descends(x.id) && (
                  <option key={x.id} value={x.id}>
                    {i + 1}. {kinds[x.kind][0]} {x.kind === 'cmd' ? commands[x.value] : ''}
                  </option>
                ),
            )}
          </select>
        </label>
    <button className="primary">Save connection</button>
  </form>
}
function Settings({ f, id, save, close, scripts, draft }) {
  const n = f.nodes.find((o) => o.id === id)
  const [value, set] = useState(n?.value || '')
  const [file, setFile] = useState('')
  useEffect(() => {
    if (!desktop || n?.kind !== 'script') return
    const picked = ({data}) => {
      if (data?.type !== 'script-file') return
      setFile(data.path)
      set(data.path.split(String.fromCharCode(92)).pop().slice(0,32).trim())
    }
    const bridge = window.chrome?.webview
    bridge?.addEventListener('message', picked)
    return () => bridge?.removeEventListener('message', picked)
  }, [n?.kind])
  if (!n) return <p>This node was removed.</p>
  const k = n.kind
  const submit = async (e) => {
    e.preventDefault()
    const changed = { ...f, nodes: f.nodes.map((o) => (o.id === id ? { ...o, value } : o)) }
    if (await save(changed, false, file ? {file, name:value} : undefined)) close()
  }
  return (
    <form onSubmit={submit}>
      <div className="row item">
        <Tile kind={k} />
        <strong>{kinds[k][0]}</strong>
      </div>
      {k === 'start' && (
        <label>
          Trigger
          <select value={value} onChange={e => set(e.target.value)}>
            <option value="">Manual · Run from the editor</option>
            <option value="mobile">Shortcut · Show a button in CMD</option>
          </select>
          <small>For automatic charging and Wi-Fi events, use Flows → Add trigger on Android.</small>
        </label>
      )}
      {k === 'cmd' && (!desktop || value.startsWith('custom:')) ? (
        <label>CMD command
          {commands[value] && <small>Current action · {commands[value]}. Enter a command to replace it.</small>}
          <input autoCapitalize="none" spellCheck={false} dir="ltr" maxLength={493} required={value.startsWith('custom:')}
            placeholder="Type a Windows command" value={value.startsWith('custom:')?value.slice(7):''} onChange={e=>set('custom:'+e.target.value)}/>
          <small>Approve new or changed commands in Devices on your PC.</small>
        </label>
      ) : k === 'cmd' && (
        <label>
          CMD command
          <select value={value} onChange={(e) => set(e.target.value)}>
            {!commands[value] && <option value={value}>Previously saved · {value}</option>}
            {Object.entries(commands).map(([k, label]) => (
              <option key={k} value={k}>
                {label}
              </option>
            ))}
          </select>
          <small>{tools[value]?.[1]}</small>
        </label>
      )}
      {k === 'script' && (
        <>
          {desktop && window.chrome?.webview && <button type="button" className="secondary browse-script"
            onClick={() => window.chrome.webview.postMessage('browse-script')}>
            <FileCode2 size={17}/> {file ? 'Choose another file' : 'Browse Windows files…'}
          </button>}
          {file ? <>
            <small className="script-path">{file}</small>
            <label>Script name<input required maxLength={32} value={value} onChange={e => set(e.target.value)}/></label>
            <p>Saving lets your paired phone run this file as your Windows user and read its output. Changes to the file require approval again.</p>
            <button type="button" className="secondary" onClick={()=>{setFile('');set(n.value)}}>Cancel file selection</button>
          </> : <>
            {scripts.length > 0 && <label>Saved Windows scripts
              <select required value={value} onChange={e => set(e.target.value)}>
                <option value="">Select script</option>
                {scripts.map(s => <option key={s}>{s}</option>)}
              </select>
            </label>}
            <p>{desktop ? 'Choose a trusted .cmd or .bat file on this PC.' : scripts.length ? 'Select a script shared by your PC.' : 'On your PC, open Shared workflows and add a Run script step to choose a file.'}</p>
          </>}
        </>
      )}
      {['phone', 'desktop', 'log'].includes(k) && (
        <>
          <label>
            {k === 'log' ? 'Log entry' : 'Message'}
            <textarea
              required
              maxLength={500}
              value={value}
              onChange={(e) => set(e.target.value)}
            />
          </label>
          <p>
            Use <code>{'{{output}}'}</code> for the previous result. Messages appear on the
            receiving device.
          </p>
        </>
      )}
      {k === 'wait' && (
        <label>
          Seconds
          <input
            type="number"
            min={1}
            max={60}
            required
            value={value}
            onChange={(e) => set(e.target.value)}
          />
        </label>
      )}
      {k === 'browser' && (
        <>
          <label>
            Phone script
            <textarea
              aria-label="Phone script"
              required
              value={value}
              spellCheck={false}
              onChange={(e) => set(e.target.value)}
            />
          </label>
          <p>
            Enter one command per line, up to eight lines. Use <code>time</code>,{' '}
            <code>screen</code>, <code>language</code> or <code>vibrate</code>. Keep the paired
            phone page open. The next step receives the results.
          </p>
          {!phoneSteps(value) && <p className="bad">Use the commands listed above.</p>}
        </>
      )}
      {k === 'buzz' && (
        <p>
          Keep the phone app open. Vibration needs a supported browser and a prior tap on the page.
        </p>
      )}
      {k === 'power' && (
        <p>
          Running this workflow prompts for confirmation. Phone shutdown must first be enabled on
          this PC.
        </p>
      )}
      <div className="row apart actions">
        {!draft && k !== 'start' && (
          <button
            className="danger"
            type="button"
            onClick={() => {
              save({
                ...f,
                nodes: f.nodes.filter((x) => x.id !== id),
                edges: f.edges.filter((e) => !e.includes(id)),
              })
              close()
            }}
          >
            <Trash2 />
            Delete
          </button>
        )}
        <button className="primary" disabled={(k === 'browser' && !phoneSteps(value)) || (k === 'script' && !file && !scripts.includes(value))}>
          {draft ? (k === 'script' ? 'Add script' : 'Add command') : k === 'start' ? 'Done' : 'Save node'}
        </button>
      </div>
    </form>
  )
}
function CopyResult({ lines }) {
  const [copied, set] = useState(false)
  useEffect(() => {
    if (copied) {
      const t = setTimeout(() => set(false), 1700)
      return () => clearTimeout(t)
    }
  }, [copied])
  async function copy() {
    const value = lines.map((l) => l.name + '  ' + l.text).join('\n')
    try {
      await navigator.clipboard.writeText(value)
      set(true)
    } catch {
      const field = document.createElement('textarea')
      field.value = value
      field.style.position = 'fixed'
      field.style.opacity = '0'
      ;(document.querySelector('dialog[open]') || document.body).appendChild(field)
      field.select()
      set(document.execCommand('copy'))
      field.remove()
    }
  }
  return (
    <Btn label={copied ? 'Copied' : 'Copy output'} onClick={copy}>
      {copied ? <Check /> : <Copy />}
    </Btn>
  )
}
function Output({ r }) {
  return r ? (
    <div className="output" key={r.id}>
      <div className="row apart">
        <strong>{r.title}</strong>
        <div className="row">
          <span className={'status ' + r.status}>{r.status}</span>
          {!!r.lines.length && <CopyResult lines={r.lines} />}
        </div>
      </div>
      <small>
        {now(r.time)} · {r.by}
      </small>
      {r.lines.map((l, i) => (
        <div key={i} className="line">
          <span>{l.name}</span>
          <pre>{l.text}</pre>
        </div>
      ))}
    </div>
  ) : (
    <p>Run your workflow to see step results here.</p>
  )
}
function DeviceLink({ data, lost }) {
  const [host, setHost] = useState('Windows PC')
  useEffect(() => {
    api('sshinfo', {})
      .then((info) => setHost(info.host || 'Windows PC'))
      .catch(() => {})
  }, [lost])
  return (
    <>
      <div className={'device-link' + (lost ? ' lost' : '')}>
        <div className="device-route" aria-hidden="true">
          <Monitor />
          <span />
          <img src="/icon.svg" alt="" />
          <span />
          <Smartphone />
        </div>
        <strong>{host}</strong>
        <small>{lost ? 'Reconnecting…' : data.viaRelay ? 'Internet · Encrypted' : data.internet ? 'Internet · Tailscale' : 'Connected to this phone'}</small>
      </div>
      <h3>PC access</h3>
      <div className="access-list">
        {data.cmd && <div><SquareTerminal />CMD · {data.cmd.id.slice(0,4).toUpperCase()} {data.cmd.id.slice(4,8).toUpperCase()}<small>{data.cmd.approved ? 'Allowed' : 'Off'}</small></div>}
        <div>
          <Workflow />
          Mobile workflows <small>{data.mobileFlows?.length || 0} enabled</small>
        </div>
        <div>
          <FileCode2 />
          Approved scripts <small>{data.scripts.length}</small>
        </div>
        <div>
          <Power />
          Shutdown <small>{data.power ? 'Allowed' : 'Off'}</small>
        </div>
      </div>
    </>
  )
}
function CmdAccess({ data, call }) {
  const { id, approved, active, account } = data.cmd
  const code = id.slice(0,4).toUpperCase() + ' ' + id.slice(4,8).toUpperCase()
  return (
    <section className="cmd-access">
      <div><SquareTerminal size={18} /><strong>{active ? 'CMD connected' : approved ? 'CMD allowed' : 'Allow CMD access?'}</strong></div>
      <p>{approved ? 'This phone can run commands as ' + account + ' while Synk is running.' :
        'Match this code with your phone. Approval lets it run any command as ' + account + ', including changing or deleting files.'}</p>
      <div>
        <code>{code}</code>
        <button className={approved ? 'danger' : 'primary'} disabled={!approved && !data.online}
          onClick={() => call('cmdaccess', { id, allow: !approved })}>
          {approved ? 'Revoke CMD' : 'Approve CMD'}
        </button>
      </div>
    </section>
  )
}
function Devices({ data, call, open, refresh, lost }) {
  const qrRef = useRef()
  const [clock, tick] = useState(Date.now())
  const [qr, set] = useState(null),
    [url, setUrl] = useState(data.url || ''),
    [copied, copy] = useState(false),
    [internet, setInternet] = useState(true),
    [selectedIp, setIp] = useState(''),
    [loading, setLoading] = useState(false)
  const adapters = data.addresses?.filter(a => !!a.internet === internet) || []
  const ip = adapters.find(a => a.ip === selectedIp)?.ip || adapters[0]?.ip || ''
  async function chooseNetwork(next) {
    if (loading || internet === next) return
    if (qr && !await call('cancelinvite')) return
    set(null)
    setInternet(next)
    setIp('')
  }

  useEffect(() => {
    if (!qr) return
    if (data.paired) { set(null); return }
    tick(Date.now())
    qrRef.current?.scrollIntoView({ block: 'nearest' })
    const timer = setInterval(() => tick(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [qr, data.paired, data.listening])
  const seconds = Math.max(0, Math.ceil(((qr?.until || 0) - clock) / 1000))
  return (
    <>
      {!data.pc ? (
        <DeviceLink data={data} lost={lost} />
      ) : (
        <>
          <div className="device-status">
          <div className="row item">
            <Monitor />
            This PC <small>Online</small>
          </div>
          <div className="row item">
            <Smartphone />
            Phone<small>{data.paired ? (data.online ? 'Online' : 'Offline') : 'Not paired'}</small>
          </div>
          </div>
        </>
      )}
      {data.pc ? (
        <>
          {data.paired ? (
            <>
              {data.flows.map(flow=>{
                const lines=flow.nodes.filter(n=>n.kind==='cmd' && n.value.startsWith('custom:'))
                if(!lines.length) return null
                const allowed=data.commandApprovals?.includes(flow.id)
                return <article key={flow.id} className="cmd-access command-review">
                  <h3>{flow.title}</h3>
                  <p>These commands can run automatically as your Windows user. The paired phone can start this workflow and read its results.</p>
                  {lines.map(n=><pre key={n.id} dir="ltr">{n.value.slice(7)}</pre>)}
                  <button className={allowed?'danger':'primary'} onClick={()=>call('workflow-command',{flow:flow.id,key:data.eventKeys[flow.id],allow:!allowed})}>
                    {allowed?'Revoke workflow access':'Approve workflow commands'}
                  </button>
                </article>
              })}
              {data.cmd ? <CmdAccess data={data} call={call} /> : <ServerCheck api={api} />}
              <label className="row">
                <input
                  type="checkbox"
                  checked={data.power}
                  onChange={(e) => call('permission', { enabled: e.target.checked })}
                />
                Allow shutdown from phone
              </label>
              <p>
                {data.viaRelay ? data.paused ? 'Internet access paused. Your phone is still paired.'
                  : data.listening ? 'Internet ready · Keep this PC awake and Synk running.'
                  : 'Reconnecting to the internet relay…'
                  : data.internet ? 'Legacy Tailscale pairing. To switch, disconnect and scan a new Internet QR.'
                  : 'Keep Synk running to receive requests. '}
                {!data.internet && data.lanIp &&
                  'Connected through ' +
                    data.lanIp +
                    '. To use mobile data, disconnect and pair again with Internet selected.'}
              </p>
              <div className="connection-actions">
              {data.viaRelay && <button className="secondary" onClick={() => call('relaypause', {paused: !data.paused})}>
                {data.paused ? 'Resume internet access' : 'Pause internet access'}
              </button>}
              <button className="danger" onClick={() => open({ type: 'unpair' })}>
                <Unplug />
                Disconnect phone
              </button>
              </div>
            </>
          ) : (
            <>
              <h3>Connect Android</h3>
              <p>Install Synk-Android.apk and scan the QR. Match the code here to approve CMD without a Windows login.</p>
              {window.chrome?.webview && (
                <button
                  className="secondary"
                  onClick={() =>
                    window.open(location.origin + '/#android-installer', '_blank', 'noopener')
                  }
                >
                  <FolderOpen />
                  Show Android installer
                </button>
              )}
              <div className="connection-tabs" role="group" aria-label="Connection">
                <button disabled={loading} aria-pressed={!internet} onClick={() => chooseNetwork(false)}>Same Wi-Fi</button>
                <button disabled={loading} aria-pressed={internet} onClick={() => chooseNetwork(true)}>Internet</button>
              </div>
              {internet ? <div className="internet-info">
                <strong>Mobile data or any Wi-Fi</strong>
                <p>Pair once. Synk encrypts requests and replies between your devices. The Cloudflare relay sleeps while idle. Keep your PC awake and Synk running.</p>
              </div> : <p>Connect both devices to the same trusted network.</p>}
              {(internet || ip) && <>
              {!internet && <select aria-label="Network" value={ip} onChange={(e) => setIp(e.target.value)}>
                {adapters.map((x) => (
                  <option key={x.ip} value={x.ip}>
                    {x.name} · {x.ip}
                  </option>
                ))}
              </select>}
              <button
                style={{ marginBlock: 12 }}
                className="primary"
                disabled={(!internet && !ip) || loading}
                onClick={async () => {
                  setLoading(true)
                  set(await (internet ? call('relay') : call('lan', { ip, internet })))
                  copy(false)
                  setLoading(false)
                }}
              >
                {loading ? 'Preparing…' : 'Show Android QR'}
              </button>
              </>}
              {!ip && !internet && <p>Waiting for a local network…</p>}
              <details>
                <summary>Browser pairing over Tailscale</summary>
                <p>
                  Sign in to Tailscale on both devices. On the PC, run this in PowerShell and keep
                  it open.
                </p>
                <pre className="code">tailscale serve --https=8443 http://127.0.0.1:47831</pre>
                <p>
                  Complete any HTTPS setup and paste the private address it prints below. Only share
                  this link with your phone.
                </p>
                <form
                  onSubmit={async (e) => {
                    e.preventDefault()
                    set(await call('invite', { url }))
                    copy(false)
                  }}
                >
                  <label>
                    Private HTTPS address
                    <input
                      type="url"
                      required
                      value={url}
                      placeholder="https://my-pc.example.ts.net:8443"
                      onChange={(e) => setUrl(e.target.value)}
                    />
                  </label>
                  <button className="primary">{qr ? 'Replace QR code' : 'Create QR code'}</button>
                </form>
              </details>
              {qr && (
                <div className="qr" ref={qrRef}>
                  {seconds === 0 ? (
                    <p role="status">Code expired. Create another code above.</p>
                  ) : qr.relay && !data.listening ? (
                    <p role="status">Connecting to the relay… Check your internet connection if this takes more than a minute.</p>
                  ) : (
                    <>
                      <img src={qr.image} alt="One-time pairing code" />
                      <div className="code-clock">
                        Expires in {Math.floor(seconds / 60)}:
                        {String(seconds % 60).padStart(2, '0')}
                      </div>
                      <p>
                        {qr.lan || qr.relay
                          ? 'Scan in the Android app within two minutes.'
                          : 'Scan with your phone camera within two minutes.'}{' '}
                        This grants access to workflows and approved actions.
                      </p>
                      <button
                        className="secondary"
                        onClick={async () => {
                          try {
                            await navigator.clipboard.writeText(qr.link)
                            copy(true)
                          } catch {
                            prompt('Copy pairing link', qr.link)
                          }
                        }}
                      >
                        <Copy />
                        {copied ? 'Copied' : 'Copy link'}
                      </button>
                    </>
                  )}
                </div>
              )}
            </>
          )}
        </>
      ) : (
        <>
          <p>Leave Synk running on Windows for remote actions and live alerts.</p>
          <div className="row device-actions">
            {window.Companion && (
              <button className="secondary" onClick={() => window.Companion.reset()}>
                Switch PC
              </button>
            )}
            <button className="danger" onClick={() => open({ type: 'unpair' })}>
              Disconnect
            </button>
          </div>
        </>
      )}
    </>
  )
}
function MobileTriggers({ data, call, store, launch, select, saving }) {
  const [confirm, choose] = useState(null)
  const [creating, create] = useState(false)
  const [action, change] = useState('cmd:media')
  const shortcuts = data.flows.filter(flow => flow.nodes[0]?.value === 'mobile')
  const [kind, ...parts] = action.split(':')
  const value = parts.join(':')
  async function generate(event) {
    event.preventDefault()
    const name = event.currentTarget.elements.triggerName.value.trim()
    if (!name || saving) return
    const id = crypto.randomUUID()
    const flow = { id, title:name, nodes:[
      {...makeNode('start','a',0,0),value:'mobile'},
      {...makeNode(kind,'b',302,0),value},
    ], edges:[['a','b']] }
    if (await store([...data.flows,flow])) {
      create(false)
      choose(null)
    }
  }
  const items = data.mobileFlows || []
  const latest = data.mobileRun
  return (
    <>
      <div className="trigger-heading">
        <h3>Run from phone</h3>
        <button className="secondary" aria-expanded={creating} onClick={() => {create(!creating);choose(null)}}>
          {creating ? <X size={15}/> : <Plus size={15}/>}{creating ? 'Cancel' : 'Add shortcut'}
        </button>
      </div>
      {creating && (
        <form className="trigger-builder" onSubmit={generate}>
          <label>Shortcut name<input required pattern=".*\S.*" name="triggerName" maxLength={55} placeholder="Movie night" /></label>
          <label>When I tap it, run
            <select value={action} onChange={e=>change(e.target.value)}>
              <optgroup label="Windows actions">{Object.entries(commands).map(([k,title])=>
                <option key={k} value={'cmd:'+k}>{title}</option>)}</optgroup>
              {!!data.scripts.length && <optgroup label="Approved scripts">{data.scripts.map(name=>
                <option key={name} value={'script:'+name}>{name}</option>)}</optgroup>}
            </select>
          </label>
          <p>{kind==='cmd' ? tools[value][1] : 'Run this PC-approved script.'} Add more steps later with Edit.</p>
          <button className="primary" disabled={saving}><Check size={16}/>Save shortcut</button>
        </form>
      )}
      {shortcuts.map(flow => (
        <div className="trigger-shortcut" key={flow.id}>
          <button disabled={saving} onClick={()=>choose(confirm===flow.id?null:flow.id)}>
            <Smartphone size={18}/><span>{flow.title}</span><Play size={14}/>
          </button>
          <button className="secondary" onClick={()=>select(flow.id)}>Edit</button>
          {confirm===flow.id && <div className="row">
            <button className="primary" onClick={()=>launch({flow:flow.id})}>Run {flow.title} on PC</button>
            <button className="secondary" onClick={()=>choose(null)}>Cancel</button>
          </div>}
        </div>
      ))}
      {!items.length && !shortcuts.length && !creating && (
        <p className="empty-mobile">
          Create a phone button here, or choose <b>New workflow → Mobile trigger</b> in Synk on Windows.
        </p>
      )}
      {items.map((item) => (
        <div key={item.id}>
          {data.pc ? (
            <p>{item.name} · Available to paired phone</p>
          ) : confirm === item.id ? (
            <div className="row">
              <button
                className="primary"
                onClick={() => {
                  choose(null)
                  call('mobile', { id: item.id })
                }}
              >
                Run {item.name} on PC
              </button>
              <button className="secondary" onClick={() => choose(null)}>
                Cancel
              </button>
            </div>
          ) : (
            <button className="row item" disabled={latest?.running} onClick={() => choose(item.id)}>
              <Smartphone />
              {item.name}
              <Play size={15} />
            </button>
          )}
        </div>
      ))}
      {latest && (
        <p role="status">
          {latest.name} · {latest.status}
        </p>
      )}
    </>
  )
}
function PairSuccess() {
  const [code, setCode] = useState(() => window.Companion?.pairCode?.())
  if (!code) return null
  const dismiss = () => setCode(null)
  return <Modal title="PC connected" close={dismiss}>
    <div className="paired-ok">
      <Check size={32} />
      <p>Workflows are ready. For optional CMD access, match this code in Devices on your PC before choosing <b>Approve CMD</b>.</p>
      <strong>{code}</strong>
      <button className="primary" onClick={dismiss}>Done</button>
    </div>
  </Modal>
}
function App() {
  const [editing,editGraph]=useState(false)
  const [eventLabel,setEventLabel]=useState('')
  const [data, setData] = useState(),
    [error, err] = useState(''),
    [lost, lose] = useState(false),
    [modal, open] = useState(() =>
      desktop && hash.get('panel') === 'devices' ? { type: 'devices' } : null,
    ),
    [id, pick] = useState(localStorage.getItem('flow') || 'home'),
    [library, toggle] = useState(true),
    [small, size] = useState(!!window.Companion || (!desktop && innerWidth <= 760)),
    [saving, busy] = useState(false),
    [drawer, expand] = useState(false),
    [undo, setUndo] = useState([]),
    [redo, setRedo] = useState([]),
    [toast, notify] = useState(''),
    [revoked, revoke] = useState(false),
    [forgetting, askForget] = useState(false),
    [pending, wait] = useState(false)
  const latest = useRef(),
    seen = useRef(),
    timer = useRef(),
    lock = useRef(false),
    version = useRef(0),
    handled = useRef(null)
  const f = data?.flows.find((x) => x.id === id) || data?.flows[0],
    m = modal?.type
  const phoneUI = small || !!window.Companion
  const home = phoneUI && (!editing || !f)
  const deleting = data?.flows.find(x => x.id === modal?.flow)
  const tabIndex = (key) =>
    Math.max(
      0,
      phoneNav.findIndex(([id]) => id === (key === 'terminal' ? 'cmd' : key)),
    )
  const tab = tabIndex(m)
  const isPage = phoneUI && (m === 'terminal' || phoneNav.some(([k]) => k === m))
  function message(t) {
    notify(t)
    clearTimeout(timer.current)
    timer.current = setTimeout(() => notify(''), 3800)
  }
  const show = (v) => {
    err('')
    open(
      v
        ? {
            rev: data?.rev,
            direction: tabIndex(v.type) < tab || m === 'terminal' ? 'backward' : 'forward',
            ...v,
          }
        : null,
    )
  }
  const close = () => devicePanel ? (m === 'unpair' ? show({type:'devices'}) : window.chrome.webview.postMessage('close-devices')) : show(m === 'terminal' ? { type: 'cmd' } : null)
  const reset = () => {
    setUndo([])
    setRedo([])
  }
  const select = (id, source='') => {
    editGraph(true)
    setEventLabel(source)
    pick(id)
    localStorage.setItem('flow', id)
    close()
    expand(false)
    reset()
  }
  function accept(d) {
    if (d?.unchanged) {
      lose(false)
      return
    }
    if (!d || (d.seq < (latest.current?.seq || 0) && d.session === latest.current?.session)) return
    if (d.job && handled.current !== d.job.id) {
      handled.current = d.job.id
      const text = d.job.lines
        .map((line) => {
          switch (line) {
            case 'time':
              return 'Time: ' + new Date().toLocaleTimeString()
            case 'screen':
              return 'Screen: ' + screen.width + ' × ' + screen.height
            case 'language':
              return 'Language: ' + navigator.language
            case 'vibrate':
              return navigator.vibrate?.(200) ? 'Vibration requested' : 'Vibration unavailable'
            default:
              return 'Unknown command'
          }
        })
        .join('\n')
      api('result', { id: d.job.id, text }).catch(() => {})
      message('Phone script ran · ' + d.job.lines.length + ' steps')
    }
    const last = d.messages[0]
    if (last && seen.current !== undefined && last.id !== seen.current) {
      if (last.buzz) navigator.vibrate?.([220, 90, 220])
      message(last.text)
    }
    seen.current = last?.id || null
    if (latest.current && latest.current.rev !== d.rev && d.author !== (desktop ? 'pc' : 'phone'))
      reset()
    if (latest.current?.rev === d.rev && latest.current.session === d.session)
      d.flows = latest.current.flows
    latest.current = d
    setData(d)
    lose(false)
  }
  async function refresh() {
    const v = version.current
    if (lock.current || !token) return
    try {
      const d = await api('state', { stamp: latest.current?.stamp })
      if (!lock.current && version.current === v) { revoke(false); askForget(false); accept(d) }
      return true
    } catch (e) {
      if (e.status === 401) {
        if (!window.Companion) localStorage.removeItem('phone')
        revoke(true)
      } else { if (window.Companion) revoke(false); lose(true) }
      return false
    }
  }
  useEffect(() => {
    let active = true,
      interval
    const start = async () => {
      if (hash.has('pair')) {
        try {
          const r = await api('pair', { code: hash.get('pair') })
          token = r.token
          localStorage.setItem('phone', token)
        } catch (e) {
          err(e.message)
        }
      }
      if (active) {
        let failures = 0
        const poll = async () => {
          if (!active || (window.Companion && document.hidden)) return
          const cycle = generation
          const ok = await refresh()
          if (cycle !== generation) return
          failures = ok === false && window.Companion ? Math.min(4, failures + 1) : 0
          if (active)
            interval = setTimeout(poll, failures ? 1300 * 2 ** failures :
              latest.current?.runs[0]?.status === 'Running' ? 360 : 1300)
        }
        poll()
        resumePoll = poll
      }
    }
    let resumePoll, generation = 0
    start()
    const resume = () => {
      if (!window.Companion) return
      generation++
      clearTimeout(interval)
      if (!document.hidden) resumePoll?.()
    }
    document.addEventListener('visibilitychange',resume)
    const resize = () => size(!!window.Companion || (!desktop && innerWidth <= 760))
    addEventListener('resize', resize)
    return () => {
      active = false
      clearTimeout(interval)
      document.removeEventListener('visibilitychange',resume)
      removeEventListener('resize', resize)
    }
  }, [])
  async function call(name, payload = {}) {
    err('')
    try {
      const r = await api(name, payload)
      if (r.flows) accept(r)
      return r
    } catch (e) {
      err(e.message)
      if (!m) message(e.message)
      if (e.status === 409) refresh()
      return null
    }
  }
  async function store(flows, script) {
    if (lock.current) {
      message('Saving your last edit. Try again in a moment.')
      return false
    }
    lock.current = true
    busy(true)
    version.current++
    setData({ ...data, flows })
    const d = await call('save', { flows, rev: data.rev, script })
    lock.current = false
    busy(false)
    if (!d) {
      setData(latest.current)
      reset()
      refresh()
      return false
    }
    return d
  }
  function update(next, refit, script) {
    if (!next) return message(refit)
    if (lock.current) return message('Still saving. Try again in a moment.')
    setUndo((u) => [...u.slice(-29), f])
    setRedo([])
    return store(data.flows.map((x) => (x.id === f.id ? next : x)), script)
  }
  function go(back) {
    const a = back ? undo : redo
    if (!a.length || lock.current) return
    ;(back ? setUndo : setRedo)(a.slice(0, -1))
    ;(back ? setRedo : setUndo)((u) => [...u, f])
    store(data.flows.map((x) => (x.id === f.id ? a.at(-1) : x)))
  }
  async function launch(input, confirmed = false) {
    if (pending || saving) return
    if (
      !confirmed &&
      ((input.flow && data.flows.find(flow=>flow.id===input.flow)?.nodes.some((x) => x.kind === 'power')) || input.action === 'power')
    )
      return show({ type: 'power', input, rev: data.rev })
    wait(true)
    const r = await call('run', { ...input, rev: confirmed ? modal.rev : data.rev, confirmed })
    wait(false)
    if (r) {
      close()
      if(home && (input.action||m==='cmd')) message('Started on PC')
      else expand(true)
    }
  }
  useEffect(() => {
    function key(e) {
      if (m || !f || e.target.closest('input,select,textarea')) return
      if (e.ctrlKey && e.key === 'n') {
        e.preventDefault()
        show({ type: 'create' })
      }
      if (e.ctrlKey && e.key === 'z') {
        e.preventDefault()
        go(!e.shiftKey)
      }
      if (e.ctrlKey && e.key === 'Enter') {
        e.preventDefault()
        launch({ flow: f.id })
      }
    }
    addEventListener('keydown', key)
    return () => removeEventListener('keydown', key)
  })
  useEffect(() => {
    if (!nativeShared) return
    const bridge = window.chrome.webview
    function navigate({data:type}) {
      if (['devices','cmd','help'].includes(type)) show({type})
    }
    bridge.addEventListener('message',navigate)
    return () => bridge.removeEventListener('message',navigate)
  }, [data?.rev])
  useEffect(() => {
    if (!window.chrome?.webview || !desktop || !data || (!devicePanel && f)) return
    const root = document.querySelector('.workspace')
    if (root) root.dataset.synkReady = 'true'
  },[!!data,!!f])
  if (window.Companion && (revoked || !data)) return (
    <main className="welcome waiting-pc">
      <section>
        <img className="wordmark" src="/synk.svg" alt="Synk" />
        <h2>{revoked ? 'PC access unavailable' : lost ? 'PC offline' : 'Connecting to your PC…'}</h2>
        <p>{revoked ? 'Check phone access in Synk on your PC. Your pairing is saved and Synk will retry.' :
          lost ? 'Your pairing is saved. Synk will reconnect when your PC is back online.' : 'Using your saved pairing.'}</p>
        {(lost || revoked) && <button className="primary" onClick={()=>refresh()}>Retry now</button>}
      </section>
      <div className="switch-pc">
        {forgetting ? <>
          <p role="alert">Switching removes the saved pairing and triggers from this phone. You’ll need a QR code or pairing link to connect again.</p>
          <button className="secondary" onClick={()=>askForget(false)}>Cancel</button>
          <button className="primary" onClick={()=>window.Companion.reset()}>Switch and pair</button>
        </> : <button className="secondary" onClick={()=>askForget(true)}>Switch PC</button>}
      </div>
    </main>
  )
  if (!token || revoked || !data)
    return (
      <main className="welcome">
        <img className="wordmark" src="/synk.svg" alt="Synk" />
        <h2>
          {lost
            ? 'Hub unavailable'
            : revoked || (!token && !hash.has('pair')) || error
              ? 'Pair your phone'
              : 'Connecting…'}
        </h2>
        <p>
          {error ||
            (lost
              ? 'Keep Synk running on the PC. Check that internet access is active in Devices. Retrying…'
              : revoked || !token
                ? 'Open Devices on your PC and scan a fresh QR code.'
                : 'Opening your workspace')}
        </p>

      </main>
    )
  const r = saving ? null : currentRun(data,f),
    running = data.runs[0]?.status === 'Running'
  const props = {
    flow: f,
    eventLabel,
    rules: window.Companion?.events ? phoneRules(f?.id) : [],
    update,
    open: show,
    small,
    library,
    toggle: () => toggle(!library),
    undo: () => go(true),
    redo: () => go(false),
    canUndo: !!undo.length && !saving,
    canRedo: !!redo.length && !saving,
    devices: () => show({ type: 'devices' }),
    phone: data.paired ? (data.online ? 'Phone online' : 'Phone offline') : 'Pair phone',
    runId: r?.id,
    steps: r?.steps,
  }
  const saveStatus = (
    <span className={'row saved ' + (lost ? 'bad' : '')}>
      {lost ? <AlertCircle /> : saving ? <LoaderCircle className="spin" /> : <CloudCheck />}
      {lost ? 'Offline' : saving ? 'Saving' : 'Saved'}
    </span>
  )
  const navButton = ([key, Icon, name]) => (
    <Btn
      key={key}
      label={name}
      cls={
        m === key || (key === 'cmd' && m === 'terminal') || (key === 'flows' && !m) ? 'active' : ''
      }
      aria-current={phoneUI && tabIndex(key) === tab ? 'page' : undefined}
      onClick={() => {
        if (phoneUI && key === 'flows') {editGraph(false);expand(false);show(null)}
        else if (phoneUI && m === key) close()
        else show({ type: key })
      }}
    >
      <Icon />
      <span>
        {small
          ? key === 'flows'
            ? 'Flows'
            : key === 'cmd'
              ? 'CMD'
              : name
          : name}
      </span>
    </Btn>
  )
  return (
    <main className={'workspace' + (nativeShared ? ' shared-native' : '') + (devicePanel ? ' device-only' : '') + (phoneUI ? ' handset' : '') + (isPage || home ? ' showing-page' : '')}>
      {phoneUI && (
        <nav aria-label="Workspace" style={{ '--slot': tab }}>
          {phoneNav.map(navButton)}
        </nav>
      )}
      {home && !isPage && <FlowHome editingEvent={m==='event'} {...{data,select,show,launch,call,lost}} disabled={lost||pending||saving}/>}
      {window.Companion && <PairSuccess/>}
      {nativeShared && !f && !phoneUI && <div className="empty-shelf" aria-hidden="true" />}
      {!devicePanel && !f && !phoneUI && <section className="empty-studio">
        <h2>No workflows yet</h2>
        <button className="primary" onClick={() => show({type:'create'})}>New workflow</button>
        {!nativeShared && <>
          <button className="secondary" onClick={() => show({type:'devices'})}>Devices</button>
          <button className="secondary" onClick={() => show({type:'settings'})}>Settings</button>
        </>}
      </section>}
      {!devicePanel && f && <div className="studio" inert={isPage || home}>
        <header className="row">
          {phoneUI ? <button className="back-flows" aria-label="Back to flows" onClick={()=>{editGraph(false);expand(false)}}><ArrowRight size={18}/></button> : !library && <img className="synk-icon" src="/icon.svg" alt="Synk" />}
          <button className="name" onClick={() => show({ type: 'flows' })}>
            <strong>{f.title}</strong>
            <ChevronDown size={15} />
          </button>
          <Btn
            label="Rename workflow"
            cls="rename"
            onClick={() => show({ type: 'rename', rev: data.rev })}
          >
            <Pencil size={15} />
          </Btn>
          <div className="spacer" />
          {!phoneUI && !nativeShared && <nav>{nav.map(navButton)}</nav>}
          {small && saveStatus}
          <button
            className="primary run"
            disabled={saving || pending || running || lost}
            onClick={() => launch({ flow: f.id })}
          >
            {running ? <LoaderCircle className="spin" /> : <Play fill="currentColor" />}
            {running ? 'Running' : small ? 'Run' : 'Run workflow'}
          </button>
        </header>
        {data.shutdown > 0 && <Countdown deadline={data.shutdown} cancel={() => call('cancel')} />}
        <div className="row body">
          <Editor key={f.id} {...props} />
        </div>
        <footer className={drawer ? 'expanded' : ''}>
          <button className="row foot" onClick={() => expand(!drawer)}>
            <SquareTerminal />
            Run output{r ? <span className={'status ' + r.status}>{r.status}</span> : <span>{saving ? 'Saving…' : 'Not run'}</span>}
            <span className="spacer" />
            {!small && saveStatus}
            <span>{f.nodes.length} nodes</span>
            {drawer ? <PanelBottomClose /> : <PanelBottomOpen />}
          </button>
          {drawer && (
            <div className="scroll">
              <Output r={r} />
            </div>
          )}
        </footer>
      </div>}
      {m && (
        <Modal
          key={m}
          title={titles[m]}
          close={close}
          sidebar={m === 'flows'}
          page={isPage ? m : null}
          direction={modal.direction}
        >
          {m === 'event' && <EventForm flow={modal.flow} store={store} saving={saving || lost} data={data} rule={modal.rule} done={close}/>}
          {m === 'pcgraph' && <PCGraph data={data} modal={modal}/>}
          {m === 'terminal' && <TerminalPage preset={modal.preset} key={data.cmd?.id} cmd={data.cmd} api={api} lost={lost} close={close} />}
          {m === 'flows' && f && (
            <>
              <button className="new-workflow" onClick={() => show({ type: 'create' })}>
                <Plus />
                New workflow
                {!small && <small aria-hidden="true">Ctrl+N</small>}
              </button>
              {!phoneUI && <h2>My workflows</h2>}
              <div className="list">
                {data.flows.map((x) => (
                  <button
                    key={x.id}
                    className="item row"
                    aria-current={x.id === f.id}
                    onClick={() => select(x.id)}
                  >
                    <span className="dot" />
                    <strong>{x.title}</strong>
                    <small>{x.nodes.length} nodes</small>
                  </button>
                ))}
              </div>
              <div className="row actions">
                <strong>{f.title}</strong>
                <Btn label="Rename" onClick={() => show({ type: 'rename', rev: data.rev })}>
                  <Pencil />
                </Btn>
                <Btn
                  label="Delete workflow"
                  disabled={saving || lost || running}
                  onClick={() => show({ type: 'remove', flow:f.id })}
                >
                  <Trash2 />
                </Btn>
              </div>
            </>
          )}
          {(m === 'create' || (m === 'rename' && f)) && (
            <form
              onSubmit={async (e) => {
                e.preventDefault()
                const title = e.target.elements.title.value.trim()
                if (!title) return err('Enter a name.')
                if (m === 'rename') {
                  if (data.rev !== modal.rev) return err('Workspace changed. Reopen to rename.')
                  update({ ...f, title })
                  close()
                } else {
                  const id = crypto.randomUUID()
                  if (
                    await store([
                      ...data.flows,
                      { id, title, nodes: [makeNode('start', 'a', 0, 0)], edges: [] },
                    ])
                  )
                    select(id)
                }
              }}
            >
              {m === 'create' && window.Companion?.saveEvents && <button type="button" className="event-new" onClick={()=>show({type:'event'})}>
                <Zap size={20}/><span>Run automatically<small>Choose a phone event and a PC action</small></span>
              </button>}
              <label>
                {m === 'create' && window.Companion?.saveEvents ? 'Or name a manual workflow' : 'Workflow name'}
                <input
                  name="title"
                  required
                  autoFocus={m === 'rename' || !window.Companion}
                  maxLength={55}
                  defaultValue={m === 'rename' ? f.title : ''}
                  placeholder="Untitled workflow"
                />
              </label>
              <button className="primary">
                {m === 'rename' ? 'Save name' : 'Create workflow'}
              </button>
            </form>
          )}
          {m === 'remove' && (
            <>
              <p>Delete “{deleting?.title}” on both devices? This also removes its triggers on this phone.</p>
              <button
                className="danger"
                disabled={!deleting || saving || lost || running || data.rev !== modal.rev}
                onClick={async () => {
                  const rest = data.flows.filter((x) => x.id !== modal.flow)
                  if (!await store(rest)) return
                  if (!removeTriggers(modal.flow)) message('Workflow deleted. Remove its old triggers in Phone triggers.')
                  if (rest.length && !phoneUI) select(rest[0].id)
                  else { reset(); editGraph(false); expand(false); close() }
                }}
              >
                Delete workflow
              </button>
            </>
          )}
          {m === 'edit' && data.rev !== modal.rev && (
            <p className="bad">
              The workspace changed on another device. Reopen the node to review its latest
              settings.
            </p>
          )}
          {m === 'edit' && f && data.rev === modal.rev && (
            <Settings
              f={modal.draft || f}
              draft={!!modal.draft}
              id={modal.id}
              save={update}
              close={close}
              scripts={data.scripts}
            />
          )}
          {m === 'edge' && f && phoneUI && (data.rev === modal.rev ?
            <MobileConnection f={f} id={modal.id} save={update} close={close}/> : <p>Workflow changed. Reopen this connection.</p>)}
          {m === 'edge' && f && !phoneUI && (
            <>
              <p>
                Disconnect these nodes? Reconnect by dragging between ports.
              </p>
              <button
                className="secondary"
                onClick={() => {
                  update({ ...f, edges: f.edges.filter((e) => e[1] !== modal.id) })
                  close()
                }}
              >
                Disconnect
              </button>
            </>
          )}
          {m === 'add' && f && (
            <Library
              add={(k) => {
                if ((k==='script' || (phoneUI && k==='cmd')) && f.nodes.some(n=>n.id===modal.id)) {
                  return addNode(f, draft=>{
                    const node=draft.nodes.at(-1)
                    if(k==='cmd') node.value='custom:'
                    show({type:'edit',id:node.id,draft})
                  },modal.id,k)
                }
                if (f.nodes.some((n) => n.id === modal.id)) addNode(f, update, modal.id, k)
                close()
              }}
            />
          )}
          {m === 'settings' && <Preferences />}
          {m === 'devices' && <Devices {...{ data, call, open: show, refresh, lost }} />}
          {m === 'unpair' && (
            <>
              <p>
                This removes phone access and disables remote shutdown. Pair again with a new code.
              </p>
              <button
                className="danger"
                onClick={async () => {
                  if (await call('unpair')) {
                    if(window.Companion){window.Companion.reset();return}
                    close()
                    refresh()
                  }
                }}
              >
                Disconnect
              </button>
            </>
          )}
          {m === 'cmd' && (
            <>
              {phoneUI && !data.pc ? (
                <TerminalEntry cmd={data.cmd} open={() => show({ type: 'terminal' })} />
              ) : (
                <p>Run a command on the Windows hub. Results appear in Run output.</p>
              )}
              {!data.pc && window.Companion ? (
                <SavedCommands cmd={data.cmd} lost={lost} api={api}/>
              ) : <>
              <MobileTriggers {...{data,call,store,launch,select,saving}} />
              <h3>Approved scripts</h3>
              {data.scripts.map((name) => (
                <div className="row" key={name}>
                  <button
                    className="row item"
                    onClick={() => launch({ action: 'script', value: name })}
                  >
                    <FileCode2 />
                    {name}
                    <Play />
                  </button>
                  {data.pc && (
                    <Btn label="Revoke script" onClick={() => call('forget', { name })}>
                      <Trash2 />
                    </Btn>
                  )}
                </div>
              ))}
              {data.pc ? (
                <button className="secondary" onClick={() => show({ type: 'script' })}>
                  <Plus />
                  Approve script
                </button>
              ) : (
                !data.scripts.length && <p>No scripts approved on PC.</p>
              )}
              <h3>Power</h3>
              {data.pc || data.power ? (
                <button className="danger" onClick={() => launch({ action: 'power' })}>
                  <Power />
                  Shut down PC
                </button>
              ) : (
                <p>Enable phone shutdown in Devices on the PC.</p>
              )}
              </>}
              {data.shutdown > 0 && (
                <button className="secondary" onClick={() => call('cancel')}>
                  Cancel shutdown
                </button>
              )}
            </>
          )}
          {m === 'script' && (
            <form
              onSubmit={async (e) => {
                e.preventDefault()
                const input = Object.fromEntries(new FormData(e.target))
                if (await call('approve', input)) show({ type: 'cmd' })
              }}
            >
              <p>
                Anyone paired can run this file as your Windows user and read its output. Only
                approve trusted, non-interactive scripts without secrets. Changes require
                reapproval.
              </p>
              <label>
                Name
                <input required name="name" maxLength={32} />
              </label>
              <label>
                Absolute .cmd or .bat path
                <input name="path" required placeholder="A:\Scripts\daily.cmd" />
              </label>
              <button className="primary">Approve script</button>
            </form>
          )}
          {m === 'power' && (
            <>
              <p>
                Save your work first. This will request a Windows shutdown after a 60-second
                countdown. Open Commands to cancel during the countdown.
              </p>
              <button className="danger" onClick={() => launch(modal.input, true)}>
                Confirm shutdown
              </button>
            </>
          )}
          {!phoneUI && m === 'help' && (
            <>
              <img className="wordmark" src="/synk.svg" alt="Synk" />
              <h3>Build a workflow</h3>
              <p>
                Start with the manual trigger. Tap the plus beside a card to append a step. Tap any
                card to change its settings or choose a different parent. On a PC, you can also drag
                nodes and connect their ports.
              </p>
              <p>
                Use Arrange to tidy the desktop layout. On phones, steps appear in execution order.
                The editor saves to your PC automatically.
              </p>
              <h3>Run from either device</h3>
              <p>
                Pair your phone in Devices. The PC app must stay open. Phone scripts use four
                built-in browser commands and need the phone page open. Keep Synk open for live
                messages. Scripts and shutdown need PC approval.
              </p>
              <p>Ctrl + Enter runs the workflow. Ctrl + Z undoes the last edit.</p>
            </>
          )}
          {error && (
            <p role="alert" className="bad">
              {error}
            </p>
          )}
        </Modal>
      )}
      {toast && (!modal || (isPage && m !== 'terminal')) && (
        <div role="status" className="toast" onClick={() => notify('')}>
          {toast}
        </div>
      )}
    </main>
  )
}
createRoot(document.getElementById('root')).render(window.Pairing ? <Pairing/> : <App />)
