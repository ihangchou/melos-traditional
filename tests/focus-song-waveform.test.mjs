import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';

const base = new URL('../src/AFMediaBar/Assets/Focus/', import.meta.url);
const source = name => readFileSync(new URL(name, base), 'utf8');
function setup() {
  const sent = [], timers = new Map(), listeners = {}, media = new Map();
  let token = 0;
  function node() {
    const attrs = new Map();
    return {
      attrs, children: [], classList: { add() {} },
      style: { setProperty: (k, v) => attrs.set(k, v) },
      setAttribute(k, v) { attrs.set(k, v); },
      toggleAttribute(k, v) { if (v) attrs.set(k, ''); else attrs.delete(k); },
      append(...children) { this.children.push(...children); },
    };
  }
  const document = { hidden: false, createElementNS: node, addEventListener(k, fn) { listeners[k] = fn; } };
  const window = { addEventListener(k, fn) { listeners[k] = fn; } };
  runInNewContext(source('song-waveform.js'), {
    document, window,
    matchMedia(query) {
      const entry = { matches: false, addEventListener(_, fn) { this.change = fn; } };
      media.set(query, entry);
      return entry;
    },
    setTimeout(fn) { const id = ++token; timers.set(id, fn); return id; },
    clearTimeout(id) { timers.delete(id); },
  });
  const wave = window.createFocusSongWaveform({ postMessage: msg => sent.push(msg) });
  return { wave, sent, timers, listeners, document, media,
    spans: () => wave.element.children.map(rect => rect.attrs.get('--island-bar-span') ?? '3.50px') };
}
const idle = Array(7).fill('3.50px');
const firstTall = ['24.13px', ...idle.slice(1)];
const path = ({spans}) => JSON.stringify(spans());
const silentPath = JSON.stringify(idle);
const audiblePath = JSON.stringify(firstTall);
const values = [-.5, .75, ...Array(62).fill(0)];
const message = (trackId, ranges = values) => ({ type: 'songWaveform', trackId, values: ranges });
test('both Focus views use the same capped waveform module before metadata dispatch', () => {
  const viewer = source('viewer.js');
  const html = source('focus.html');
  const host = source('../../Views/Windows/FocusLyricsWindow.cs');
  assert.match(viewer, /wave\.receive\(data\) \|\|/);
  assert.match(viewer, /songWaveform\.receive\(state\) \|\|/);
  assert.match(html, /'song-waveform\.js'[\s\S]*'viewer\.js'/);
  assert.match(host, /Interval = TimeSpan.FromMilliseconds\(40\)/);
  assert.match(host, /new \{ Type = "songWaveform", TrackId = trackId, Values = values \}/);
  assert.match(host, /snapshot\.Lyrics\?\.Document\.Lines.Count \?\? 0\) == 0/);
  assert.match(host, /string.Equals\(snapshot.SourceId, AppleMusicTimeline.SourceId/);
  assert.doesNotMatch(viewer, /\bnoLyrics\b|mac-no-lyrics/);
  assert.doesNotMatch(source('interface-text.js'), /No synced lyrics/);
  assert.match(source('stage.css'), /\.mac-lyrics\.is-waveform-only\s*\{[^}]*place-items: center/);
});
test('the graph uses signed real peaks only and ignores malformed or old frames', () => {
  const x = setup();
  x.wave.setState(8, true, true);
  x.wave.receive(message(7));
  assert.equal(path(x), silentPath);
  x.wave.receive(message(8));
  assert.equal(path(x), audiblePath);
  x.wave.receive(message(8, [2, ...values.slice(1)]));
  assert.equal(path(x), silentPath);
  x.wave.receive(message(8, [0]));
  assert.equal(path(x), silentPath);
  x.wave.receive(message(8, Array(64).fill(0)));
  assert.equal(path(x), silentPath);
  x.wave.receive(message(8));
  x.wave.setState(9, true, true);
  assert.equal(path(x), silentPath);
});
test('pause, lyrics, hiding, reduced motion and expiry all clear real bars', () => {
  const x = setup();
  x.wave.setState(2, true, true);
  x.wave.receive(message(2));
  [...x.timers.values()][0]();
  assert.equal(path(x), silentPath);
  x.wave.receive(message(2));
  x.wave.setState(2, true, false);
  assert.equal(path(x), silentPath);
  assert.ok(!x.wave.element.attrs.has('hidden'));
  assert.equal(x.sent.at(-1).visible, false);
  x.wave.setState(2, false, true);
  assert.ok(x.wave.element.attrs.has('hidden'));
  x.wave.setState(2, true, true);
  x.wave.receive(message(2));
  x.document.hidden = true;
  x.listeners.visibilitychange();
  assert.equal(path(x), silentPath);
  assert.equal(x.sent.at(-1).visible, false);
  x.document.hidden = false;
  x.listeners.visibilitychange();
  x.wave.receive(message(2));
  assert.notEqual(path(x), silentPath);
  const reduced = x.media.get('(prefers-reduced-motion: reduce)');
  reduced.matches = true;
  reduced.change();
  assert.equal(path(x), silentPath);
  assert.equal(x.sent.at(-1).visible, false);
});
