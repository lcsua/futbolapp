(() => {
  // team-carousel.js owns the scroll buttons; here we only center the active tab.
  function revealActive(root) {
    const track = root.querySelector('[data-v2-league-tabs]');
    if (!(track instanceof HTMLElement)) return;
    const active = track.querySelector('.v2-tabs__link.is-active, [data-v2-league-tab][aria-current="page"]');
    if (!(active instanceof HTMLElement)) return;

    const left = active.offsetLeft;
    const right = left + active.offsetWidth;
    const viewLeft = track.scrollLeft;
    const viewRight = viewLeft + track.clientWidth;
    if (left < viewLeft + 12 || right > viewRight - 12) {
      track.scrollTo({ left: Math.max(0, left - 24), behavior: 'auto' });
    }
  }

  function boot() {
    document.querySelectorAll('[data-v2-league-sections]').forEach(revealActive);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot);
  } else {
    boot();
  }
})();
