const kinds = {
  start: ['Manual trigger', 'Trigger', 'On click or tap'],
  cmd: ['Run command', 'Windows', 'Windows version'],
  phone: ['Send to phone', 'Phone', 'In-app message'],
  log: ['Write to log', 'Utility', 'Save run output'],
  wait: ['Delay', 'Utility', 'Wait before continuing'],
  desktop: ['Notify PC', 'Windows', 'In-app message'],
  browser: ['Phone script', 'Phone', 'Run in browser'],
  buzz: ['Vibrate phone', 'Phone', 'With browser support'],
  script: ['Run script', 'Windows', 'PC-approved script'],
  power: ['Shut down', 'Windows', 'Requires confirmation'],
}
const commands = {
  ipconfig: 'IP addresses',
  disk: 'Free disk space',
  battery: 'Battery level',
  uptime: 'PC uptime',
  memory: 'Available memory',
  cpu: 'CPU usage',
  tasks: 'Top processes',
  wifi: 'Wi-Fi status',
  ver: 'Windows version',
  hostname: 'Computer name',
  whoami: 'Current user',
  time: 'Local time',
  date: 'Local date',
}
const groups = [
  ['Windows', ['cmd', 'script', 'desktop', 'power']],
  ['Phone', ['phone', 'buzz', 'browser']],
  ['Utilities', ['wait', 'log']],
]
function makeNode(kind, id, x, y) {
  return {
    id,
    kind,
    x,
    y,
    value:
      {
        cmd: 'ver',
        phone: 'PC check complete. {{output}}',
        desktop: 'Workflow update: {{output}}',
        log: '{{output}}',
        browser: 'time\nscreen\nlanguage',
        wait: '2',
      }[kind] || '',
  }
}
const starter = {
  id: 'home',
  title: 'PC check-in',
  nodes: [
    makeNode('start', 'a', 0, 108),
    makeNode('cmd', 'b', 302, 108),
    makeNode('phone', 'c', 620, 0),
    makeNode('log', 'd', 620, 216),
  ],
  edges: [
    ['a', 'b'],
    ['b', 'c'],
    ['b', 'd'],
  ],
}
function phoneSteps(value) {
  const lines = value
    .split('\n')
    .map((x) => x.trim())
    .filter(Boolean)
  return lines.length &&
    lines.length <= 8 &&
    lines.every((x) => ['time', 'screen', 'language', 'vibrate'].includes(x))
    ? lines
    : null
}
module.exports = { phoneSteps, kinds, commands, groups, makeNode, starter }
