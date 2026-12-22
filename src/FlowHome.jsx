import React, { useState, useEffect } from 'react'
import {
  Play,
  Plus,
  Workflow,
  Monitor,
  Wifi,
  WifiOff,
  PlugZap,
  Unplug,
  Zap,
  ChevronRight,
  Trash2,
  Settings2,
  SquareTerminal,
  Smartphone,
  FileText,
  Timer,
  FileCode2,
  Power,
  Vibrate,
  LoaderCircle,
} from 'lucide-react'

import { makeNode, commands, kinds } from './model'
import { read as savedCommands } from './SavedCommands'
import { order } from './Editor'

export function removeTriggers(flow) {
  const rules = status().rules
  const keep = rules.filter(r => r.desktop || r.flow !== flow)
  return keep.length === rules.length || window.Companion.saveEvents(JSON.stringify(keep)) !== false
}

const events = {
  plug: ['Charger connected', PlugZap],
  unplug: ['Charger disconnected', Unplug],
  join: ['Join Wi-Fi', Wifi],
  leave: ['Leave Wi-Fi', WifiOff],
}
function needsApproval(data,f) {
  return f?.nodes.some(n=>n.kind==='cmd' && n.value.startsWith('custom:')) && !data.commandApprovals?.includes(f.id)
}
function status() {
  try {
    const info = JSON.parse(window.Companion.events())
    if (Array.isArray(info.rules)) return info
  } catch {}
  return { rules: [] }
}
export function phoneRules(id) {
  return status().rules.filter(r=>!r.desktop && r.flow===id).map(r=>({...r,label:events[r.event][0]+(r.ssid?' · '+r.ssid:'')}))
}
function targets(data) {
  return [
    ...data.flows.map((f) => ({
      flow: f.id,
      key: data.eventKeys?.[f.id],
      name: f.title,
      desktop: false,
      pending: needsApproval(data,f),
      blocked:
        f.nodes.length < 2 || f.nodes.length !== f.edges.length + 1
          ? 'Connect at least one action in the graph.'
          : f.nodes.some((n) => ['power', 'browser', 'buzz'].includes(n.kind))
            ? 'Tap Run instead. Shutdown needs confirmation. Vibration and phone scripts need Synk open on the phone.'
            : f.nodes.some((n) => n.kind === 'script' && !data.scripts.includes(n.value))
              ? 'Approve the selected script on your PC first.'
              : '',
    })),
    ...data.mobileFlows.map((f) => ({ flow: f.key, key: f.key, name: f.name, desktop: true })),
  ]
}
export function currentRun(data,flow) {
  if (!flow || flow.nodes.some(n=>n.kind==='script' && !data.scripts.includes(n.value))) return null
  return data.runs.find(r=>r.flow===flow.id && (r.flowKey ? r.flowKey===data.eventKeys?.[flow.id] : r.rev===data.rev))
}
export function FlowHome({ data, select, show, launch, call, disabled, lost, editingEvent }) {
  const [info, sync] = useState(status)
  useEffect(() => {
    if (editingEvent) return
    sync(status())
    const timer = setInterval(() => sync(status()), 1800)
    return () => clearInterval(timer)
  }, [editingEvent])
  const options = targets(data)
  const running = data.runs[0]?.status === 'Running'
  const openGraph = (item, source = '') =>
    item.desktop
      ? show({ type: 'pcgraph', key: item.key, id: item.id, source })
      : select(item.flow, source)
  return (
    <section className="phone-page flow-home backward">
      <div className="home-top">
        <img src="/synk.svg" alt="Synk" />
        <button className="link-status" onClick={() => show({ type: 'devices' })}>
          <span className={lost ? 'offline' : ''}>
            {lost ? 'Reconnecting' : data.internet ? 'Internet connected' : 'PC connected'}
          </span>
          <ChevronRight size={14} />
        </button>
      </div>
      <div className="home-title">
        <h2>My <em>flows</em></h2>
        <button className="primary" onClick={() => show({ type: 'create' })}>
          <Plus size={17} />
          New workflow
        </button>
      </div>
      <section className="flow-library">
        {!options.length && <button className="event-new" onClick={() => show({type:'event'})}>
          <Zap size={20}/><span>Create your first automation<small>Choose when it starts and what your PC does.</small></span>
        </button>}
        {options.map((item, i) => {
          const f = item.desktop ? data.mobileFlows[i - data.flows.length] : data.flows[i]
          const run = !item.desktop && currentRun(data,f)
          const Icon = item.desktop ? Monitor : Workflow
          const working = item.desktop
            ? data.mobileRun?.running && data.mobileRun.name === item.name
            : run?.status === 'Running'

          return (
            <div
              className={
                'run-row' + (working ? ' working' : '') + (item.desktop ? ' windows-row' : '')
              }
              key={f.id}
              style={{ '--order': Math.min(i, 5) }}
            >
              <button
                className="flow-name"
                aria-label={'Open ' + item.name + ' graph'}
                onClick={() => openGraph({ ...item, id: f.id })}
              >
                <i>
                  <Icon size={21} />
                </i>
                <span>
                  {item.name}
                  <ChevronRight size={14} />
                  <small>
                    {item.desktop
                      ? 'Windows workflow'
                      : item.pending ? 'Approve on PC · Devices' : (f.nodes.length === 1
                          ? 'Add an action'
                          : f.nodes.length - 1 + (f.nodes.length === 2 ? ' action' : ' actions')) +
                        (run ? ' · ' + run.status : '')}
                  </small>
                </span>
              </button>
              <button
                className="run-now"
                aria-label={'Run ' + item.name}
                disabled={
                  disabled ||
                  item.pending || (item.desktop ? data.mobileRun?.running : running || f.nodes.length === 1)
                }
                onClick={() => (item.desktop ? call('mobile', { id: f.id }) : launch({ flow: f.id }))}
              >
                {working ? (
                  <LoaderCircle className="spin" size={17} />
                ) : (
                  <Play size={13} fill="currentColor" />
                )}
                {working ? 'Running' : 'Run'}
              </button>
              {!item.desktop && <button className="delete-flow" aria-label={'Delete ' + item.name}
                disabled={disabled || running} onClick={() => show({type:'remove', flow:f.id})}>
                <Trash2 size={17}/>
              </button>}

            </div>
          )
        })}
      </section>
      {data.mobileRun && (
        <p role="status">
          {data.mobileRun.name} · {data.mobileRun.status}
        </p>
      )}
      <div className="home-title">
        <h3>Phone triggers</h3>
        <button className="add-event" onClick={() => show({ type: 'event' })}>
          <Plus size={16} />
          Add trigger
        </button>
      </div>
      {!info.rules.length ? (
        <button className="event-new" onClick={() => show({ type: 'event' })}>
          <svg className="trigger-sketch" viewBox="0 0 74 70" fill="none" stroke="currentColor"
            strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d="M13 36C10 6 57 4 58 34C60 63 16 67 13 36Z" stroke="none" fill="#ffd0ae"/>
            <path d="M38 13C61 14 65 52 39 56C10 60 5 12 38 13ZM36 7l1-5M18 13l-4-6M9 23l-6-3M8 43l-6 2M19 57l-5 7M35 61v6M51 56l4 5M61 44l7 1"/>
            <path d="M40 19L24 38L35 36L31 51L48 30L37 32Z" fill="#fff9ee" stroke="#292624"/>
            <path d="M61 4Q61 15 71 15Q61 15 61 25Q61 15 52 15Q61 15 61 4Z" fill="currentColor"/>
          </svg>
          <span>
            Run automatically
            <small>Connect a charger or join a Wi‑Fi network.</small>
          </span>
          <ChevronRight size={18} />
        </button>
      ) : (
        info.rules.map((r) => {
          const Icon = events[r.event][1]
          const target = options.find((t) => t.key === r.key)
          const edit = () => show({ type: 'event', rule: r })
          const state = !r.enabled
            ? 'Paused'
            : target?.pending ? 'Approve on PC' : !target
              ? 'Review'
              : r.ssid && (!info.permission || !info.location)
                ? 'Location off'
                : info.active
                  ? 'On'
                  : 'Stopped'
          return (
            <div className="event-new" key={r.id}>
              <button
                className="event-title"
                onClick={() =>
                  target
                    ? openGraph(target, events[r.event][0] + (r.ssid ? ' · ' + r.ssid : ''))
                    : edit()
                }
              >
                <Icon size={20} />
                <span>
                  {events[r.event][0]}
                  {r.ssid ? ' · ' + r.ssid : ''}
                  <small>{target?.name || r.name}</small>
                </span>
              </button>
              <button
                className="event-options"
                aria-label={'Manage ' + events[r.event][0] + ' for ' + r.name}
                onClick={edit}
              >
                <span className={state === 'On' ? 'enabled' : ''}>{state}</span>
                <Settings2 size={18} />
              </button>
            </div>
          )
        })
      )}
      {info.last && (
        <p className="event-log" role="status">
          {info.last}
        </p>
      )}
    </section>
  )
}

