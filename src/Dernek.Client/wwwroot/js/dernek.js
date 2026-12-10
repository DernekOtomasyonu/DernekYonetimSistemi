// Ayarlar: yazi boyutu (en az 16px, sample sarti) ve tema (localStorage + html class)
window.dernekUi = {
  setFontScale: function (px) {
    document.documentElement.style.fontSize = px + "px";
    try { localStorage.setItem("dernek-font-px", String(px)); } catch (e) {}
  },
  setDark: function (dark) {
    document.documentElement.classList.toggle("ui-dark", !!dark);
    try { localStorage.setItem("dernek-dark", dark ? "1" : "0"); } catch (e) {}
  },
  setCurrency: function (value) {
    try { localStorage.setItem("dernek-currency", value); } catch (e) {}
  },
  getCurrency: function () {
    try { return localStorage.getItem("dernek-currency") || "TRY"; } catch (e) { return "TRY"; }
  },
  getPreferences: function () {
    let fontScale = "16";
    try { fontScale = localStorage.getItem("dernek-font-px") || "16"; } catch (e) {}
    return { fontScale, dark: document.documentElement.classList.contains("ui-dark"), currency: window.dernekUi.getCurrency() };
  },
  downloadDocument: async function (filename, mime, stream) {
    const url = URL.createObjectURL(new Blob([await stream.arrayBuffer()], { type: mime }));
    const link = document.createElement("a");
    link.href = url; link.download = filename;
    document.body.appendChild(link); link.click(); link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
  downloadCsv: function (filename, csv) {
    const blob = new Blob(["\uFEFF", csv], { type: "text/csv;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
  init: function () {
    try {
      var px = localStorage.getItem("dernek-font-px");
      if (px) document.documentElement.style.fontSize = px + "px";
      if (localStorage.getItem("dernek-dark") === "1") document.documentElement.classList.add("ui-dark");
    } catch (e) {}
  }
};
window.dernekUi.init();

// The menu is client-side UI state, independent of the Blazor circuit.
// Desktop defaults to open; mobile defaults to closed and uses an overlay.
(function () {
  const root = document.documentElement;
  const mobile = window.matchMedia("(max-width: 62rem)");
  const mobileOpen = "ui-menu-mobile-open";
  const desktopClosed = "ui-menu-desktop-closed";

  function isOpen() {
    return mobile.matches ? root.classList.contains(mobileOpen) : !root.classList.contains(desktopClosed);
  }
  function sync() {
    document.querySelectorAll("[data-menu-toggle]").forEach(button => {
      const expanded = String(isOpen());
      if (button.getAttribute("aria-expanded") !== expanded) button.setAttribute("aria-expanded", expanded);
    });
  }
  function close(restoreFocus = false) {
    if (mobile.matches) root.classList.remove(mobileOpen);
    else root.classList.add(desktopClosed);
    sync();
    if (restoreFocus) document.querySelector("[data-menu-toggle]")?.focus();
  }
  function toggle() {
    root.classList.toggle(mobile.matches ? mobileOpen : desktopClosed);
    sync();
  }
  document.addEventListener("click", event => {
    if (!(event.target instanceof Element)) return;
    if (event.target.closest("[data-menu-toggle]")) {
      toggle();
    } else if (event.target.closest("[data-menu-close]")) {
      close(true);
    } else if (mobile.matches && event.target.closest(".ui-nav a, .ui-tabbar a")) {
      close();
    }
  });
  document.addEventListener("keydown", event => {
    if (event.key === "Escape" && mobile.matches && isOpen()) close(true);
  });
  mobile.addEventListener("change", () => {
    root.classList.remove(mobileOpen);
    sync();
  });
  window.addEventListener("popstate", () => {
    root.classList.remove(mobileOpen);
    sync();
  });
  // New portal markup can be rendered by enhanced or interactive navigation.
  new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });
  sync();
})();
