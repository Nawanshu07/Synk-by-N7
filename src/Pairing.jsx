import React, { useEffect, useRef, useState } from 'react'
import {
  ScanLine,
  Link2,
  LockKeyhole,
  X,
  ArrowRight,
  LoaderCircle,
  ChevronRight,
  Check,
  Zap,
} from 'lucide-react'

// The illuminated cable follows the same S as the Synk mark.
export function LinkScene() {
  return (
    <svg className="link-scene" viewBox="0 0 360 276" fill="none" aria-hidden="true">
      <defs>
        <path id="lead" d="M193 76H132C90 76 88 119 124 130L210 157C252 170 240 212 205 212H110" />
        <path id="star" d="M0 -7Q0 0 6 0Q0 0 0 7Q0 0 -6 0Q0 0 0 -7" fill="#064e48" stroke="#064e48" />
      </defs>
      <g strokeLinecap="round">
        <path d="M21 160Q8 20 176 25T341 151Q333 239 199 252T21 160Z"
          stroke="#8aa7a0" strokeDasharray="2 7" strokeWidth="1.2" transform="rotate(-12 180 138)"/>
        <use href="#lead" stroke="#1c1c1a" strokeWidth="12" />
        <use href="#lead" stroke="#f48e71" strokeWidth="8" />
        <use href="#lead" className="pulse-wire" stroke="#fffef0" strokeWidth="4" strokeDasharray="15 430" />
      </g>
      <g className="screen-float">
        <g transform="translate(176 36) rotate(-7 76 48)">
          <path
            d="M65 90L61 112L49 116Q44 120 50 121H109Q114 120 108 116L96 112L92 90Z"
            fill="#ead5ff"
            stroke="#1c1c1a"
            strokeWidth="2"
          />
          <path d="M64 107H95L96 112H61Z" fill="#171a19" />
          <rect x="3" y="4" width="153" height="98" rx="13" fill="#171a19" stroke="#171a19" />
          <rect
            width="153"
            height="98"
            rx="13"
            fill="#ead5ff"
            stroke="#1c1c1a"
            strokeWidth="2.5"
          />
          <rect x="6" y="6" width="141" height="86" rx="8" fill="#fffef0" />
          {[16, 23, 30].map((x) => (
            <circle key={x} cx={x} cy="16" r="1.85" fill={x === 16 ? '#d45e38' : '#064e48'} />
          ))}
          <path d="M6 24H147" stroke="#171a19" opacity=".4" />
          <path d="M46 57H67M86 57H108" stroke="#064e48" strokeWidth="2" strokeDasharray="3 3" />
          <rect x="19" y="44" width="26" height="26" rx="7" fill="#fa9177" stroke="#171a19" />
          <Zap x="24" y="49" width="16" height="16" color="#3b1c1c" fill="#3b1c1c" />
          <rect x="64" y="44" width="26" height="26" rx="7" fill="#ead5ff" stroke="#171a19" />
          <path
            d="M71 53L75 57L71 61M78 61H83"
            stroke="#171a19"
            strokeWidth="1.9"
            strokeLinecap="round"
          />
          <rect x="108" y="44" width="26" height="26" rx="7" fill="#064e48" stroke="#171a19" />
          <Check x="113" y="49" width="16" height="16" color="#fffef0" strokeWidth="3" />
        </g>
      </g>
      <g className="phone-float">
        <g transform="translate(42 126) rotate(10 37 60)">
          <rect
            x="3"
            y="2"
            width="70"
            height="122"
            rx="15"
            fill="#171a19"
            stroke="#171a19"
            strokeWidth="1.5"
          />
          <rect
            width="70"
            height="122"
            rx="15"
            fill="#ead5ff"
            stroke="#1c1c1a"
            strokeWidth="2.7"
          />
          <rect x="5" y="5" width="60" height="112" rx="11" fill="#064e48" />
          <rect x="25" y="9" width="20" height="5" rx="3" fill="#100e15" />
          <rect x="24" y="110" width="22" height="2" rx="1" fill="#fffef0" />
          <circle cx="35" cy="60" r="27" fill="#064e48" />
          <path
            d="M15 51V45Q15 40 20 40H26M44 40H50Q55 40 55 45V51M15 69V75Q15 80 20 80H26M44 80H50Q55 80 55 75V69"
            stroke="#fa9177"
            strokeWidth="2.5"
            strokeLinecap="round"
          />
          <path
            d="M24 49H33V58H24ZM37 49H46V58H37ZM24 62H33V71H24ZM37 62H41V66H46V71H43V68H37Z"
            fill="#fffef0"
          />
          <path
            className="sweep"
            d="M14 51H56"
            stroke="#eda5fd"
            strokeWidth="2"
            strokeLinecap="round"
          />
        </g>
      </g>
      <use href="#star" className="glint" x="65" y="68" />
      <use href="#star" className="glint late" x="285" y="199" />
      <use href="#star" transform="translate(154 240) scale(.55)" />
      <use href="#star" transform="translate(138 35) scale(.52)" />
    </svg>
  )
}

