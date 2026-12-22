import React, { useState } from 'react'
import { Plus, Pencil, Trash2, EllipsisVertical, Play, SquareTerminal } from 'lucide-react'

const storage = 'synk.commands.v1'
const valid = line => typeof line === 'string' && line.trim() && line.length <= 8191 && !/[\x00-\x1f\x7f]/.test(line)

export function read() {
  try {
    const list = JSON.parse(localStorage.getItem(storage) || '[]')
    if (Array.isArray(list) && list.every(x => typeof x?.id === 'string' && typeof x.name === 'string' && valid(x.line))) return list
  } catch {}
  return null
}

export default function SavedCommands({ cmd, lost, api }) {
  const [list, setList] = useState(read)
  const [draft, edit] = useState(null)
  const [removing, remove] = useState(null)
  const [error, warn] = useState('')
  const [menu, toggle] = useState(null)
  const [busy, running] = useState(null)
  const [result, show] = useState(null)
  function reset() { edit(null); remove(null); warn(''); toggle(null); show(null) }
  async function run(item) {
    if (busy || lost || !cmd?.approved || !cmd.quickRun) return
    reset()
    running(item.id)
    try {
      const {challenge}=await api('cmdchallenge',{line:item.line})
      const signature=window.Companion.signCMD(challenge)
      if (!signature) throw Error('Unlock this phone and try again.')
      const response=await api('cmdonce',{signature})
      show({...response,id:item.id})
    } catch(e) {
      show({id:item.id,ok:false,output:e.status===503?'Connection lost. Check the PC before retrying.':e.message})
    } finally { running(null) }
  }
  function commit(next) {
    try {
      localStorage.setItem(storage, JSON.stringify(next))
      setList(next)
      reset()
    } catch { warn('Could not save changes. Check storage on this phone.') }
  }
  function save(e) {
    e.preventDefault()
    const name = draft.name.trim()
    if (!name || !valid(draft.line)) return warn('Enter a name and a single line of CMD text.')
    if (list.some(x => x.id !== draft.id && x.name.toLowerCase() === name.toLowerCase()))
      return warn('Choose a different command name.')
    const entry = { ...draft, name, id: draft.id || crypto.randomUUID() }
    commit(draft.id ? list.map(x => x.id === entry.id ? entry : x) : [entry, ...list])
  }
  if (!list) return <p role="alert">Saved commands could not be read on this phone.</p>
  return <section className="saved-cmd">
    <div className="home-title">
      <h3>My commands</h3>
      {!draft && <button disabled={!!busy} className="primary" onClick={() => { reset(); edit({name:'',line:''}) }}>
        <Plus size={16}/>Add command
      </button>}
    </div>
    {draft && <form onSubmit={save} autoComplete="off">
      <label>Command name<input autoFocus required maxLength={60} value={draft.name}
        onChange={e=>edit({...draft,name:e.target.value})}/></label>
      <label>CMD command<input required maxLength={8191} autoCapitalize="none" autoCorrect="off"
        spellCheck={false} value={draft.line} onChange={e=>edit({...draft,line:e.target.value})}/></label>
      <small>Saved on this phone. Keep passwords and tokens out of commands.</small>
      <div className="row"><button className="secondary" type="button" onClick={reset}>Cancel</button>
        <button className="primary">Save command</button></div>
    </form>}
    {error && <p role="alert">{error}</p>}
    {!draft && !list.length && <div className="cmd-zero"><SquareTerminal size={27}/>
      <strong>No saved commands</strong><span>Save a Windows command to run it here.</span></div>}
    {!draft && !!list.length && (lost || !cmd?.approved || !cmd.quickRun) && <small>{lost?'PC offline. Reconnecting…':!cmd?.approved?'Approve CMD in Devices on your PC.':'Update Synk on your PC to run commands here.'}</small>}
    {!draft && list.map(item => <article key={item.id}>
      <div className="command-head">
        <strong>{item.name}</strong>
        <button className="primary" aria-label={'Run '+item.name} disabled={!!busy || lost || !cmd?.approved || !cmd.quickRun || removing===item.id} onClick={()=>run(item)}>
          <Play size={14} fill="currentColor"/>{busy===item.id?'Running…':'Run'}
        </button>
        <button className="more-cmd" disabled={!!busy} aria-label={'Options for '+item.name} aria-expanded={menu===item.id}
          onClick={()=>{remove(null);toggle(menu===item.id?null:item.id)}}><EllipsisVertical size={21}/></button>
      </div>
      {menu===item.id && <div className="row cmd-options">
        <button className="secondary" aria-label={'Edit '+item.name} onClick={()=>{reset();edit(item)}}><Pencil size={16}/>Edit</button>
        <button className="danger" aria-label={'Delete '+item.name} onClick={()=>{toggle(null);remove(item.id)}}><Trash2 size={16}/>Delete</button>
      </div>}
      <code dir="ltr">{item.line}</code>
      {removing===item.id && <div className="row">
        <span>Delete?</span><button className="secondary" onClick={reset}>Cancel</button>
        <button className="danger" onClick={()=>commit(list.filter(x=>x.id!==item.id))}>Delete</button>
      </div>}
      {result?.id===item.id && <div role="status" className="cmd-result">
        <strong>{result.ok?'Completed':'Could not complete'}</strong>
        <pre dir="ltr">{result.output}</pre>
      </div>}
    </article>)}
  </section>
}
