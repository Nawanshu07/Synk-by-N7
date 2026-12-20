// Generate platform resources from the two optical sizes and the outlined wordmark.
const fs = require('node:fs'),
  path = require('node:path')
const { Resvg } = require('@resvg/resvg-js')
function save(f, bytes) {
  fs.mkdirSync(path.dirname(f), { recursive: true })
  fs.writeFileSync(f, bytes)
}
const read = (f) => fs.readFileSync('brand/' + f + '.svg', 'utf8').trim()
const icon = read('Synk'),
  compact = read('compact'),
  word = read('wordmark')
const inner = (svg) => svg.slice(svg.indexOf('>') + 1, svg.lastIndexOf('</svg>'))
const render = (svg, width) =>
  new Resvg(svg, { fitTo: { mode: 'width', value: width } }).render().asPng()
const tile = '<rect width="240" height="240" rx="54" fill="#1B1522"/>'
const symbol = inner(icon).replace('  ' + tile, '')
const svg = (w, h, art) =>
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' +
  w +
  ' ' +
  h +
  '" width="' +
  w +
  '" height="' +
  h +
  '" fill="none" role="img" aria-label="Synk">' +
  art +
  '</svg>'
function lockup(dark) {
  const mark = dark
    ? '<g transform="translate(-22 -20.4) scale(.87)">' + symbol + '</g>'
    : '<g transform="scale(.7)">' + inner(icon) + '</g>'
  const letters = dark ? inner(word).replace('#1B1522', '#FFF4EE') : inner(word)
  return svg(458, 168, mark + '<g transform="translate(204 39) scale(.112)">' + letters + '</g>')
}
const light = lockup(false),
  dark = lockup(true)
for (const [key, asset] of [
  ['Synk-light', light],
  ['Synk-dark', dark],
]) {
  save('brand/' + key + '.svg', asset)
  save('brand/' + key + '.png', render(asset, 1374))
}
save('brand/Synk.png', render(icon, 1024))
save('build/runtime/web/synk.svg', dark)
save('build/runtime/web/icon.svg', compact)
save('build/runtime/web/favicon.png', render(compact, 32))
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
const pngs = sizes.map((n) => render(n <= 40 ? compact : icon, n))
const header = Buffer.alloc(6 + 16 * sizes.length)
header.writeUInt16LE(1, 2)
header.writeUInt16LE(sizes.length, 4)
let pos = header.length
sizes.forEach((n, i) => {
  const p = 6 + i * 16
  header[p] = header[p + 1] = n % 256
  header.writeUInt16LE(1, p + 4)
  header.writeUInt16LE(32, p + 6)
  header.writeUInt32LE(pngs[i].length, p + 8)
  header.writeUInt32LE(pos, p + 12)
  pos += pngs[i].length
})
save('brand/Synk.ico', Buffer.concat([header, ...pngs]))
// Leave room for Android's circle, squircle and rounded-square launcher masks.
const fg = svg(432, 432, '<g transform="translate(93 93) scale(1.025)">' + symbol + '</g>')
save('android/res/drawable-xxxhdpi/synk_fg.png', render(fg, 432))
save('android/res/drawable-nodpi/synk_word.png', render(dark, 916))
save(
  'android/res/mipmap-anydpi-v26/synk.xml',
  '<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">\n  <background android:drawable="@color/synk_plum"/>\n  <foreground android:drawable="@drawable/synk_fg"/>\n</adaptive-icon>\n',
)
save('android/res/values/colors.xml', '<resources><color name="synk_plum">#1B1522</color></resources>\n')
const uri = (x) => 'data:image/svg+xml;base64,' + Buffer.from(x).toString('base64')
const samples = [160, 96, 64, 48, 32, 24, 16]
  .map(
    (n) =>
      '<figure><img width="' +
      n +
      '" src="' +
      uri(n <= 40 ? compact : icon) +
      '" alt=""><figcaption>' +
      n +
      ' px</figcaption></figure>',
  )
  .join('')
const board = (x, name, cls) =>
  '<section class="' +
  cls +
  '"><a download="' +
  name +
  '.svg" href="' +
  uri(x) +
  '" title="Save ' +
  name +
  '.svg"><img alt="Synk" src="' +
  uri(x) +
  '"></a></section>'
save(
  'brand/Synk Logo.html',
  `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Synk</title><link rel="icon" href="${uri(compact)}"><style>
*{box-sizing:border-box}body{margin:0;background:#f3f1ef;font:14px system-ui;color:#1b1522}
main{max-width:1100px;margin:0 auto;padding:4vw 3vw;display:grid;grid-template-columns:2fr 3fr;gap:12px}
section{min-height:300px;display:flex;align-items:center;justify-content:center;background:white}
a{display:block;width:min(75%,458px)}img{display:block}a img{width:100%}
.app{grid-row:span 2;flex-direction:column}.app a{width:min(68%,265px)}.app .word{margin-top:28px;width:38%}
.light{background:#fff4ee}.dark{background:#1b1522}.sizes{grid-column:1/-1;flex-wrap:wrap;gap:clamp(14px,4vw,50px);align-items:baseline;padding:42px 16px;min-height:0}
figure{margin:0;text-align:center;color:#655e67;font-size:12px}figcaption{margin-top:14px}
footer{grid-column:1/-1;display:flex;gap:16px;flex-wrap:wrap;justify-content:center;padding:12px}
footer a{width:auto;color:inherit;text-underline-offset:4px}
@media(max-width:700px){main{grid-template-columns:1fr}.app{padding:40px 0}.light,.dark{min-height:48vw}.app a{width:46%}.app .word{width:32%}}
</style></head><body><main>${board(icon, 'Synk', 'app').replace('</section>', '<a class="word" href="' + uri(word) + '" download="Synk-wordmark.svg"><img src="' + uri(word) + '" alt="Synk"></a></section>')}
${board(light, 'Synk-light', 'light')}${board(dark, 'Synk-dark', 'dark')}<section class="sizes">${samples}</section>
<footer>${[
    [icon, 'Icon'],
    [word, 'Wordmark'],
    [light, 'Light'],
    [dark, 'Dark'],
  ]
    .map(([x, n]) => '<a download="Synk-' + n + '.svg" href="' + uri(x) + '">' + n + ' SVG</a>')
    .join('')}</footer></main></body></html>`,
)
