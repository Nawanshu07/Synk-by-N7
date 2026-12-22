const fs = require('node:fs')
const path = require('node:path')
const read = (f) => fs.readFileSync(f, 'utf8')
const sections = [
  'Synk by N7 • Third-party software',
  read('build/node-LICENSE.txt'),
  read('windows/editor/assets/fonts/LICENSE.txt'),
  read('windows/editor/assets/fonts/Fraunces-OFL.txt'),
  'Microsoft WebView2',
  read('build/wv/LICENSE.txt'),
  read('build/wv/NOTICE.txt'),
]
for (const [folder, info] of Object.entries(require('../package-lock.json').packages)) {
  if (
    !folder ||
    info.dev ||
    !fs.existsSync(folder) ||
    /node_modules\/(esbuild|@esbuild|playwright)/.test(folder)
  )
    continue
  const license = fs
    .readdirSync(folder)
    .find((name) => /^(licen[cs]e|copying|ofl)(\.(md|txt))?$/i.test(name))
  sections.push(folder.split('node_modules/').pop() + ' ' + info.version + ' (' + info.license + ')')
  if (license) sections.push(read(path.join(folder, license)))
}
fs.writeFileSync('build/portable/Third-party notices.txt', sections.join('\n\n'))
