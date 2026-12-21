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
  History,
} from 'lucide-react'

const events = {
  plug: ['Charger connected', PlugZap],
  unplug: ['Charger disconnected', Unplug],
  join: ['Join Wi-Fi', Wifi],
  leave: ['Leave Wi-Fi', WifiOff],
}
const steps = {
  cmd: SquareTerminal,
  phone: Smartphone,
  log: FileText,
  desktop: Monitor,
  script: FileCode2,
  wait: Timer,
  power: Power,
  buzz: Vibrate,
  browser: Smartphone,
}
function status() {
  try {
    const info = JSON.parse(window.Companion.events())
    if (Array.isArray(info.rules)) return info
  } catch {}
  return { rules: [] }
}
function targets(data) {
  return [
    ...data.flows.map((f) => ({
      flow: f.id,
      key: data.eventKeys?.[f.id],
      name: f.title,
      desktop: false,
      blocked:
        f.nodes.length < 2 || f.nodes.length !== f.edges.length + 1
          ? 'Connect at least one action in the graph.'
          : f.nodes.some((n) => ['power', 'browser', 'buzz'].includes(n.kind))
            ? 'Choose a workflow without shutdown or interactive phone steps.'
            : f.nodes.some((n) => n.kind === 'script' && !data.scripts.includes(n.value))
              ? 'Approve the selected script on your PC first.'
              : '',
    })),
    ...data.mobileFlows.map((f) => ({ flow: f.key, key: f.key, name: f.name, desktop: true })),
  ]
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
        <h2>Flows</h2>
        <button className="primary" onClick={() => show({ type: 'create' })}>
          <Plus size={17} />
          New workflow
        </button>
      </div>
      <section className="flow-library">
        {options.map((item, i) => {
          const f = item.desktop ? data.mobileFlows[i - data.flows.length] : data.flows[i]
          const run = data.runs.find((r) => r.flow === item.flow)
          const Icon = item.desktop ? Monitor : Workflow
          const working = item.desktop
            ? data.mobileRun?.running && data.mobileRun.name === item.name
            : run?.status === 'Running'
          const actions = item.desktop ? [] : f.nodes.slice(1)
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
                      : (f.nodes.length === 1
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
                  (item.desktop ? data.mobileRun?.running : running || f.nodes.length === 1)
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
              {actions.length > 0 && (
                <button
                  className="action-strip"
                  aria-label={'View actions in ' + item.name}
                  onClick={() => openGraph({ ...item, id: f.id })}
                >
                  {actions.slice(0, 5).map((n) => {
                    const Symbol = steps[n.kind] || Zap
                    return (
                      <i
                        key={n.id}
                        className={
                          'kind-' +
                          n.kind +
                          ' ' +
                          (run?.rev === data.rev ? run?.steps?.[n.id] || '' : '')
                        }
                      >
                        <Symbol size={16} />
                      </i>
                    )
                  })}
                  {actions.length > 5 && <small>+{actions.length - 5}</small>}
                  <span>
                    View steps <ChevronRight size={14} />
                  </span>
                </button>
              )}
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
          <i className="event-glyph">
            <Zap size={20} />
          </i>
          <span>
            Run automatically
            <small>Trigger a flow with a charger or Wi‑Fi connection.</small>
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
            : !target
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
      {data.runs.length > 0 && (
        <section className="recent">
          <div className="home-title">
            <h3>Recent runs</h3>
            <button className="add-event" onClick={() => show({ type: 'history' })}>
              View all <ChevronRight size={15} />
            </button>
          </div>
          {data.runs.slice(0, 3).map((r) => (
            <button key={r.id} onClick={() => show({ type: 'history', runId: r.id })}>
              <History size={17} />
              <span>{r.title}</span>
              <small className={r.status}>{r.status}</small>
            </button>
          ))}
        </section>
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

export function EventForm({ data, rule, done }) {
  const [info, sync] = useState(status)
  const [event, choose] = useState(rule?.event || 'plug')
  const [ssid, setSSID] = useState(rule?.ssid || '')
  const options = targets(data)
  const [key, setKey] = useState(rule?.key || options.find((t) => !t.blocked)?.key || '')
  const [error, warn] = useState('')
  const wifi = ['join', 'leave'].includes(event)
  const target = options.find((t) => t.key && t.key === key)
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
  function save(mode) {
    const list = status().rules.filter((r) => r.id !== rule?.id)
    if (mode === 'pause') list.push({ ...rule, enabled: false })
    if (mode === 'enable') {
      if (!target || target.blocked || !target.key) return warn('Review the selected workflow first.')
      if (list.some((r) => r.event === event && r.key === key && r.ssid === (wifi ? ssid : '')))
        return warn('This trigger already exists.')
      if (list.length >= 30) return warn('You can save up to 30 triggers.')
      list.push({ ...target, id: crypto.randomUUID(), enabled: true, event, ssid: wifi ? ssid : '' })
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
      <h3>When this happens</h3>
      <div className="event-grid">
        {Object.entries(events).map(([k, [title, Icon]]) => (
          <button type="button" key={k} aria-pressed={event === k} onClick={() => choose(k)}>
            <Icon size={20} />
            {title}
          </button>
        ))}
      </div>
      {wifi && (
        <>
          <label>
            Wi-Fi name (SSID)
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
      <label>
        Run this workflow
        <select value={key} onChange={(e) => setKey(e.target.value)}>
          {!target && <option value="">Choose a workflow</option>}
          {options.map((t, i) => (
            <option key={i} value={t.key || ''} disabled={!t.key}>
              {t.name}
              {t.desktop ? ' · Windows' : ''}
            </option>
          ))}
        </select>
      </label>
      <p>
        {target?.blocked ||
          (!target
            ? 'Select a current workflow. If it changed, review its steps before enabling.'
            : 'Runs without confirmation. Android shows a notification while monitoring. The paired PC must be reachable when this happens.')}
      </p>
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
          !target ||
          !!target.blocked ||
          (wifi && (!info.permission || !info.location || !ssid.trim()))
        }
      >
        <Zap size={16} />
        {rule ? 'Save and enable' : 'Enable trigger'}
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
    </form>
  )
}
