import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import assert from 'node:assert/strict';
import test from 'node:test';
const dir = new URL('../src/AFMediaBar/Assets/Focus/', import.meta.url);
const source = name => readFileSync(new URL(name, dir), 'utf8');
const window = {};
runInNewContext(source('stage-catalog.js'), { window });
const { hasEastAsianSongContext, isPredominantlyHan } = window.focusCatalog;

test('Han optics allow Chinese punctuation and reject Latin, kana and Hangul lyrics', () => {
  assert.ok(isPredominantlyHan('\u6708\u5149\u843d\u5728\u6211\u624b\u88e1\u3002'));
  assert.ok(isPredominantlyHan('\u6708\u5149\u843d\u5728\u6211\u624b\u88e1 A'));
  assert.ok(!isPredominantlyHan('Light in the night'));
  assert.ok(!isPredominantlyHan('\u541b\u306e\u540d\u306f'));
  assert.ok(!isPredominantlyHan('\uc0ac\ub791\ud574'));
  assert.ok(hasEastAsianSongContext([{text:'\u591c\u7a7a'}, {text:'\u305d\u3089'}]));
  assert.ok(hasEastAsianSongContext([{text:'\u591c\u7a7a'}, {text:'\ud55c\uad6d'}]));
  assert.ok(!hasEastAsianSongContext([{text:'\u591c\u7a7a\u3001\u6708\u5149\u3002'}]));
});
test('only the default classic face and monolingual originals use Han optics', () => {
  assert.match(source('multiline.js'), /type\.auto && type\.tone !== 'kai' && !paired/);
  assert.match(source('multiline.js'), /!hasEastAsianContext && !lines\[i\]\.translation/);
  assert.match(source('viewer.js'), /!hasEastAsianContext && !row\.translation/);
  assert.match(source('stage.css'), /#verse-stack\[data-han-default\]\[data-tone="sans"\] \.verse-original\[data-han\][^}]+font-family/);
});
