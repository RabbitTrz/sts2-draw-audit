/* Full-page wheel deck: one wheel gesture = one slide, fixed 1600×900 stage scaled to fit. */
(() => {
  'use strict';
  const STAGE_W = 1600;
  const STAGE_H = 900;
  const stage = document.getElementById('stage');
  const slidesHost = document.getElementById('slides');
  const slides = Array.from(document.querySelectorAll('.slide'));
  const rail = document.getElementById('deck-rail');
  const railTip = document.getElementById('rail-tip');
  const hudCurrent = document.getElementById('hud-current');
  const hudTotal = document.getElementById('hud-total');
  const hudSection = document.getElementById('hud-section');
  const progressFill = document.getElementById('progress-fill');
  const total = slides.length;
  let current = 0;
  let locked = false;
  let lockTimer = null;
  let wheelSum = 0;
  let wheelResetTimer = null;
  let touchStartY = null;

  slides.forEach((slide, i) => {
    slide.style.setProperty('--i', i);
    slide.dataset.index = String(i);
  });
  if (hudTotal) hudTotal.textContent = String(total).padStart(2, '0');

  function fitStage() {
    const scale = Math.min(window.innerWidth / STAGE_W, window.innerHeight / STAGE_H);
    stage.style.setProperty('--scale', String(scale));
  }

  function buildRail() {
    slides.forEach((slide, i) => {
      const dot = document.createElement('button');
      dot.type = 'button';
      dot.className = 'rail-dot';
      dot.setAttribute('aria-label', `第 ${i + 1} 页：${slide.dataset.title || ''}`);
      dot.title = slide.dataset.title || `第 ${i + 1} 页`;
      dot.addEventListener('click', () => goTo(i));
      dot.addEventListener('mouseenter', () => {
        railTip.textContent = `${String(i + 1).padStart(2, '0')} · ${slide.dataset.title || ''}`;
        railTip.classList.add('show');
      });
      dot.addEventListener('mouseleave', () => railTip.classList.remove('show'));
      rail.appendChild(dot);
    });
  }

  function render() {
    slidesHost.style.setProperty('--current', current);
    slides.forEach((slide, i) => {
      const active = i === current;
      slide.classList.toggle('active', active);
      slide.setAttribute('aria-hidden', active ? 'false' : 'true');
    });
    const dots = rail.querySelectorAll('.rail-dot');
    dots.forEach((dot, i) => dot.classList.toggle('active', i === current));
    hudCurrent.textContent = String(current + 1).padStart(2, '0');
    hudSection.textContent = slides[current].dataset.title || '';
    progressFill.style.width = `${((current + 1) / total) * 100}%`;
    document.title = `${String(current + 1).padStart(2, '0')}/${String(total).padStart(2, '0')} · ${slides[current].dataset.title || ''} · 游戏数值设计中的蒙特卡洛方法`;
    try {
      history.replaceState(null, '', `#slide-${current + 1}`);
    } catch (_) {
      /* file:// in some browsers may restrict history; ignore */
    }
  }

  function goTo(index) {
    if (locked) return;
    const next = Math.max(0, Math.min(total - 1, index));
    if (next === current) return;
    current = next;
    locked = true;
    render();
    clearTimeout(lockTimer);
    lockTimer = setTimeout(() => { locked = false; }, 780);
  }

  function go(delta) {
    goTo(current + delta);
  }

  function initFromHash() {
    const m = /slide-(\d+)/.exec(location.hash || '');
    if (!m) return;
    const idx = Number(m[1]) - 1;
    if (Number.isInteger(idx) && idx >= 0 && idx < total) current = idx;
  }

  window.addEventListener('resize', fitStage);
  window.addEventListener('hashchange', () => {
    const m = /slide-(\d+)/.exec(location.hash || '');
    if (!m) return;
    const idx = Number(m[1]) - 1;
    if (idx >= 0 && idx < total && idx !== current && !locked) goTo(idx);
  });

  window.addEventListener('wheel', (event) => {
    event.preventDefault();
    if (locked) return;
    if (Math.abs(event.deltaY) < 6) return;
    wheelSum += event.deltaY;
    clearTimeout(wheelResetTimer);
    wheelResetTimer = setTimeout(() => { wheelSum = 0; }, 140);
    if (Math.abs(wheelSum) >= 42) {
      const dir = wheelSum > 0 ? 1 : -1;
      wheelSum = 0;
      go(dir);
    }
  }, { passive: false });

  window.addEventListener('keydown', (event) => {
    const key = event.key;
    if (key === 'ArrowDown' || key === 'ArrowRight' || key === 'PageDown' || key === ' ') {
      event.preventDefault();
      go(1);
    } else if (key === 'ArrowUp' || key === 'ArrowLeft' || key === 'PageUp') {
      event.preventDefault();
      go(-1);
    } else if (key === 'Home') {
      event.preventDefault();
      goTo(0);
    } else if (key === 'End') {
      event.preventDefault();
      goTo(total - 1);
    } else if (key === 'f' || key === 'F') {
      if (!document.fullscreenElement) {
        document.documentElement.requestFullscreen?.().catch(() => {});
      } else {
        document.exitFullscreen?.().catch(() => {});
      }
    }
  });

  window.addEventListener('touchstart', (event) => {
    if (event.touches.length === 1) touchStartY = event.touches[0].clientY;
  }, { passive: true });
  window.addEventListener('touchend', (event) => {
    if (touchStartY == null || event.changedTouches.length !== 1) return;
    const dy = touchStartY - event.changedTouches[0].clientY;
    touchStartY = null;
    if (Math.abs(dy) < 46) return;
    go(dy > 0 ? 1 : -1);
  }, { passive: true });

  buildRail();
  initFromHash();
  fitStage();
  slidesHost.classList.add('no-transition');
  render();
  requestAnimationFrame(() => {
    requestAnimationFrame(() => slidesHost.classList.remove('no-transition'));
  });
})();
