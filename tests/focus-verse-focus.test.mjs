import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import test from 'node:test';

function createFixture() {
  const effects = [];
  class Element {
    constructor() {
      this.children = [];
      this.attrs = new Map();
      this.dataset = {};
      this.style = { setProperty() {}, removeProperty() {} };
      this.classList = { add() {}, remove() {}, toggle() {} };
      this.offsetHeight = this.scrollHeight = 20;
    }
    get firstElementChild() { return this.children[0]; }
    getBoundingClientRect() { return { top: 0, height: 20 }; }
    append(node) { this.insertBefore(node, null); }
    insertBefore(node, ref) {
      const i = ref ? this.children.indexOf(ref) : this.children.length;
      this.children.splice(i, 0, node);
      node.parent = this;
    }
    replaceChildren() { this.children.length = 0; }
    remove() { this.parent.children.splice(this.parent.children.indexOf(this), 1); }
    addEventListener() {}
    setAttribute(name, value) { this.attrs.set(name, value); }
    toggleAttribute(name, on) { on ? this.setAttribute(name, '') : this.attrs.delete(name); }
    animate() {
      let finish, reject;
      const motion = {
        playState: 'running',
        finished: new Promise((resolve, fail) => { finish = resolve; reject = fail; }),
        complete() { this.playState = 'finished'; finish(); },
        cancel() { this.playState = 'idle'; reject(new Error('cancelled')); },
      };
      effects.push(motion);
      return motion;
    }
  }
  const stack = new Element();
  const focus = {
    focusCatalog: { classifyBilingualScript: () => 'latin', hasEastAsianSongContext: () => false, isPredominantlyHan: () => false },
    focusMediaTimeline: {
      verseRange: (count, center, radius) => ({ first: Math.max(0, center - radius - 1), last: Math.min(count - 1, center + radius + 1) }),
      verseMotionMs: () => 240,
    },
  };
  runInNewContext(readFileSync(new URL('../src/AFMediaBar/Assets/Focus/multiline.js', import.meta.url), 'utf8'), {
    window: focus,
    document: { createElement: () => new Element() },
    getComputedStyle: () => ({ transform: 'none' }),
    DOMMatrix: class {
      a = 1;
      f = 0;
      scale() { return this; }
      toString() { return 'matrix(1,0,0,1,0,0)'; }
    },
  });
  const verses = focus.createFocusVerses(stack, () => {});
  const lines = ['One', 'Two', 'Three', 'Four', 'Five'].map(text => ({ text }));
  const stage = {};
  const type = { family: 'test', scale: 1 };
  return {
    stack, effects, verses,
    show: (index, reduced = false, context = true) =>
      verses.render(lines, { index, age: 0 }, index, 900, 650, false, true, false, stage, type, reduced, 1, context),
    peripheral: () => stack.attrs.has('data-peripheral-focus'),
  };
}

test('Focus keeps the same peripheral filter before, during and after an interrupted glide', async () => {
  const f = createFixture();
  f.show(1);
  assert.equal(f.peripheral(), true);
  f.show(2);
  assert.ok(f.effects.length > 1);
  assert.equal(f.peripheral(), true);
  const old = f.effects.slice();
  old[0].complete();
  await new Promise(setImmediate);
  assert.equal(f.peripheral(), true);
  f.show(3);
  await new Promise(setImmediate);
  assert.equal(f.peripheral(), true, 'replacing an animation must not change the filter');
  for (const motion of f.effects.slice(old.length)) motion.complete();
  await new Promise(setImmediate);
  assert.equal(f.peripheral(), true);
  f.show(3, true);
  assert.equal(f.peripheral(), false, 'reduced motion leaves effects disabled');
  f.show(3, false, false);
  assert.equal(f.peripheral(), false, 'single-line/preview treatment stays unchanged');
});

test('Only distant glyph spans get the resting filter; no animated filter', () => {
  const css = readFileSync(new URL('../src/AFMediaBar/Assets/Focus/stage.css', import.meta.url), 'utf8');
  assert.match(css, /#verse-stack\[data-peripheral-focus\] \.verse\[data-depth="2"\][^{]+> span\s*\{\s*filter:\s*blur\(\.38px\)/);
  assert.doesNotMatch(css, /transition(?:-property)?\s*:\s*filter\b/);
});