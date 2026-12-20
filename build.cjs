require('./build-brand.cjs')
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
  bundle: true,
  minify: true,
  target: 'node22',
})
