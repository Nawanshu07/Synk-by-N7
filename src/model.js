const kinds = {
  start: ['Manual trigger', 'Trigger', 'On click or tap'],
  cmd: ['Run command', 'Windows', 'Check restart status'],
  phone: ['Send to phone', 'Phone', 'In-app message'],
  log: ['Write to log', 'Utility', 'Save run output'],
  wait: ['Delay', 'Utility', 'Wait before continuing'],
  desktop: ['Notify PC', 'Windows', 'In-app message'],
  browser: ['Phone script', 'Phone', 'Run in browser'],
  buzz: ['Vibrate phone', 'Phone', 'With browser support'],
  script: ['Run script', 'Windows', 'PC-approved script'],
  power: ['Shut down', 'Windows', 'Requires confirmation'],
}
const tools = {
  media: ['Play or pause', 'Toggle the active media player on your PC'],
  quieter: ['Volume down', 'Lower system volume by one step'],
  louder: ['Volume up', 'Raise system volume by one step'],
  mute: ['Mute or unmute', 'Toggle Windows system audio'],
  downloads: ['Open Downloads', 'Show your Downloads folder in Explorer'],
  workspace: ['Create today’s folder', 'Create and open a dated folder in Documents'],
  large: ['Find large downloads', 'List the five largest files at the top of Downloads'],
  snip: ['Start a snip', 'Select an area on your PC to copy a screenshot'],
  startup: ['Manage startup apps', 'Open Windows startup settings'],
  sound: ['Switch audio output', 'Open sound settings to choose a device on the PC'],
  report: ['Build battery report', 'Save a new HTML report in Documents'],
  rebootcheck: ['Check restart status', 'Look for pending Windows Update and servicing restarts'],
}
const commands = Object.fromEntries(Object.entries(tools).map(([key, [label]]) => [key,label]))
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
        cmd: 'rebootcheck',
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
module.exports = { tools, phoneSteps, kinds, commands, groups, makeNode, starter }
