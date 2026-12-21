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
        <linearGradient id="edge" x2=".65" y2="1">
          <stop stopColor="#ffded1" />
          <stop offset=".23" stopColor="#95858b" />
          <stop offset=".52" stopColor="#443f49" />
          <stop offset="1" stopColor="#746975" />
        </linearGradient>
        <linearGradient id="glass" x2=".95" y2=".9">
          <stop stopColor="#494048" />
          <stop offset=".45" stopColor="#282632" />
          <stop offset="1" stopColor="#191822" />
        </linearGradient>
        <linearGradient id="live" x1="0" y1="0" x2=".5" y2="1">
          <stop stopColor="#ffbd83" />
          <stop offset=".5" stopColor="#ff7754" />
          <stop offset="1" stopColor="#ff4c34" />
        </linearGradient>
        <radialGradient id="halo">
          <stop stopColor="#ff6b3f" stopOpacity=".23" />
          <stop offset="1" stopColor="#ff784a" stopOpacity="0" />
        </radialGradient>
        <pattern id="pins" width="15" height="15" patternUnits="userSpaceOnUse">
          <circle cx="1" cy="1" r=".85" fill="#dac4bc" opacity=".27" />
        </pattern>
        <radialGradient id="fade">
          <stop offset=".48" stopColor="white" />
          <stop offset="1" stopColor="white" stopOpacity="0" />
        </radialGradient>
        <mask id="soft">
          <rect width="360" height="276" fill="url(#fade)" />
        </mask>
        <path id="lead" d="M193 76H132C90 76 88 119 124 130L210 157C252 170 240 212 205 212H110" />
        <path id="star" d="M0 -7Q0 0 6 0Q0 0 0 7Q0 0 -6 0Q0 0 0 -7" fill="#ffc3a4" stroke="#ffc3a4" />
      </defs>
      <rect width="360" height="276" fill="url(#pins)" mask="url(#soft)" />
      <ellipse cx="184" cy="139" rx="155" ry="127" fill="url(#halo)" />
      <g strokeLinecap="round">
        <use href="#lead" stroke="#ff6845" strokeWidth="31" opacity=".055" />
        <use href="#lead" stroke="#fc673b" strokeWidth="17" opacity=".14" />
        <use href="#lead" stroke="#882f25" strokeWidth="10" transform="translate(0 3)" />
        <use href="#lead" stroke="url(#live)" strokeWidth="9" />
        <use
          href="#lead"
          stroke="#ffcb9d"
          strokeWidth="1.5"
          transform="translate(0 -2)"
          opacity=".7"
        />
        <use
          href="#lead"
          className="pulse-wire"
          stroke="#fff1cc"
          strokeWidth="4"
          strokeDasharray="15 430"
        />
      </g>
      <g className="screen-float">
        <g transform="translate(176 36) rotate(-7 76 48)">
          <path
            d="M65 90L61 112L49 116Q44 120 50 121H109Q114 120 108 116L96 112L92 90Z"
            fill="#403942"
            stroke="url(#edge)"
            strokeWidth="2"
          />
          <path d="M64 107H95L96 112H61Z" fill="#756874" />
          <rect x="3" y="4" width="153" height="98" rx="13" fill="#453642" stroke="#8f7571" />
          <rect
            width="153"
            height="98"
            rx="13"
            fill="#15141d"
            stroke="url(#edge)"
            strokeWidth="2.5"
          />
          <rect x="6" y="6" width="141" height="86" rx="8" fill="url(#glass)" />
          {[16, 23, 30].map((x) => (
            <circle key={x} cx={x} cy="16" r="1.85" fill={x === 16 ? '#ff9c7b' : '#82747b'} />
          ))}
          <path d="M6 24H147" stroke="#ffffff" opacity=".08" />
          <path d="M46 57H67M86 57H108" stroke="#f68764" strokeWidth="2" strokeDasharray="3 3" />
          <rect x="19" y="44" width="26" height="26" rx="7" fill="url(#live)" />
          <Zap x="24" y="49" width="16" height="16" color="#3b1c1c" fill="#3b1c1c" />
          <rect x="64" y="44" width="26" height="26" rx="7" fill="#443940" stroke="#b89587" />
          <path
            d="M71 53L75 57L71 61M78 61H83"
            stroke="#ffddce"
            strokeWidth="1.9"
            strokeLinecap="round"
          />
          <rect x="108" y="44" width="26" height="26" rx="7" fill="#31363e" stroke="#a09ca9" />
          <Check x="113" y="49" width="16" height="16" color="#8be2c3" strokeWidth="3" />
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
            fill="#442f35"
            stroke="#ab6953"
            strokeWidth="1.5"
          />
          <rect
            width="70"
            height="122"
            rx="15"
            fill="#15141c"
            stroke="url(#edge)"
            strokeWidth="2.7"
          />
          <rect x="5" y="5" width="60" height="112" rx="11" fill="url(#glass)" />
          <rect x="25" y="9" width="20" height="5" rx="3" fill="#100e15" />
          <rect x="24" y="110" width="22" height="2" rx="1" fill="#94828a" />
          <circle cx="35" cy="60" r="27" fill="url(#halo)" />
          <path
            d="M15 51V45Q15 40 20 40H26M44 40H50Q55 40 55 45V51M15 69V75Q15 80 20 80H26M44 80H50Q55 80 55 75V69"
            stroke="#ff956c"
            strokeWidth="2.5"
            strokeLinecap="round"
          />
          <path
            d="M24 49H33V58H24ZM37 49H46V58H37ZM24 62H33V71H24ZM37 62H41V66H46V71H43V68H37Z"
            fill="#ffe1cf"
          />
          <path
            className="sweep"
            d="M14 51H56"
            stroke="#ff7045"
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
          <h1>{busy ? 'Connecting…' : 'Pair with your PC'}</h1>
          {busy ? (
            <p>Keep Synk open on your computer.</p>
          ) : (
            <p>
              On your PC, open <b>Phone &amp; devices</b> <ChevronRight /> <b>Devices</b> and select{' '}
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
