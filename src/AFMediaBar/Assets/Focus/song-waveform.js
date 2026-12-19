(() => {
  'use strict';

  const pointCount = 32;
  const ns = 'http://www.w3.org/2000/svg';
  const barCount = 7;
  const minSpan = 3.5, maxSpan = 31;
  function spansFor(values) {
    if (!Array.isArray(values) || values.length !== pointCount * 2) return null;
    const heights = [];
    for (let bar = 0; bar < barCount; bar++) {
      const a = Math.floor(bar * pointCount / barCount);
      const b = Math.floor((bar + 1) * pointCount / barCount);
      let peak = 0;
      for (let i = a; i < b; i++) {
        const lo = values[i * 2], hi = values[i * 2 + 1];
        if (!Number.isFinite(lo) || !Number.isFinite(hi) || lo < -1 || lo > 0 || hi < 0 || hi > 1)
          return null;
        peak = Math.max(peak, -lo, hi);
      }
      heights.push(minSpan + (maxSpan - minSpan) * peak);
    }
    return heights;
  }

  window.createFocusSongWaveform = host => {
    const svg = document.createElementNS(ns, 'svg');
    svg.classList.add('focus-song-waveform');
    svg.setAttribute('viewBox', '0 0 70 36');
    svg.setAttribute('aria-hidden', 'true');
    svg.setAttribute('focusable', 'false');
    const bars = Array.from({ length: barCount }, (_, i) => {
      const bar = document.createElementNS(ns, 'rect');
      bar.setAttribute('x', String(35 + (i - 3) * 8.5 - minSpan / 2));
      bar.setAttribute('width', String(minSpan));
      bar.setAttribute('height', String(minSpan));
      bar.setAttribute('y', String(18 - minSpan / 2));
      bar.setAttribute('rx', String(minSpan / 2));
      bar.classList.add('focus-song-waveform-bar');
      return bar;
    });
    svg.append(...bars);

    const motion = matchMedia('(prefers-reduced-motion: reduce)');
    const contrast = matchMedia('(forced-colors: active)');
    let wants, track, playing = false, visible = false, stale = 0;
    let last = Array(barCount).fill(minSpan);
    function paint(heights) {
      const signal = Boolean(heights?.some(span => span > minSpan));
      svg.toggleAttribute('data-signal', signal);
      for (let i = 0; i < bars.length; i++) {
        const span = heights?.[i] ?? minSpan;
        if (Math.abs(last[i] - span) < .01) continue;
        last[i] = span;
        bars[i].style.setProperty('--island-bar-span', span.toFixed(2) + 'px');
      }
      return signal;
    }
    function clear() {
      clearTimeout(stale);
      stale = 0;
      paint(null);
    }
    function sync() {
      const next = visible && playing && !document.hidden && !motion.matches && !contrast.matches;
      svg.toggleAttribute('hidden', !visible);
      if (!next) clear();
      if (wants !== next) {
        wants = next;
        host?.postMessage({ type: 'waveformVisibility', visible: next });
      }
    }
    document.addEventListener('visibilitychange', sync);
    motion.addEventListener('change', sync);
    contrast.addEventListener('change', sync);
    window.addEventListener('pagehide', () => { visible = false; sync(); });

    return {
      element: svg,
      setState(trackId, noLyricsView, isPlaying) {
        if (trackId !== track) clear();
        track = trackId;
        visible = Boolean(noLyricsView);
        playing = Boolean(isPlaying);
        sync();
      },
      receive(message) {
        if (message?.type !== 'songWaveform') return false;
        if (!wants || message.trackId !== track) return true;
        clearTimeout(stale);
        if (paint(spansFor(message.values))) stale = setTimeout(clear, 150);
        return true;
      },
    };
  };
})();
