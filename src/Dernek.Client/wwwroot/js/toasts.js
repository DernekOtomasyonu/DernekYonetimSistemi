// Toast layout and dismissal are purely client-side and do not modify Blazor-owned markup.
(() => {
  const timers = new WeakMap();
  const selector = "[data-ui-toast]";
  function layout() {
    let offset = 0;
    const toasts = [...document.querySelectorAll(selector)].filter(t => !t.hidden).reverse();
    for (const toast of toasts) {
      const value = offset + "px";
      if (toast.style.getPropertyValue("--toast-offset") !== value) toast.style.setProperty("--toast-offset", value);
      offset += toast.getBoundingClientRect().height + 8;
    }
  }
  function dismiss(toast) {
    const timer = timers.get(toast);
    if (timer) clearTimeout(timer);
    toast.hidden = true;
    layout();
  }
  function refresh() {
    document.querySelectorAll(selector).forEach(toast => {
      if (timers.has(toast)) return;
      // Success messages disappear automatically; errors remain readable until dismissed.
      timers.set(toast, toast.dataset.toastError === "true" ? 0 : setTimeout(() => dismiss(toast), 5500));
    });
    layout();
  }
  document.addEventListener("click", e => {
    const close = e.target instanceof Element && e.target.closest("[data-toast-close]");
    if (close) { const toast = close.closest(selector); if (toast) dismiss(toast); }
  });
  new MutationObserver(refresh).observe(document.body, { childList: true, subtree: true });
  window.addEventListener("resize", layout);
  refresh();
})();
