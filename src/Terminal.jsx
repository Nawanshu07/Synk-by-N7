import React, { useEffect, useRef, useState } from 'react'
import { Terminal } from '@xterm/xterm'
import { FitAddon } from '@xterm/addon-fit'
import {
  ArrowRight,
  TerminalSquare,
  ShieldCheck,
  RefreshCw,
  Unplug,
  ArrowUp,
  ArrowDown,
  ArrowLeft,
  CornerDownLeft,
  Keyboard,
  Monitor,
  Settings2,
} from 'lucide-react'
import '@xterm/xterm/css/xterm.css'
import { pairedTerminal } from './paired-terminal'

function useServer(api) {
  const [info, set] = useState(null)
  const check = () => {
    set(null)
    api('sshinfo', {})
      .then(set)
      .catch(() => set({ error: true }))
  }
  useEffect(() => {
    check()
  }, [])
  return [info, check]
}

export function ServerCheck({ api }) {
  const [info, check] = useServer(api)
  return (
    <details className="ssh-check">
      <summary>
        Android terminal <small>{info?.keys?.length ? 'Host key found' : 'Setup'}</small>
      </summary>
      <p>
        {!info
          ? 'Checking this PC…'
          : info.error
            ? 'Unable to read SSH settings.'
            : info.keys.length
              ? 'Host key found on ' +
                info.host +
                '. Open CMD → Terminal in Synk for Android and sign in to Windows.'
              : 'Enable OpenSSH Server in Windows Optional Features, then start OpenSSH SSH Server in Services.'}
      </p>
      <p>
        Use a trusted private network or Tailscale. SSH uses your Windows account separately from
        Synk pairing.
      </p>
      <div className="row">
        {window.chrome?.webview && (
          <button
            className="secondary"
            onClick={() => window.open(location.origin + '/#ssh-setup', '_blank', 'noopener')}
          >
            <Settings2 size={16} />
            Setup guide
          </button>
        )}
        <button className="secondary" onClick={check}>
          <RefreshCw size={15} />
          Check again
        </button>
      </div>
    </details>
  )
}

export function TerminalEntry({ open, cmd }) {
  return (
    <button className="terminal-entry" onClick={open}>
      <span className="term-mark">
        <TerminalSquare size={24} />
      </span>
      <span>
        <strong>Open terminal</strong>
        <small>
          {cmd
            ? cmd.approved
              ? 'CMD · Approved on PC'
              : 'Approve CMD on your PC'
            : 'Windows shell · SSH'}
        </small>
      </span>
      <ArrowRight size={19} />
    </button>
  )
}

