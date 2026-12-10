(() => {
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const isMobile = window.matchMedia('(max-width: 767px)').matches;
  const root = document.querySelector('[data-v2-champions]');
  if (!root) return;

  const isDetailPage = /\/campeones\/\d+\//.test(location.pathname);

  /** True when browsing within the salon (filters / back), not a fresh celebration. */
  function isInternalSalonNavigation() {
    try {
      if (!document.referrer) return false;
      const ref = new URL(document.referrer);
      if (ref.origin !== location.origin) return false;
      // Same URL reload should still celebrate.
      if (ref.pathname === location.pathname && ref.search === location.search) return false;
      // Detail pages always celebrate — opening a champion is the ceremony.
      if (isDetailPage) return false;
      return /\/campeones(\/|$)/.test(ref.pathname) && /\/campeones(\/|$)/.test(location.pathname);
    } catch {
      return false;
    }
  }

  function fireCelebration() {
    if (typeof window.confetti !== 'function') return;

    const colors = ['#E9C46A', '#FFFFFF', '#C0C7D1', '#F4D58D'];
    const particleCount = isMobile ? 48 : 90;
    const end = Date.now() + (isMobile ? 2800 : 3600);
    const frame = () => {
      window.confetti({
        particleCount: isMobile ? 2 : 3,
        angle: 60,
        spread: 55,
        origin: { x: 0, y: 0 },
        colors,
        disableForReducedMotion: true,
        zIndex: 120
      });
      window.confetti({
        particleCount: isMobile ? 2 : 3,
        angle: 120,
        spread: 55,
        origin: { x: 1, y: 0 },
        colors,
        disableForReducedMotion: true,
        zIndex: 120
      });
      if (Date.now() < end) {
        requestAnimationFrame(frame);
      }
    };

    window.confetti({
      particleCount,
      spread: 70,
      startVelocity: 36,
      origin: { y: 0 },
      colors,
      disableForReducedMotion: true,
      zIndex: 120
    });
    requestAnimationFrame(frame);
  }

  function whenConfettiReady(cb) {
    if (typeof window.confetti === 'function') {
      cb();
      return;
    }
    let tries = 0;
    const id = window.setInterval(() => {
      tries += 1;
      if (typeof window.confetti === 'function' || tries > 40) {
        window.clearInterval(id);
        if (typeof window.confetti === 'function') cb();
      }
    }, 25);
  }

  /** One-shot ceremony: ribbon shine, trophy flare/particles + confetti. */
  function beginCeremony() {
    if (reducedMotion) return;
    // Re-enter salon from another section → celebrate; filter within salon → skip.
    // Opening a champion detail always celebrates.
    if (isInternalSalonNavigation()) return;
    root.classList.add('is-ceremony');
    whenConfettiReady(fireCelebration);
  }

  function bindFiltersToggle() {
    const toggle = root.querySelector('[data-v2-champions-filters-toggle]');
    const panel = root.querySelector('[data-v2-champions-filters]');
    if (!(toggle instanceof HTMLElement) || !(panel instanceof HTMLElement)) return;

    toggle.addEventListener('click', () => {
      const open = toggle.getAttribute('aria-expanded') === 'true';
      const next = !open;
      toggle.setAttribute('aria-expanded', next ? 'true' : 'false');
      panel.classList.toggle('is-open', next);
    });
  }

  function boot() {
    beginCeremony();
    bindFiltersToggle();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot, { once: true });
  } else {
    boot();
  }

  const lightbox = document.querySelector('[data-v2-champion-lightbox]');
  const lightboxImage = lightbox?.querySelector('[data-v2-champion-lightbox-image]');
  const lightboxCaption = lightbox?.querySelector('[data-v2-champion-lightbox-caption]');
  const lightboxCounter = lightbox?.querySelector('[data-v2-champion-lightbox-counter]');
  const closeBtn = lightbox?.querySelector('[data-v2-champion-lightbox-close]');
  const prevBtn = lightbox?.querySelector('[data-v2-champion-lightbox-prev]');
  const nextBtn = lightbox?.querySelector('[data-v2-champion-lightbox-next]');
  const photoAnchors = Array.from(document.querySelectorAll('[data-v2-champion-photo]'));
  let lightboxIndex = 0;

  function isLightboxOpen() {
    if (!lightbox) return false;
    return lightbox.open === true || lightbox.hasAttribute('open');
  }

  function closeLightbox() {
    if (!lightbox) return;
    if (typeof lightbox.close === 'function' && lightbox.open) lightbox.close();
    else lightbox.removeAttribute('open');
    if (lightboxImage) {
      lightboxImage.removeAttribute('src');
      lightboxImage.alt = '';
    }
  }

  function showLightboxPhoto(index) {
    if (!lightbox || !lightboxImage || photoAnchors.length === 0) return;
    const total = photoAnchors.length;
    lightboxIndex = ((index % total) + total) % total;
    const anchor = photoAnchors[lightboxIndex];
    const full = anchor.getAttribute('data-full') || anchor.getAttribute('href');
    if (!full) return;
    const caption = anchor.getAttribute('data-caption') || '';
    lightboxImage.src = full;
    lightboxImage.alt = caption || 'Fotografía ampliada';
    if (lightboxCaption) {
      if (caption) {
        lightboxCaption.textContent = caption;
        lightboxCaption.hidden = false;
      } else {
        lightboxCaption.textContent = '';
        lightboxCaption.hidden = true;
      }
    }
    if (lightboxCounter) {
      if (total > 1) {
        lightboxCounter.textContent = `${lightboxIndex + 1} / ${total}`;
        lightboxCounter.hidden = false;
      } else {
        lightboxCounter.textContent = '';
        lightboxCounter.hidden = true;
      }
    }
    const multi = total > 1;
    prevBtn?.toggleAttribute('hidden', !multi);
    nextBtn?.toggleAttribute('hidden', !multi);
  }

  function openLightbox(index) {
    if (!lightbox || !lightboxImage) return;
    showLightboxPhoto(index);
    if (typeof lightbox.showModal === 'function') lightbox.showModal();
    else lightbox.setAttribute('open', '');
  }

  function stepLightbox(delta) {
    if (!isLightboxOpen() || photoAnchors.length < 2) return;
    showLightboxPhoto(lightboxIndex + delta);
  }

  photoAnchors.forEach((anchor, index) => {
    anchor.addEventListener('click', (event) => {
      event.preventDefault();
      openLightbox(index);
    });
  });

  closeBtn?.addEventListener('click', closeLightbox);
  prevBtn?.addEventListener('click', (event) => {
    event.stopPropagation();
    stepLightbox(-1);
  });
  nextBtn?.addEventListener('click', (event) => {
    event.stopPropagation();
    stepLightbox(1);
  });
  lightbox?.addEventListener('click', (event) => {
    if (event.target === lightbox) closeLightbox();
  });
  document.addEventListener('keydown', (event) => {
    if (!isLightboxOpen()) return;
    if (event.key === 'Escape') closeLightbox();
    if (event.key === 'ArrowLeft') {
      event.preventDefault();
      stepLightbox(-1);
    }
    if (event.key === 'ArrowRight') {
      event.preventDefault();
      stepLightbox(1);
    }
  });
})();
