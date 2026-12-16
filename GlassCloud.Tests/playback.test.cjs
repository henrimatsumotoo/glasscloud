// Execute com node --test GlassCloud.Tests/playback.test.cjs
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../GlassCloud/Services/WidgetPlayer.cs'), 'utf8');
const script = source.split('<script>')[1].split('</script>')[0];

function player(load = {}, position = 9940) {
  const calls = [];
  const events = {}, messages = [], timers = new Set();
  let receive;
  const widget = {
    bind(name, fn) { events[name] = fn; },
    setVolume() {}, play() { calls.push('play'); }, pause() {}, seekTo(ms) { calls.push(ms); },
    getCurrentSound(fn) { fn({ duration: 10000 }); },
    isPaused(fn) { fn(true); },
    getPosition(fn) { fn(0); }
  };
  const Widget = () => widget;
  Widget.Events = new Proxy({}, { get: (_, name) => name });
  const webview = {
    postMessage(msg) { messages.push(msg); },
    addEventListener(name, fn) { receive = fn; }
  };
  vm.runInNewContext(script, {
    SC: { Widget }, window: { chrome: { webview } }, URLSearchParams,
    document: { getElementById: () => ({}) },
    setTimeout(fn) { timers.add(fn); return fn; },
    clearTimeout(fn) { timers.delete(fn); }
  });
  const send = (type, extra = {}) => receive({ data: { type, requestId: 1, url: 'https://soundcloud.com/test/song', ...extra } });
  send('load', load);
  events.READY();
  events.PLAY();
  events.PLAY_PROGRESS({ currentPosition: position });
  return { events, send, calls, messages, settle() {
    for (const fn of [...timers]) fn();
    return messages.filter(m => m.type === 'finish').length;
  }};
}

test('carregamento sob demanda aplica a posição antes do play', () => {
  const p = player({ autoPlay: true, ms: 5000 }, 5000);
  assert.deepEqual(p.calls, [5000, 'play']);
});

test('progresso agrupa atualizações próximas e envia pausa imediatamente', () => {
  const p = player({}, 1000);
  p.messages.length = 0;
  for (const currentPosition of [1010, 1100, 1200, 1250]) p.events.PLAY_PROGRESS({ currentPosition });
  p.events.PAUSE();
  const states = p.messages.filter(m => m.type === 'state');
  assert.deepEqual(states.filter(m => m.playing).map(m => m.positionMs), [1200]);
  assert.equal(states[1].playing, false);
  assert.equal(states[1].positionMs, 1250);
});

test('PAUSE e retorno a zero sem FINISH avançam uma única vez', () => {
  const p = player();
  p.events.PAUSE();
  assert.equal(p.settle(), 1);
  p.events.FINISH();
  assert.equal(p.settle(), 1);
});

test('FINISH normal cancela a verificação adicional', () => {
  const p = player();
  p.events.PAUSE();
  p.events.FINISH();
  assert.equal(p.settle(), 1);
});

test('pausa manual no último segundo mantém a faixa', () => {
  const p = player();
  p.send('pause');
  p.events.PAUSE();
  assert.equal(p.settle(), 0);
});
