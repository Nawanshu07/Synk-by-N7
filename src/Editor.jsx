import React, { useState, useEffect, useRef, useCallback, createContext, useContext } from 'react'
import {
  ReactFlow,
  ReactFlowProvider,
  Background,
  Handle,
  Position,
  BaseEdge,
  MarkerType,
  getBezierPath,
  useReactFlow,
  useNodesInitialized,
  useViewport,
  applyNodeChanges,
} from '@xyflow/react'
import {
  Monitor,
  Smartphone,
  FileTerminal,
  Terminal,
  FileCode2,
  Timer,
  NotebookText,
  Power,
  Bell,
  Vibrate,
  MousePointer2,
  Search,
  Plus,
  Minus,
  Maximize,
  Undo2,
  Redo2,
  Workflow,
  PanelLeftOpen,
  Check,
  LoaderCircle,
  CircleMinus,
  CircleAlert,
  Cable,
} from 'lucide-react'
import { groups, kinds, commands, makeNode } from './model'
export const icons = {
  start: MousePointer2,
  cmd: Terminal,
  script: FileCode2,
  browser: FileTerminal,
  phone: Smartphone,
  desktop: Bell,
  wait: Timer,
  log: NotebookText,
  power: Power,
  buzz: Vibrate,
}
export function Tile({ kind, size = 19 }) {
  const Icon = icons[kind]
  return (
    <span className={'tile ' + kind}>
      <Icon size={size} />
    </span>
  )
}
export function Btn({ label, children, cls = '', ...props }) {
  return (
    <button type="button" className={'iconbtn ' + cls} title={label} aria-label={label} {...props}>
      {children}
    </button>
  )
}
export function Library({ add, close }) {
  const [q, set] = useState('')
  const match = (k) => kinds[k].join(' ').toLowerCase().includes(q.trim().toLowerCase())
  return (
    <div className="library">
      <div className="row apart">
        <h3 aria-label="Synk node library">
          {close && window.chrome?.webview ? 'Nodes' : <img className="wordmark" src={close ? "/synk-dark.svg" : "/synk.svg"} alt="Synk" />}
        </h3>
        {close && (
          <Btn label="Collapse library" onClick={close}>
            Hide
          </Btn>
        )}
      </div>
      <label className="search">
        {!close && <Search size={16} />}
        <input
          value={q}
          onChange={(e) => set(e.target.value)}
          placeholder="Search nodes"
          type="search"
        />
      </label>
      {groups.map(
        ([name, items]) =>
          items.some(match) && (
            <section key={name}>
              <h5>{name}</h5>
              {items.filter(match).map((k) => (
                <button
                  className="libitem"
                  key={k}
                  draggable
                  onDragStart={(e) => {
                    e.dataTransfer.setData('application/x-node', k)
                    e.dataTransfer.effectAllowed = 'copy'
                  }}
                  onClick={() => add(k)}
                >
                  {!close && <Tile kind={k} />}
                  {kinds[k][0]}
                  {!close && <Plus size={15} />}
                </button>
              ))}
            </section>
          ),
      )}
      {!groups.some((g) => g[1].some(match)) && <p>No matching nodes</p>}
    </div>
  )
}
function StepState({ stage }) {
  const item = {
    done: [Check, 'Completed'],
    live: [LoaderCircle, 'Running'],
    failed: [CircleAlert, 'Failed'],
    skipped: [CircleMinus, 'Skipped'],
  }[stage]
  if (!item) return null
  const [Icon, label] = item
  return (
    <Icon
      aria-label={label}
      className={'step-state ' + stage + (stage === 'live' ? ' spin' : '')}
      size={16}
    />
  )
}
const Actions = createContext()
const Card = React.memo(function Card({ id, data: { node: n, vertical, stage, leaf }, selected }) {
  const { append } = useContext(Actions),
    k = n.kind
  const desc =
    { start:n.value==='mobile'?'Tap in CMD':null, cmd: commands[n.value] || (n.value.startsWith('custom:') ? n.value.slice(7) || 'Enter a command' : 'Saved · '+n.value), wait: n.value + ' seconds', script: n.value || 'Choose a script' }[k] ||
    kinds[k][2]
  return (
    <div className={'node ' + k + (selected ? ' selected' : '') + ' ' + (stage || '')}>
      {k !== 'start' && <Handle title="Drag to empty space to disconnect" type="target" position={vertical ? Position.Top : Position.Left} />}
      <div className="row nodebody">
        <Tile kind={k} size={20} />
        <div>
          <strong>{k==='start' && n.value==='mobile'?'CMD shortcut':kinds[k][0]}</strong>
          <small>{desc}</small>
        </div>
        <StepState stage={stage} />
      </div>
      <Handle title="Drag to connect or drop on empty space to detach a single wire" type="source" position={vertical ? Position.Bottom : Position.Right} />
      <button
          className={'nodrag addport ' + (leaf ? '' : 'branch ' ) + (vertical ? 'below' : '')}
          title="Add next node"
          aria-label="Add next node"
          onClick={(e) => {
            e.stopPropagation()
            append(id)
          }}
        >
          <Plus size={15} />
        </button>
    </div>
  )
})
function wireColor(stage) {
  return { live: '#FF905D', skipped: '#E6B46C', failed: '#FB948C', done: '#63D6AC' }[stage] || '#9F9997'
}
function Wire(props) {
  const color = wireColor(props.data.stage)
  const [path] = getBezierPath({ ...props, curvature: 0.42 })
  return (
    <>
      <BaseEdge
        markerEnd={props.markerEnd}
        id={props.id}
        path={path}
        style={{
          stroke: props.selected ? 'var(--accent)' : color,
          strokeWidth: 2.1,
        }}
        interactionWidth={22}
      />
      {props.data.stage && (
        <path
          key={props.data.runId}
          d={path}
          stroke={color}
          fill="none"
          pathLength="100"
          pointerEvents="none"
          className={'flow-trace ' + props.data.stage}
        />
      )}
    </>
  )
}
const nodeTypes = { card: Card },
  edgeTypes = { wire: Wire }
