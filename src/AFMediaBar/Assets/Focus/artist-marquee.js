(() => {
  'use strict';

  // One full copy-length plus a small gap. At the loop boundary the second
  // copy takes the first one's exact position, so there is no reverse sweep.
  window.createFocusArtistMarquee = viewport => {
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    let value, scheduled = false, signature, force = false;
    viewport.classList.add('focus-artist-marquee');
    viewport.dir = 'auto';

    function update() {
      scheduled = false;
      const width = viewport.clientWidth;
      const next = `${width}:${reduced.matches}:${value}`;
      if (!force && signature === next) return;
      force = false;
      signature = next;
      viewport.replaceChildren(value || '');
      if (!value || !width || reduced.matches || viewport.scrollWidth <= width + 1) return;

      const rail = document.createElement('span');
      rail.className = 'focus-artist-marquee-rail';
      const original = document.createElement('span');
      original.dir = 'auto';
      original.textContent = value;
      const copy = original.cloneNode(true);
      copy.setAttribute('aria-hidden', 'true');
      rail.append(original, copy);
      viewport.replaceChildren(rail);
      const natural = original.getBoundingClientRect().width;
      const gap = Math.min(42, Math.max(22, width * .09));
      rail.style.setProperty('--artist-marquee-gap', gap + 'px');
      rail.style.setProperty('--artist-marquee-travel', (natural + gap) + 'px');
      rail.style.setProperty('--artist-marquee-duration', ((natural + gap) / 28) + 's');
    }

    function schedule(refresh = false) {
      force ||= refresh === true;
      if (scheduled) return;
      scheduled = true;
      requestAnimationFrame(update);
    }

    const observer = new ResizeObserver(() => schedule());
    observer.observe(viewport);
    reduced.addEventListener('change', () => schedule(true));
    document.fonts?.ready.then(() => schedule(true));
    return next => {
      next = typeof next === 'string' ? next : '';
      if (next === value) return;
      value = next;
      if (value) viewport.title = value;
      else viewport.removeAttribute('title');
      schedule();
    };
  };
})();
