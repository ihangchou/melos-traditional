import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';

const root = new URL('../src/AFMediaBar/', import.meta.url);
const read = file => readFileSync(new URL(file, root), 'utf8');
function fixture() {
  class Element {
    constructor() {
      this.children = []; this.attrs = new Map(); this.properties = new Map();
      this.style = { setProperty: (k, v) => this.properties.set(k, v) };
      this.classList = { add() {} };
      this.clientWidth = 160;
      this.textContent = '';
    }
    replaceChildren(...kids) { this.children = kids; }
    append(...kids) { this.children.push(...kids); }
    cloneNode() { const clone = new Element(); clone.textContent = this.textContent; return clone; }
    setAttribute(k, v) { this.attrs.set(k, v); }
    removeAttribute(k) { this.attrs.delete(k); }
    get scrollWidth() { return typeof this.children[0] === 'string' ? this.children[0].length * 10 : this.clientWidth; }
    getBoundingClientRect() { return { width: this.textContent.length * 10 }; }
  }
  const platform = { raf: [], reduced: { matches: false, addEventListener(_, cb) { this.changed = cb; } } };
  const document = { createElement: () => new Element() };
  const window = {};
  runInNewContext(read('Assets/Focus/artist-marquee.js'), {
    window, document, matchMedia: () => platform.reduced,
    ResizeObserver: class { constructor(cb) { platform.resized = cb; } observe() {} },
    requestAnimationFrame: cb => platform.raf.push(cb),
  });
  const element = new Element();
  const display = window.createFocusArtistMarquee(element);
  return { element, display, platform, flush() { while (platform.raf.length) platform.raf.shift()(); } };
}

test('overflowing artist gets two identical copies, one accessible, and one exact forward travel period', () => {
  const x = fixture();
  const long = '歌手及更多合作音樂人與樂團共同演出 / Ensemble';
  x.display(long);
  x.flush();
  const rail = x.element.children[0];
  const gap = parseFloat(rail.properties.get('--artist-marquee-gap'));
  const travel = parseFloat(rail.properties.get('--artist-marquee-travel'));
  assert.equal(rail.children[0].textContent, long);
  assert.equal(rail.children[1].textContent, long);
  assert.equal(rail.children[1].attrs.get('aria-hidden'), 'true');
  assert.equal(travel, long.length * 10 + gap);
  assert.equal(parseFloat(rail.properties.get('--artist-marquee-duration')), travel / 28);
  assert.equal(x.element.title, long);
  x.display(long);
  x.flush();
  assert.equal(x.element.children[0], rail, 'Repeated player state does not restart the loop.');
  x.element.clientWidth = 800;
  x.platform.resized(); x.flush();
  assert.equal(x.element.children[0], long, 'Resizing to fit restores a static artist line.');
});

test('short, reduced-motion and hidden artists stay still; reappearance or motion opt-in remeasures', () => {
  const x = fixture();
  x.display('林家謙'); x.flush();
  assert.equal(x.element.children[0], '林家謙');
  const long = '歌手及更多其他合作音樂人和大型交響樂團共同演出';
  x.platform.reduced.matches = true;
  x.platform.reduced.changed();
  x.display(long); x.flush();
  assert.equal(x.element.children[0], long);
  x.element.clientWidth = 0;
  x.platform.reduced.matches = false;
  x.platform.reduced.changed(); x.flush();
  assert.equal(x.element.children[0], long);
  x.element.clientWidth = 160;
  x.platform.resized(); x.flush();
  assert.equal(x.element.children[0].className, 'focus-artist-marquee-rail');
});

test('actual native surfaces use the title loop in clipped artist viewports and Focus registers its module', () => {
  const names = ['WideArtistText', 'WideReadingArtist', 'LandscapeArtist', 'WideShowcaseArtist', 'ArtistText', 'SquareArtistText'];
  for (const [file, items] of [
    ['Views/Windows/DesktopMusicCardWindow.xaml', names],
    ['Views/Windows/TaskbarFullPanelWindow.xaml', ['ArtistText']],
  ]) {
    const markup = read(file);
    for (const name of items) {
      const clipped = new RegExp('<Canvas x:Name="' + name + 'Viewport"[^>]+ClipToBounds="True"[^>]*>([\\s\\S]*?)</Canvas>');
      const canvas = markup.match(clipped)?.[1] ?? '';
      assert.ok(canvas.includes('x:Name="' + name + '"'), name);
      assert.ok(canvas.includes('Width="{Binding ActualWidth, ElementName=' + name + 'Viewport}"'), name);
      assert.ok(canvas.includes('components:HoverTitleMarquee.AutoScroll="True"'), name);
    }
  }
  assert.match(read('Assets/Focus/focus.html'), /'artist-marquee\.js',[\s\S]*'viewer\.js'/);
  assert.match(read('Assets/Focus/viewer.js'), /setArtist\(data\.artist\)/);
  assert.match(read('Assets/Focus/viewer.js'), /setTrackArtist\(media\.artist\)/);
  assert.match(read('Assets/Focus/stage.css'), /artist-marquee-loop[^;]*linear 1s infinite/);
  assert.doesNotMatch(read('Assets/Focus/stage.css'), /artist-marquee-loop[^;]*alternate/);
});
