// Execute com node --test GlassCloud.Tests/playback.test.cjs
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '../GlassCloud/Services/WidgetPlayer.cs'), 'utf8');
const script = source.split('<script>')[1].split('</script>')[0];

function player() {
  const events = {}, messages = [], timers = new Set();
  let receive;
  const widget = {
    bind(name, fn) { events[name] = fn; },
    setVolume() {}, play() {}, pause() {}, seekTo() {},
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
  const send = type => receive({ data: { type, requestId: 1, url: 'https://soundcloud.com/test/song' } });
  send('load');
  events.READY();
  events.PLAY();
  events.PLAY_PROGRESS({ currentPosition: 9940 });
  return { events, send, settle() {
    for (const fn of [...timers]) fn();
    return messages.filter(m => m.type === 'finish').length;
  }};
}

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
