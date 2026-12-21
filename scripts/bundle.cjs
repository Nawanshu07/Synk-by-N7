require('./brand.cjs')
const es = require('esbuild'),
  fs = require('fs')
fs.mkdirSync('build/runtime/web', { recursive: true })
fs.copyFileSync('src/index.html', 'build/runtime/web/index.html')
es.buildSync({
  entryPoints: ['src/app.jsx'],
  outdir: 'build/runtime/web',
  bundle: true,
  minify: true,
  loader: { '.woff2': 'file' },
})
es.buildSync({
  entryPoints: ['src/server.cjs'],
  outfile: 'build/runtime/hub.cjs',
  platform: 'node',
  external: ['node-pty'],
  bundle: true,
  minify: true,
  target: 'node22',
})
const target = 'build/runtime/node_modules/node-pty'
fs.mkdirSync(target + '/prebuilds/win32-x64', { recursive: true })
fs.cpSync(
  'node_modules/node-pty/prebuilds/win32-x64/conpty',
  target + '/prebuilds/win32-x64/conpty',
  { recursive: true },
)
fs.cpSync('node_modules/node-pty/lib', target + '/lib', {
  recursive: true,
  filter: (f) => !f.endsWith('.map'),
})
for (const f of ['package.json', 'LICENSE'])
  fs.copyFileSync('node_modules/node-pty/' + f, target + '/' + f)
for (const f of fs.readdirSync('node_modules/node-pty/prebuilds/win32-x64')) {
  if (/\.(node|exe|dll)$/.test(f))
    fs.copyFileSync(
      'node_modules/node-pty/prebuilds/win32-x64/' + f,
      target + '/prebuilds/win32-x64/' + f,
    )
}
