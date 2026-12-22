import React, {useState} from 'react'
const key = 'synk.preferences.v1'
const defaults = {theme:'system', size:'default', motion:true}
const media = matchMedia('(prefers-color-scheme: dark)')
function read() {
  try {return {...defaults, ...JSON.parse(localStorage.getItem(key)||'{}')}} catch {return defaults}
}
function apply(prefs) {
  const theme = window.synkNativeTheme || prefs.theme
  const dark = theme === 'dark' || (theme === 'system' && media.matches)
  window.Companion?.appearance?.(dark)
  window.Pairing?.appearance?.(dark)
  document.documentElement.dataset.theme = dark ? 'dark' : 'light'
  document.documentElement.dataset.textSize = prefs.size
  document.documentElement.dataset.motion = prefs.motion ? 'on' : 'off'
  document.documentElement.style.colorScheme = dark ? 'dark' : 'light'
}
apply(read())
media.addEventListener('change',()=>apply(read()))
window.addEventListener('synk-native-theme',()=>apply(read()))
export default function Preferences(){
  const [prefs,setPrefs]=useState(read)
  function update(values){
    const next={...prefs,...values}
    localStorage.setItem(key,JSON.stringify(next));setPrefs(next);apply(next)
  }
  return <section className="preferences">
    <div className="preferences-card"><h3>Appearance</h3>
      <p>Theme</p>
      {window.synkNativeTheme ? <p>Change the Windows theme using the gear in the desktop sidebar.</p> :
      <div className="preference-options">{['system','light','dark'].map(theme=><button key={theme} aria-pressed={prefs.theme===theme} onClick={()=>update({theme})}>{theme[0].toUpperCase()+theme.slice(1)}</button>)}</div>}
      <p>Text size</p><div className="preference-options">{['small','default','large'].map(size=><button key={size} aria-pressed={prefs.size===size} onClick={()=>update({size})}>{size[0].toUpperCase()+size.slice(1)}</button>)}</div>
      <label className="preference-switch"><span>Animations</span><input type="checkbox" checked={prefs.motion} onChange={e=>update({motion:e.target.checked})}/></label>
    </div>
    <div className="preferences-card"><h3>About Synk</h3><p>Version 1.2</p><button className="secondary" onClick={()=>update(defaults)}>Reset appearance</button></div>
  </section>
}
