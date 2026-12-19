import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';

const root = new URL('../src/AFMediaBar/Assets/Focus/', import.meta.url);
const viewer = readFileSync(new URL('viewer.js', root), 'utf8');
const css = readFileSync(new URL('stage.css', root), 'utf8');
const bridge = readFileSync(new URL('../../Views/Windows/FocusLyricsWindow.cs', root), 'utf8');
const { updateAlbumPalette, syncAlbumPalette, shouldUseSceneAlbumField } = runInNewContext(
  viewer.slice(viewer.indexOf('const paletteKeys'), viewer.indexOf('const desktopPlayerLayout')) +
  '({ updateAlbumPalette, syncAlbumPalette, shouldUseSceneAlbumField })'
);
function target() {
  const props = new Map();
  const classes = new Set();
  return { props, classes, style: { setProperty: (k, v) => props.set(k, v),
    removeProperty: k => props.delete(k) },
    classList: { toggle: (k, on) => on ? classes.add(k) : classes.delete(k) } };
}

test('both Focus layouts use the bridge field exactly and discard missing or invalid palettes', () => {
  const palette = ['#201040', '#352243', '#102037', '#553c62', '#234160', '#744d65', '#f7fafc', '#ccddea'];
  for (const layout of [target(), target()]) {
    updateAlbumPalette(layout, palette);
    assert.deepEqual([...layout.props.values()], palette);
    assert.ok(layout.classes.has('has-album-field'));
    updateAlbumPalette(layout, [...palette.slice(0, -1), 'rgb(255 255 255)']);
    assert.equal(layout.props.size, 0);
    assert.ok(!layout.classes.has('has-album-field'));
    updateAlbumPalette(layout, palette);
    updateAlbumPalette(layout, null);
    assert.equal(layout.props.size, 0);
  }
  assert.match(bridge, /ResolveSharedAlbumAppearance\(source, BitmapHelper\.UseAlbumArtAsAccentColor\)/);
  assert.match(bridge, /SleevePalette = _sleevePalette/);
  assert.match(viewer, /syncAlbumPalette\(player, data, changed\)/);
  assert.match(viewer, /syncAlbumPalette\(bgWrap, state, changedSong\)/);
  const noCover=target();
  syncAlbumPalette(noCover, { isConnected:true, sleeve:'', sleevePalette:palette }, true);
  assert.deepEqual([...noCover.props.values()], palette, 'a missing JPEG does not suppress the field');
  syncAlbumPalette(noCover, { isConnected:true, position:30 }, false);
  assert.deepEqual([...noCover.props.values()], palette, 'progress messages cannot wash out the field');
  syncAlbumPalette(noCover, { isConnected:true, sleevePalette:[] }, false);
  assert.equal(noCover.props.size,0,'explicit removal clears the old album');
  syncAlbumPalette(noCover, { isConnected:true, sleevePalette:palette }, false);
  syncAlbumPalette(noCover, { isConnected:false }, false);
  assert.equal(noCover.props.size,0);
});

test('manual and rotating scenes keep their colours; automatic hues affect only the scene', () => {
  assert.ok(shouldUseSceneAlbumField('fixed', false));
  assert.ok(shouldUseSceneAlbumField('song', false));
  assert.ok(!shouldUseSceneAlbumField('fixed', true));
  assert.ok(!shouldUseSceneAlbumField('rotate', false));
  assert.match(css, /\.stage-bg-wrap\.has-album-field\.uses-album-field,\s*\.mac-player\.has-album-field\s*\{[^}]*radial-gradient[^}]*linear-gradient\(145deg, var\(--mac-p1\), var\(--mac-p2\) 50%, var\(--mac-p3\)\)/);
  assert.match(css, /\.mac-player\.has-album-field \.mac-line\[aria-current="true"\] \.mac-original \{ color: var\(--mac-ink\); \}/);
  assert.match(css, /#lab-trigger\.is-active,\s*#verse-toggle\[aria-pressed="true"\]\s*\{\s*background:[^}]*border-radius:/);
  assert.doesNotMatch(css, /#(?:lab-trigger\.is-active|verse-toggle\[aria-pressed="true"\])\s*\{[^}]*text-decoration:/);
});
