// Use the supplied icon unchanged inside the platform masks. The wordmark is independent.
const fs = require('node:fs'),
  path = require('node:path')
const { Resvg } = require('@resvg/resvg-js')
function save(f, bytes) {
  fs.mkdirSync(path.dirname(f), { recursive: true })
  fs.writeFileSync(f, bytes)
}
const read = (f) => fs.readFileSync('brand/' + f + '.svg', 'utf8').trim()
const source = fs.readFileSync('brand/Synk-source.png').toString('base64')
const artwork = '<image width="1024" height="1024" href="data:image/png;base64,' + source + '"/>'
const icon = '<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1024 1024" role="img" aria-label="Synk">' +
  '<defs><clipPath id="tile"><rect width="1024" height="1024" rx="222"/></clipPath></defs>' +
  '<g clip-path="url(#tile)">' + artwork + '</g></svg>'
const compact = icon, word = read('wordmark')
save('brand/Synk.svg', icon)
const render = (svg, width) =>
  new Resvg(svg, { fitTo: { mode: 'width', value: width } }).render().asPng()
save('brand/compact.svg', compact)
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
const light = word,
  dark = word.replaceAll('#133E35', '#F7F29D')
for (const [key, asset] of [
  ['Synk-light', light],
  ['Synk-dark', dark],
]) {
  save('brand/' + key + '.svg', asset)
  save('brand/' + key + '.png', render(asset, 1374))
}
save('brand/Synk.png', render(icon, 1024))
save('build/runtime/web/synk.svg', light)
save('build/runtime/web/synk-dark.svg', dark)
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
const fg = svg(432, 432, '<g transform="translate(32 32) scale(0.359375)">' + artwork + '</g>')
save('android/res/drawable-xxxhdpi/synk_fg.png', render(fg, 432))
save('android/res/drawable-nodpi/synk_word.png', render(light, 990))
save(
  'android/res/mipmap-anydpi-v26/synk.xml',
  '<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">\n  <background android:drawable="@color/synk_purple"/>\n  <foreground android:drawable="@drawable/synk_fg"/>\n</adaptive-icon>\n',
)
save('android/res/values/colors.xml', '<resources><color name="synk_purple">#A371F2</color></resources>\n')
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
*{box-sizing:border-box}body{margin:0;background:#f3f1ef;font:14px system-ui;color:#133e35}
main{max-width:1100px;margin:0 auto;padding:4vw 3vw;display:grid;grid-template-columns:2fr 3fr;gap:12px}
section{min-height:300px;display:flex;align-items:center;justify-content:center;background:white}
a{display:block;width:min(75%,458px)}img{display:block}a img{width:100%}
.app{grid-row:span 2;flex-direction:column}.app a{width:min(68%,265px)}.app .word{margin-top:28px;width:38%}
.light{background:#fffcf8}.dark{background:#171619}.sizes{grid-column:1/-1;flex-wrap:wrap;gap:clamp(14px,4vw,50px);align-items:baseline;padding:42px 16px;min-height:0}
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