export function TerminalPage({ api, close, lost, cmd, preset }) {
  const [info, check] = useServer(api)
  const [phase, stage] = useState('idle')
  const [reason, setReason] = useState('')
  const draft = useRef(null)
  const pending = useRef(preset)
  const [direct, setDirect] = useState(!cmd)
  function sendKey(seq) {
    const field = draft.current
    const line = field?.value || ''
    bridge.input(seq === '\x03' ? seq : line + seq)
    if (field) field.value = ''
    if (seq !== '\r' && seq !== '\x03') setDirect(true)
    const target = field || terminal.current
    target.focus()
  }
  const host = useRef(null),
    terminal = useRef(null)
  const [bridge] = useState(() => (cmd ? pairedTerminal(api) : window.SynkSSH))
  const [remembered, setRemembered] = useState(() => !!bridge?.remembered?.())
  const live = phase === 'ready',
    busy = phase === 'connecting'
  const available = cmd ? cmd.approved : !!info?.keys?.length
  useEffect(() => {
    if (!bridge) return
    const t = new Terminal({
      theme: {
        background: '#121215',
        foreground: '#f2f2f5',
        cursor: '#ff936c',
        selectionBackground: '#5b4038',
      },
      fontFamily: 'monospace',
      fontSize: 13,
      lineHeight: 1.26,
      scrollback: 1500,
      cursorBlink: true,
      allowProposedApi: false,
      allowTransparency: false,
      disableStdin: true,
    })
    const addon = new FitAddon()
    t.loadAddon(addon)
    terminal.current = t
    t.open(host.current)
    const resize = () => {
      if (host.current?.clientWidth > 60 && host.current.clientHeight > 50) addon.fit()
    }
    const observer = new ResizeObserver(resize)
    observer.observe(host.current)
    t.onResize(({ cols, rows }) => bridge.resize(cols, rows))
    t.onData((text) => bridge.input(text))
    if (cmd) window.synkStopCMD = bridge.disconnect
    window.synkTerminal = (kind, payload) => {
      if (kind === 'text') t.write(payload)
      if (kind === 'data') t.write(Uint8Array.from(atob(payload), (c) => c.charCodeAt(0)))
      if (kind === 'ready') {
        stage('ready')
        t.options.disableStdin = !!cmd
        requestAnimationFrame(() => {
          resize()
          if (!cmd) t.focus()
        })
      }
      if (kind === 'closed') {
        setRemembered(!!bridge.remembered?.())
        t.options.disableStdin = true
        t.reset()
        setDirect(!cmd)
        stage('idle')
        setReason(payload)
      }
    }
    return () => {
      delete window.synkTerminal
      delete window.synkStopCMD
      bridge.disconnect()
      observer.disconnect()
      t.dispose()
    }
  }, [])
  useEffect(() => {
    if (lost || (cmd && !cmd.approved)) bridge?.disconnect()
  }, [lost, cmd?.approved])
  useEffect(() => {
    if (!live) return
    terminal.current.options.disableStdin = !direct
    if (draft.current && pending.current) {
      draft.current.value = pending.current
      pending.current = null
    }
    const target = draft.current || terminal.current
    target.focus()
  }, [live, direct])
  function connect() {
    if (!bridge || !available || lost) return
    setReason('')
    stage('connecting')
    bridge.open(terminal.current.cols, terminal.current.rows)
  }
  useEffect(() => {
    if (preset && cmd?.approved) connect()
  }, [])
  const keys = [
    ['Esc', '\x1b'],
    ['Tab', '\t'],
    ['Ctrl+C', '\x03'],
    ['Left', '\x1b[D', ArrowLeft],
    ['Up', '\x1b[A', ArrowUp],
    ['Down', '\x1b[B', ArrowDown],
    ['Right', '\x1b[C', ArrowRight],
    ['Enter', '\r', CornerDownLeft],
  ]
  return (
    <div className={'terminal-body ' + phase}>
      <div className="terminal-top">
        <Monitor size={17} />
        <strong>{info?.host || 'Windows PC'}</strong>
        <span className={'terminal-status ' + phase}>
          {live ? 'Connected' : busy ? 'Connecting' : cmd ? 'Paired' : 'SSH · 22'}
        </span>
        {live && (
          <button aria-label="Disconnect terminal" onClick={() => bridge.disconnect()}>
            <Unplug size={17} />
          </button>
        )}
      </div>
      <div className="terminal-screen" ref={host} aria-hidden={!live} />
      {!live && (
        <div className="terminal-intro">
          <div className="console-art" aria-hidden="true">
            <span>C:\&gt;</span>
            <i />
          </div>
          <h3>
            {cmd
              ? busy
                ? 'Connecting…'
                : available
                  ? 'Windows CMD'
                  : 'Waiting for PC approval'
              : !bridge
                ? 'Open Synk for Android'
                : lost
                  ? 'PC unavailable'
                  : !info
                    ? 'Checking your PC…'
                    : info.error
                      ? 'Update Synk on Windows'
                      : !available
                        ? 'Set up OpenSSH Server'
                        : busy
                          ? 'Signing in…'
                          : 'Windows terminal'}
          </h3>
          <p>
            {cmd
              ? available
                ? 'Commands run as the current Synk user on your PC.'
                : 'Open Phone & devices → Devices on the PC and select Approve CMD.'
              : !bridge
                ? 'Pair the Android app to use the interactive terminal. Use the paired Android app to run commands.'
                : lost
                  ? 'Reconnect to Synk on your computer.'
                  : !info
                    ? 'Looking for the PC’s SSH host key.'
                    : info.error
                      ? 'Install the latest Windows build, then check again.'
                      : !available
                        ? 'On your PC, open Synk → Phone & devices → Devices → Android terminal for setup.'
                        : remembered
                          ? 'Use the Windows sign-in saved on this phone. Commands run directly on the paired PC.'
                          : 'Sign in once and select “Remember on this phone” to reconnect without typing your password.'}
          </p>
          {reason && (
            <p className="bad" role="alert">
              {reason}
            </p>
          )}
          {bridge && available && !lost && (
            <button className="primary" onClick={connect} disabled={busy}>
              <ShieldCheck size={17} />
              {cmd || remembered ? 'Connect to PC' : 'Sign in to Windows'}
            </button>
          )}
          {remembered && !busy && (
            <button
              className="secondary"
              onClick={() => {
                bridge.forget()
                setRemembered(false)
                setReason('')
              }}
            >
              Forget sign-in
            </button>
          )}
          {!cmd && bridge && !available && info && (
            <button className="secondary" onClick={check}>
              <RefreshCw size={16} />
              Check again
            </button>
          )}
          {!bridge && (
            <button className="secondary" onClick={close}>
              Back to commands
            </button>
          )}
        </div>
      )}
      {live && cmd && (
        <div className="cmd-compose">
          <button type="button" onClick={() => {
            if (draft.current?.value) bridge.input(draft.current.value)
            setDirect(!direct)
          }}>{direct ? 'Use line mode' : 'Use live mode'}</button>
          {direct ? <small>Live keys for interactive prompts</small> : (
            <>
              <input ref={draft} aria-label="Command" placeholder="Type a command"
                autoCapitalize="none" autoCorrect="off" autoComplete="off" spellCheck={false}
                enterKeyHint="send" maxLength={8191}
                onKeyDown={e => {
                  if (e.key === 'Enter' && !e.nativeEvent.isComposing) {
                    e.preventDefault()
                    sendKey('\r')
                  }
                }} />
              <button aria-label="Send command" onClick={() => sendKey('\r')}><ArrowRight size={18}/></button>
            </>
          )}
        </div>
      )}
      {live && (
        <div className="keybar">
          {keys.map(([name, seq, Icon]) => (
            <button
              key={name}
              aria-label={name}
              onPointerDown={(e) => e.preventDefault()}
              onClick={() => sendKey(seq)}
            >
              {Icon ? <Icon size={16} /> : name}
            </button>
          ))}
          <button aria-label="Show keyboard" onClick={() => (draft.current || terminal.current).focus()}>
            <Keyboard size={18} />
          </button>
        </div>
      )}
    </div>
  )
}
