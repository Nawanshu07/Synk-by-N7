import React, { useState } from 'react'
import { Plus, Pencil, Trash2, ArrowRight, SquareTerminal } from 'lucide-react'

const storage = 'synk.commands.v1'
const valid = line => typeof line === 'string' && line.trim() && line.length <= 8191 && !/[\x00-\x1f\x7f]/.test(line)

function read() {
  try {
    const list = JSON.parse(localStorage.getItem(storage) || '[]')
    if (Array.isArray(list) && list.every(x => typeof x?.id === 'string' && typeof x.name === 'string' && valid(x.line))) return list
  } catch {}
  return null
}

export default function SavedCommands({ cmd, lost, open }) {
  const [list, setList] = useState(read)
  const [draft, edit] = useState(null)
  const [removing, remove] = useState(null)
  const [error, warn] = useState('')
  function reset() { edit(null); remove(null); warn('') }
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
      {!draft && <button className="primary" onClick={() => { reset(); edit({name:'',line:''}) }}>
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
      <strong>No saved commands</strong><span>Add a command to reuse it in your PC terminal.</span></div>}
    {!draft && list.length > 0 && <small>{!cmd?.approved ? 'Approve CMD on the paired PC to run saved commands.' : 'Open a command in the terminal, then press Enter to run it.'}</small>}
    {!draft && list.map(item => <article key={item.id}>
      <strong>{item.name}</strong><code dir="ltr">{item.line}</code>
      {removing === item.id ? <div className="row">
        <span>Delete?</span><button className="secondary" onClick={reset}>Cancel</button>
        <button className="danger" onClick={()=>commit(list.filter(x=>x.id!==item.id))}>Delete</button>
      </div> : <div className="row">
        <button aria-label={'Edit '+item.name} onClick={()=>{reset();edit(item)}}><Pencil size={17}/></button>
        <button aria-label={'Delete '+item.name} onClick={()=>remove(item.id)}><Trash2 size={17}/></button>
        <button className="primary" disabled={lost || !cmd?.approved} onClick={()=>open(item.line)}>Open in CMD <ArrowRight size={15}/></button>
      </div>}
    </article>)}
  </section>
}