export default function Pairing() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState(() => window.Pairing.message())
  const sheet = useRef(null)
  const input = useRef(null)
  useEffect(() => {
    window.pairProgress = (message) => {
      sheet.current?.close()
      setError(message || '')
      setBusy(message === null)
    }
    window.pairBack = () => {
      if (sheet.current?.open) sheet.current.close()
      else if (!busy) window.Pairing.leave()
    }
    return () => {
      delete window.pairProgress
      delete window.pairBack
    }
  }, [busy])
  return (
    <main className={'pair-shell' + (busy ? ' connecting' : '')}>
      <div className="pair-body">
        <img className="pair-brand" alt="Synk" src="/synk.svg" />
        <div className="scene-stage">
          <LinkScene />
        </div>
        <section className="pair-intro" aria-live="polite">
          <h1>{busy ? 'Connecting…' : <>Pair with <em>your PC</em></>}</h1>
          {busy ? (
            <p>Keep Synk open on your computer.</p>
          ) : (
            <p>
              In Synk on Windows, open <b>Devices</b> and select{' '}
              <b>Show Android QR</b>.
            </p>
          )}
        </section>
        <div className="pair-actions">
          {error && (
            <div className="pair-error" role="alert">
              {error}
              <button onClick={() => window.Pairing.photo()}>Open QR image</button>
            </div>
          )}
          {busy ? (
            <LoaderCircle size={30} className="spin" />
          ) : (
            <>
              <button className="scan-action" onClick={() => window.Pairing.scan()}>
                <ScanLine />
                Scan QR code
              </button>
              <button
                className="link-action"
                onClick={() => {
                  sheet.current.showModal()
                  input.current.focus()
                }}
              >
                <Link2 />
                Use pairing link
              </button>
            </>
          )}
        </div>
        <div className="pair-foot">
          <LockKeyhole size={14} /> Only pair with a PC you trust.
        </div>
      </div>
      <dialog
        ref={sheet}
        className="pair-sheet"
        aria-label="Pairing link"
        onClose={() => {
          input.current.value = ''
        }}
        onClick={(e) => {
          if (e.target === sheet.current) sheet.current.close()
        }}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault()
            const code = input.current.value.trim()
            if (code) window.Pairing.connect(code)
          }}
        >
          <div className="row apart">
            <h2>Use pairing link</h2>
            <button type="button" aria-label="Close" onClick={() => sheet.current.close()}>
              <X size={20} />
            </button>
          </div>
          <p>
            Select <b>Copy link</b> below the QR code on your PC, then paste it here.
          </p>
          <input
            type="password"
            autoComplete="off"
            spellCheck="false"
            aria-label="Pairing link"
            placeholder="Paste pairing link"
            maxLength="220"
            required
            pattern=".*\S.*"
            ref={input}
          />
          <button className="scan-action">
            Connect <ArrowRight />
          </button>
          <button
            className="image-action"
            type="button"
            onClick={() => {
              sheet.current.close()
              window.Pairing.photo()
            }}
          >
            Open QR image
          </button>
        </form>
      </dialog>
    </main>
  )
}
