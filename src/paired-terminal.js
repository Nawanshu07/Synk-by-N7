// Keep the session token in memory only. No command or terminal output goes into workspace state.
export function pairedTerminal(api) {
  let session
  function stop(reason = '') {
    const s = session
    session = null
    if (!s) return
    if (s.id) api('cmdclose', { id: s.id }).catch(() => {})
    window.synkTerminal?.('closed', reason)
  }
  function write(payload) {
    const s = session
    if (!s?.id) return
    s.queue = s.queue
      .then(async () => {
        if (session === s) await api('cmdwrite', { id: s.id, ...payload })
      })
      .catch((e) => {
        if (session === s) stop(e.message)
      })
  }
  return {
    async open(cols, rows) {
      if (session) return
      const s = (session = { queue: Promise.resolve() })
      try {
        const { challenge } = await api('cmdchallenge')
        if (session !== s) return
        const signature = window.Companion.signCMD(challenge)
        if (!signature)
          throw Error('Unlock this phone and try again. If the key is missing, pair again.')
        const { id } = await api('cmdopen', { signature, cols, rows })
        if (session !== s) return api('cmdclose', { id }).catch(() => {})
        s.id = id
        window.synkTerminal?.('ready', '')
        while (session === s) {
          const { text } = await api('cmdread', { id })
          if (text && session === s) window.synkTerminal?.('text', text)
        }
      } catch (e) {
        if (session === s) stop(e.message)
      }
    },
    input: (text) => write({ text }),
    resize: (cols, rows) => write({ text: '', cols, rows }),
    disconnect: () => stop(),
  }
}
