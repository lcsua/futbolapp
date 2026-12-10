(() => {
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const isMobile = window.matchMedia('(max-width: 767px)').matches;
  const root = document.querySelector('[data-v2-champions]');
  if (!root) return;

  /** True when navigating inside Campeones (filters, detail, back). */
  function isInternalChampionsNavigation() {
    try {
      if (!document.referrer) return false;
      const ref = new URL(document.referrer);
      if (ref.origin !== location.origin) return false;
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
        zIndex: 40
      });
      window.confetti({
        particleCount: isMobile ? 2 : 3,
        angle: 120,
        spread: 55,
        origin: { x: 1, y: 0 },
        colors,
        disableForReducedMotion: true,
        zIndex: 40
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
      zIndex: 40
    });
    requestAnimationFrame(frame);
  }

  /** One-shot ceremony: ribbon shine, trophy flare/particles + confetti. */
  function beginCeremony() {
    if (reducedMotion) return;
    // Re-enter from another section → celebrate; stay browsing Campeones → skip.
    if (isInternalChampionsNavigation()) return;
    root.classList.add('is-ceremony');
    fireCelebration();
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
  const closeBtn = lightbox?.querySelector('[data-v2-champion-lightbox-close]');

  function closeLightbox() {
    if (!lightbox) return;
    if (typeof lightbox.close === 'function' && lightbox.open) lightbox.close();
    else lightbox.removeAttribute('open');
    if (lightboxImage) {
      lightboxImage.removeAttribute('src');
      lightboxImage.alt = '';
    }
  }

  function openLightbox(anchor) {
    if (!lightbox || !lightboxImage) return;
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
    if (typeof lightbox.showModal === 'function') lightbox.showModal();
    else lightbox.setAttribute('open', '');
  }

  document.querySelectorAll('[data-v2-champion-photo]').forEach((anchor) => {
    anchor.addEventListener('click', (event) => {
      event.preventDefault();
      openLightbox(anchor);
    });
  });

  closeBtn?.addEventListener('click', closeLightbox);
  lightbox?.addEventListener('click', (event) => {
    if (event.target === lightbox) closeLightbox();
  });
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape') closeLightbox();
  });
})();