export function arrange(f) {
  const levels = { [f.nodes[0].id]: 0 }
  for (const n of f.nodes) for (const [a, b] of f.edges) if (levels[a] != null) levels[b] = levels[a] + 1
  const cols = {}
  for (const n of f.nodes) (cols[levels[n.id] ?? 0] ??= []).push(n.id)
  return {
    ...f,
    nodes: f.nodes.map((n) => {
      const i = levels[n.id] ?? 0,
        c = cols[i]
      return { ...n, x: i * 303, y: (c.indexOf(n.id) - (c.length - 1) / 2) * 192 + 100 }
    }),
  }
}
function Scale({ fit }) {
  const rf = useReactFlow(),
    { zoom } = useViewport()
  return (
    <div className="island row zoom">
      <Btn
        label="Zoom out"
        onClick={() =>
          rf.zoomOut({ duration: matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 160 })
        }
      >
        <Minus />
      </Btn>
      <span>{Math.round(zoom * 100)}%</span>
      <Btn
        label="Zoom in"
        onClick={() =>
          rf.zoomIn({ duration: matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 160 })
        }
      >
        <Plus />
      </Btn>
      <i />
      <Btn label="Fit workflow" onClick={fit}>
        <Maximize />
      </Btn>
    </div>
  )
}
function Canvas({
  flow,
  update,
  open,
  undo,
  redo,
  canUndo,
  canRedo,
  small,
  devices,
  library,
  toggle,
  phone,
  steps,
  runId,
}) {
  const rf = useReactFlow(),
    init = useNodesInitialized(),
    [nodes, setNodes] = useState([])
  const view = useRef(null),
    first = useRef(true)
  const motion = () => (matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 240)
  const fit = useCallback(() => {
    const el = view.current,
      ns = rf.getNodes()
    if (!el || !ns.length) return
    const bounds = rf.getNodesBounds(ns)
    const w = el.clientWidth,
      h = el.clientHeight
    const zoom = Math.max(
      0.12,
      Math.min(1.13, (w - 72) / (bounds.width + 54), (h - 154) / bounds.height),
    )
    rf.setViewport(
      {
        x: (w - (bounds.width + 50) * zoom) / 2 - bounds.x * zoom,
        y: (h - bounds.height * zoom) / 2 - bounds.y * zoom,
        zoom,
      },
      { duration: first.current ? 0 : motion() },
    )
  }, [rf])
  const refit = () => setTimeout(fit, 60)
  useEffect(() => {
    if (!init) return
    fit()
    first.current = false
    let disposed = false
    if (window.chrome?.webview) document.fonts.ready.then(()=>requestAnimationFrame(()=>requestAnimationFrame(()=>{
      if(!disposed && view.current) view.current.dataset.synkReady='true'
    })))
    const observer = new ResizeObserver(() => fit())
    observer.observe(view.current)
    return () => { disposed=true; observer.disconnect() }
  }, [init, fit, flow.id, small, flow.nodes.length])
  const stages = steps || {}
  useEffect(() => {
    setNodes((old) =>
      flow.nodes.map((n) => {
        const s = old.find((o) => o.id === n.id)
        const pos = { x: n.x, y: n.y }
        return {
          id: n.id,
          type: 'card',
          ariaLabel: 'Edit ' + kinds[n.kind][0],
          domAttributes: {
            onKeyDownCapture: (event) => {
              if (event.key !== 'Enter' || event.target !== event.currentTarget || event.ctrlKey) return
              event.stopPropagation()
              event.preventDefault()
              edit(n.id)
            },
          },
          position: pos,
          selected: s?.selected || false,
          data: {
            node: n,
            vertical: small,
            stage: stages[n.id],
            leaf: !flow.edges.some((e) => e[0] === n.id),
          },
        }
      }),
    )
  }, [flow, small, steps])
  const edit = (id) => open({ type: 'edit', id }),
    append = (id) => open({ type: 'add', id })
  const add = (kind, pos) => {
    const parent = rf.getNodes().find((n) => n.selected)?.id || flow.nodes.at(-1).id
    if (kind === 'script') return addNode(flow,draft=>open({type:'edit',id:draft.nodes.at(-1).id,draft}),parent,kind,pos)
    addNode(flow, update, parent, kind, pos)
    refit()
  }
  const edges = flow.edges.map(([source, target]) => ({
    id: source + '-' + target,
    source,
    target,
    type: 'wire',
    markerEnd: {
      type: MarkerType.Arrow,
      width: 10,
      height: 10,
      color: wireColor(stages[target]),
    },
    data: { stage: stages[target], runId },
  }))
  function detachOnDrop(event, state, wire) {
    if (state.isValid || !event.target?.closest?.('.react-flow__pane') || state.toNode) return
    const handle = state.fromHandle
    if (!wire && !handle) return
    const matches = flow.edges.filter(([a,b]) => wire ? b === wire.target :
      handle.type === 'target' ? b === handle.nodeId : a === handle.nodeId)
    if (matches.length === 1) update({...flow, edges:flow.edges.filter(edge => edge !== matches[0])})
    else if (matches.length > 1) update(null, 'Drag the input dot of the branch to disconnect it.')
  }
  const drop = (e) => {
    e.preventDefault()
    let k = e.dataTransfer.getData('application/x-node')
    if (!Object.hasOwn(kinds, k) || k === 'start') return
    const p = rf.screenToFlowPosition({ x: e.clientX, y: e.clientY })
    add(k, { x: p.x - 110, y: p.y - 44 })
  }
  return (
    <>
      <div className={'shelf ' + (library && !small ? '' : 'closed')}>
        {library && !small && <Library add={add} close={toggle} />}
      </div>
      <div
        className="canvas"
        ref={view}
        onDragOver={(e) => {
          e.preventDefault()
          e.dataTransfer.dropEffect = 'copy'
        }}
        onDrop={drop}
      >
        <Actions.Provider value={{ append }}>
          <ReactFlow
            nodes={nodes}
            edges={edges}
            nodeTypes={nodeTypes}
            edgeTypes={edgeTypes}
            minZoom={0.12}
            maxZoom={2}
            nodesDraggable={!small}
            deleteKeyCode={null}
            onNodesChange={(c) => setNodes((ns) => applyNodeChanges(c, ns))}
            onNodeClick={(e, n) => edit(n.id)}
            onNodeDragStop={(e, n, ns) =>
              update({
                ...flow,
                nodes: flow.nodes.map((x) => ({ ...x, ...ns.find((a) => a.id === x.id)?.position })),
              })
            }
            onEdgeClick={(e, w) => open({ type: 'edge', id: w.target })}
            onConnectEnd={(event,state) => detachOnDrop(event,state)}
            onReconnect={(edge,{source,target}) => connect({...flow, edges:flow.edges.filter(e => e[1] !== edge.target)},update,source,target)}
            onReconnectEnd={(event,edge,handle,state) => detachOnDrop(event,state,edge)}
            onConnect={({ source, target }) => connect(flow, update, source, target)}
            onNodeDoubleClick={(e, n) => edit(n.id)}
            onlyRenderVisibleElements={false}
            proOptions={{ hideAttribution: true }}
            zoomOnDoubleClick={false}
          >
            <Background color="#cbc8b8" gap={22} size={1.05} />
          </ReactFlow>
        </Actions.Provider>
        <div className="row tools island">
          {!small && !library && (
            <>
              <Btn label="Show library" onClick={toggle}>
                <PanelLeftOpen />
              </Btn>
              <i />
            </>
          )}
          <button
            className="addbtn"
            onClick={() => append(rf.getNodes().find((n) => n.selected)?.id || flow.nodes.at(-1).id)}
          >
            <Plus />
            Add node
          </button>
          <i />
          <Btn label="Undo" disabled={!canUndo} onClick={undo}>
            <Undo2 />
          </Btn>
          <Btn label="Redo" disabled={!canRedo} onClick={redo}>
            <Redo2 />
          </Btn>
          {!small && (
            <>
              <i />
              <Btn
                label="Arrange nodes"
                onClick={() => {
                  update(arrange(flow))
                  refit()
                }}
              >
                <Workflow />
                Arrange
              </Btn>
            </>
          )}
        </div>
        <Scale fit={fit} />
        <button className="island pair row" onClick={devices}>
          <Monitor />
          <b className="dot" />
          This PC
          <i />
          <Smartphone />
          {phone}
        </button>
      </div>
    </>
  )
}
export function order(f) {
  const ids = []
  function visit(id) {
    if (ids.includes(id)) return
    ids.push(id)
    f.edges.filter((e) => e[0] === id).forEach((e) => visit(e[1]))
  }
  f.nodes.forEach((n) => visit(n.id))
  return ids
}
export function connect(f, update, a, b) {
  if (a === b || b === f.nodes[0].id) return
  const edges = [...f.edges.filter((e) => e[1] !== b), [a, b]]
  let x = a
  while (x) {
    if (x === b) return update(null, 'A connection cannot loop back on itself.')
    x = edges.find((e) => e[1] === x)?.[0]
  }
  update({ ...f, edges })
}
export function addNode(f, update, id, kind, pos) {
  const a = f.nodes.find((n) => n.id === id)
  const n = makeNode(
    kind,
    crypto.randomUUID(),
    Math.round(pos?.x ?? a.x + 302),
    Math.round(pos?.y ?? a.y),
  )
  if (!pos)
    while (f.nodes.some((t) => Math.abs(t.x - n.x) < 240 && Math.abs(t.y - n.y) < 135)) n.y += 180
  const next = { ...f, nodes: [...f.nodes, n], edges: [...f.edges, [a.id, n.id]] }
  update(next, true)
}
function Mobile({ flow, open, steps, undo, redo, canUndo, canRedo, eventLabel, rules }) {
  const ids = order(flow)
  const stepsRef = useRef(null),
    len = useRef(ids.length)
  useEffect(() => {
    if (len.current < ids.length)
      stepsRef.current?.querySelector('[data-last="true"]')?.scrollIntoView({
        block: 'nearest',
        behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth',
      })
    len.current = ids.length
  }, [ids.length])
  return (
    <div className="mobile">
      <div className="row mbar">
        <button className="addbtn" onClick={() => open({ type: 'add', id: ids.at(-1) })}>
          <Plus />
          Add node
        </button>
        <span className="spacer" />
        <Btn label="Undo" disabled={!canUndo} onClick={undo}>
          <Undo2 />
        </Btn>
        <Btn label="Redo" disabled={!canRedo} onClick={redo}>
          <Redo2 />
        </Btn>
      </div>
      <div className="msteps" ref={stepsRef}>
        {ids.map((id, i) => {
          const n = flow.nodes.find((x) => x.id === id),
            k = n.kind,
            parent = flow.edges.find((e) => e[1] === id)?.[0],
            after = flow.nodes.find((x) => x.id === parent)
          if(k==='start') return <div className="flow-start" key={id}>
            <strong>{eventLabel || 'Tap Run to start'}</strong>
            {rules.map(r=><button key={r.id} onClick={()=>open({type:'event',rule:r})}>{r.label} · {r.enabled?'Manage':'Paused'}</button>)}
            {!rules.length && ids.length>1 && window.Companion && <button onClick={()=>open({type:'event',flow:flow.id})}>Add automatic trigger</button>}
            {ids.length===1 && <button onClick={()=>open({type:'add',id})}><Plus size={16}/>Add next node</button>}
          </div>
          const desc =
            { start:n.value==='mobile'?'Tap in CMD':null, cmd: commands[n.value] || (n.value.startsWith('custom:') ? n.value.slice(7) || 'Enter a command' : 'Saved · '+n.value), wait: n.value + ' seconds', script: n.value || 'Choose a script' }[
              k
            ] || kinds[k][2]
          return (
            <div
              key={id}
              className="mstep"
              style={{ '--order': Math.min(i, 6) }}
              data-last={id === flow.nodes.at(-1).id}
            >
              <span className={'number ' + (steps?.[id] || '')}>{String(i).padStart(2, '0')}</span>
              <div className={'node ' + k + ' ' + (steps?.[id] || '')}>
                <button className="mobileedit" onClick={() => open({ type: 'edit', id })}>
                  <div className="row nodebody">
                    <Tile kind={k} size={20} />
                    <div>
                      <strong>{k==='start' && eventLabel ? eventLabel : k==='start' && n.value==='mobile'?'CMD shortcut':kinds[k][0]}</strong>
                      <small>{k==='start' && eventLabel ? 'Phone trigger · manage in Flows' : desc}</small>
                    </div>
                    <StepState stage={steps?.[id]} />
                  </div>
                </button>
                <Btn label="Add next node" cls="mobileadd" onClick={() => open({ type: 'add', id })}>
                  <Plus />
                </Btn>
              </div>
              {i > 0 && (
                <button className="mparent" onClick={() => open({ type: 'edge', id })}>
                  {after ? (
                    <>
                      <Cable size={13} />
                      {after.kind==='start' ? (i===1?'First action':'Branch from start') : 'After step '+ids.indexOf(parent)+' · '+kinds[after.kind][0]}
                    </>
                  ) : (
                    'Disconnected · tap to connect'
                  )}
                </button>
              )}
            </div>
          )
        })}
      </div>
    </div>
  )
}
export default function Editor(p) {
  if (p.small) return <Mobile {...p} />
  return (
    <ReactFlowProvider>
      <Canvas {...p} />
    </ReactFlowProvider>
  )
}