export function PCGraph({ data, modal }) {
  const f = data.mobileFlows.find((x) => (modal.key ? x.key === modal.key : x.id === modal.id))
  if (!f?.nodes) return <p>Open this workflow on the Windows PC to view its graph.</p>
  const visited = new Set(),
    steps = []
  function add(n) {
    if (visited.has(n)) return
    visited.add(n)
    const edges = f.links.filter((l) => l.From === n)
    steps.push({ n, edges })
    edges.forEach((l) => add(l.To))
  }
  add(f.start)
  const number = (n) => steps.findIndex((s) => s.n === n) + 1
  return (
    <div className="pc-steps">
      <h3>{f.name}</h3>
      {steps.map(({ n, edges }, i) => (
        <div key={n} className={steps[i - 1]?.edges.some((l) => l.To === n) ? 'linked' : ''}>
          <b>{i + 1}</b>
          {n === f.start ? modal.source || 'Mobile trigger' : f.nodes[n]}
          <small>
            {edges
              .map(
                (l) =>
                  (f.nodes[n] === 'If / Else' ? (l.Otherwise ? 'False ' : 'True ') : '') +
                  '→ ' +
                  number(l.To),
              )
              .join('  ')}
          </small>
        </div>
      ))}
      <p>Edit Windows workflow steps on your PC.</p>
    </div>
  )
}

export function EventForm({ data, rule, flow, done, store, saving }) {
  const [info, sync] = useState(status)
  const [event, choose] = useState(rule?.event || 'plug')
  const [ssid, setSSID] = useState(rule?.ssid || '')
  const options = targets(data)
  const [key, setKey] = useState(rule?.key || options.find(t=>t.flow===flow && !t.blocked)?.key || '')
  const [line, type] = useState('')
  const custom = key === 'custom'
  const saved = savedCommands() || []
  const [error, warn] = useState('')
  const wifi = ['join', 'leave'].includes(event)
  const target = options.find((t) => t.key && t.key === key)
  const [name, rename] = useState('')
  const script = key.startsWith('script:') && data.scripts.includes(key.slice(7)) ? key.slice(7) : ''
  const label = custom ? name.trim() || 'Custom command' : script
  const ready = custom ? !!(line.trim() && name.trim() && line.length <= 493) : script || (target && !target.blocked)
  const selectedFlow = data.flows.find(f=>f.id===target?.flow)
  const sequence = selectedFlow ? order(selectedFlow).slice(1).map(id=>{
    const n=selectedFlow.nodes.find(n=>n.id===id)
    return n.kind==='cmd' ? commands[n.value] || n.value.replace(/^custom:/,'') : n.kind==='script' ? n.value : n.kind==='wait' ? 'Wait '+n.value+' seconds' : kinds[n.kind][0]
  }) : []
  const summary = ['When I plug in my phone', 'When I unplug my phone', 'When I join ', 'When I leave '][Object.keys(events).indexOf(event)] + (wifi ? ssid || 'Wi-Fi' : '')
  useEffect(() => {
    if (!wifi) return
    const update = () => {
      const state = status()
      state.wifi = window.Companion?.wifiName?.() || state.wifi
      sync(state)
    }
    update()
    const timer = setInterval(update, 1200)
    return () => clearInterval(timer)
  }, [wifi])
  if (!window.Companion?.saveEvents)
    return <p>Open the updated Android app to monitor charging and Wi-Fi events.</p>
  async function save(mode) {
    if (saving) return
    warn("")
    const list = status().rules.filter((r) => r.id !== rule?.id)
    if (mode === 'pause') list.push({ ...rule, enabled: false })
    if (mode === 'enable') {
      if (!ready) return warn('Choose a PC action or workflow.')
      if (custom && !data.commandApprovals) return warn('Install Synk Beta 21 or newer on your PC first.')
      if (list.some((r) => r.event === event && r.key === key && r.ssid === (wifi ? ssid : '')))
        return warn('This trigger already exists.')
      if (list.length >= 30) return warn('You can save up to 30 triggers.')
      let selected = target
      if (label) {
        const id = crypto.randomUUID()
        const title = (name.trim() || label).slice(0,55)
        const flow = {id, title, nodes:[
          {...makeNode('start','a',0,0), value:''},
          {...makeNode(script ? 'script' : 'cmd','b',302,0), value:script || 'custom:'+line}
        ], edges:[['a','b']]}
        const saved = await store([...data.flows, flow])
        if (!saved) return
        selected = targets(saved).find(t => t.flow === id)
        if (!selected?.key) return warn('Workflow saved. Update Synk on Windows to enable triggers.')
        setKey(selected.key)
      }
      if (list.some(r=>r.enabled && r.event===event && r.ssid===(wifi?ssid:'') && r.flow===selected.flow)) return warn('This trigger already exists.')
      list.push({ ...selected, id: crypto.randomUUID(), enabled: true, event, ssid: wifi ? ssid : '' })
    }
    if (window.Companion.saveEvents(JSON.stringify(list)) === false)
      return warn('Could not save. Update both apps and check the connection.')
    done()
  }
  return (
    <form
      className="event-form"
      onSubmit={(e) => {
        e.preventDefault()
        save('enable')
      }}
    >
      <fieldset disabled={saving}>
      <h3>When this happens</h3>
      <div className="event-grid">
        {Object.entries(events).map(([k, [title, Icon]]) => (
          <button type="button" key={k} aria-label={title} aria-pressed={event === k} onClick={() => choose(k)}>
            <Icon size={20} />
            {k==='plug'?'Plug in':k==='unplug'?'Unplug':title}
          </button>
        ))}
      </div>
      {wifi && (
        <>
          <label>
            Wi-Fi name
            <input
              value={ssid}
              maxLength={32}
              required
              onChange={(e) => setSSID(e.target.value)}
              placeholder="Exact network name"
            />
          </label>
          {!info.permission ? (
            <>
              <p>
                Android needs precise location permission to read the Wi-Fi name. Synk keeps that name
                on your phone.
              </p>
              <button
                type="button"
                className="secondary"
                onClick={() => window.Companion.wifiPermission()}
              >
                Allow Wi-Fi detection
              </button>
            </>
          ) : !info.location ? (
            <p>Turn on Location in Android settings.</p>
          ) : (
            info.wifi && (
              <button type="button" className="secondary" onClick={() => setSSID(info.wifi)}>
                Use {info.wifi}
              </button>
            )
          )}
        </>
      )}
      <h3>Run on my PC</h3>
      <div className="event-actions">
        <button type="button" aria-pressed={custom} onClick={()=>{setKey('custom');warn('')}}><SquareTerminal size={19}/>Custom command</button>
        {options.filter(t=>t.key && !t.blocked).map(t=>
          <button type="button" key={t.key} aria-pressed={key===t.key} onClick={()=>{setKey(t.key);warn('')}}><Workflow size={18}/>{t.name}</button>)}
        {data.scripts.map(s=><button type="button" key={s} aria-pressed={key==='script:'+s} onClick={()=>setKey('script:'+s)}><FileCode2 size={18}/>{s}</button>)}
      </div>
      {custom && <div className="custom-fields">
        {!!saved.length && <label>Use a saved command<select value="" onChange={e=>{
          const c=saved.find(x=>x.id===e.target.value)
          if(c){type(c.line);rename(c.name.slice(0,55))}
        }}><option value="">Choose from My commands</option>{saved.map(c=><option key={c.id} value={c.id}>{c.name}</option>)}</select></label>}
        <label>Workflow name<input required maxLength={55} value={name} placeholder="Evening backup" onChange={e=>rename(e.target.value)}/></label>
        <label>CMD command<input required dir="ltr" spellCheck={false} autoCapitalize="none" autoCorrect="off" maxLength={493} placeholder="Enter one Windows command" value={line} onChange={e=>type(e.target.value)}/></label>
        <small>{line.length>493 ? 'Shorten the command to 493 characters.' : 'Shared with this PC. Keep passwords and tokens out of commands.'}</small>
      </div>}
      {rule && !target && !label && <p>Workflow changed. Choose it again to review its steps.</p>}
      {ready && <div className="trigger-preview">
        <span>{summary}</span><strong>{label || target.name}</strong>
        {custom && <code>{line}</code>}
        {!!sequence.length && <ol>{sequence.map((step,i)=><li key={i}>{step}</li>)}</ol>}
        <small>{custom || target?.pending ? 'Before this can run, open Devices on your PC and approve the command.' : 'Runs automatically when the PC is reachable.'}</small>
      </div>}
      {wifi && (
        <p>
          Use a trusted network. Different routers can share a name.
          {event === 'leave' && !data.internet
            ? ' Use Internet mode to reach the PC after leaving Wi-Fi.'
            : ''}
        </p>
      )}
      {error && <p className="bad">{error}</p>}
      <button
        className="primary"
        disabled={
          saving || !ready ||
          (wifi && (!info.permission || !info.location || !ssid.trim()))
        }
      >
        <Zap size={16} />
        {custom || target?.pending ? 'Save for PC approval' : rule ? 'Save and enable' : 'Enable trigger'}
      </button>
      {rule && (
        <div className="row actions">
          {rule.enabled && (
            <button type="button" className="secondary" onClick={() => save('pause')}>
              Pause
            </button>
          )}
          <button type="button" className="danger" onClick={() => save('remove')}>
            <Trash2 size={15} />
            Remove
          </button>
        </div>
      )}
      </fieldset>
    </form>
  )
}
