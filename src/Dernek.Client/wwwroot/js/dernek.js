// Ayarlar: yazi boyutu (en az 16px, sample sarti) ve tema (localStorage + html class)
window.dernekUi = {
  setFontScale: function (px) {
    document.documentElement.style.fontSize = px + "px";
    try { localStorage.setItem("dernek-font-px", String(px)); } catch (e) {}
  },
  setDark: function (dark) {
    const root = document.documentElement;
    root.classList.add("ui-theme-changing");
    root.classList.toggle("ui-dark", !!dark);
    requestAnimationFrame(() => requestAnimationFrame(() => root.classList.remove("ui-theme-changing")));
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
    const root = document.documentElement;
    return { fontScale, dark: root.classList.contains("ui-dark"), currency: window.dernekUi.getCurrency(),
             accent: getComputedStyle(root).getPropertyValue("--ui-accent").trim(), background: root.dataset.uiBackground };
  },
  setBackground: function (value) {
    if (value !== "white" && value !== "gray") return;
    document.documentElement.dataset.uiBackground = value;
    try { localStorage.setItem("dernek-background", value); } catch {}
  },
  getWorkspaceTabs: function (key) {
    try {
      const tabs = JSON.parse(sessionStorage.getItem("dernek-workspace:" + key));
      if (Array.isArray(tabs)) return tabs.filter(tab => typeof tab === "string");
    } catch {}
    return [];
  },
  setWorkspaceTabs: function (key, tabs) {
    try { sessionStorage.setItem("dernek-workspace:" + key, JSON.stringify(tabs)); } catch {}
  },
  applyAccent: function (value) {
    if (typeof value !== "string" || !/^#[0-9a-f]{6}$/i.test(value)) return false;
    const [r, g, b] = value.slice(1).match(/../g).map(channel => {
      const srgb = parseInt(channel, 16) / 255;
      return srgb <= 0.04045 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4;
    });
    const luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
    const root = document.documentElement;
    root.style.setProperty("--ui-accent", value);
    const sidebarBase = {
      "#2ABDFF": "#075985", "#FF37C7": "#a60078", "#00C3A0": "#006b58",
      "#FF4D00": "#ae3400", "#8251FB": "#6636d3", "#F50DB4": "#ac097e"
    }[value.toUpperCase()];
    root.style.setProperty("--ui-user-accent-text", sidebarBase || "color-mix(in srgb, var(--ui-accent) 38%, #131313)");
    root.style.setProperty("--ui-sidebar-light-ink", sidebarBase
      ? `color-mix(in srgb, ${sidebarBase} 88%, black)`
      : "color-mix(in srgb, var(--ui-accent) 32%, #131313)");
    root.style.setProperty("--ui-user-light-accent", luminance > 0.65 ? "var(--ui-text)" : "var(--ui-accent)");
    root.style.setProperty("--ui-user-dark-accent", luminance < 0.045 ? "var(--ui-text)" : "var(--ui-accent)");
    const darkLabel = !sidebarBase && luminance > 0.183;
    root.style.setProperty("--ui-user-action-ink", darkLabel ? "#131313" : "#fff");
    root.style.setProperty("--ui-user-action-shadow", darkLabel ? "none" : "");
    return true;
  },
  setAccent: function (value) {
    if (!window.dernekUi.applyAccent(value)) return;
    const root = document.documentElement;
    root.classList.add("ui-theme-changing");
    requestAnimationFrame(() => requestAnimationFrame(() => root.classList.remove("ui-theme-changing")));
    try { localStorage.setItem("dernek-accent", value); } catch (e) {}
  },
  createDocumentUrl: async function (mime, stream) {
    return URL.createObjectURL(new Blob([await stream.arrayBuffer()], { type: mime }));
  },
  revokeDocumentUrl: function (url) {
    URL.revokeObjectURL(url);
  },
  printPage: async function (source, title) {
    if (!source) throw new Error("Print content unavailable");
    const frame = document.createElement("iframe");
    frame.title = title;
    frame.setAttribute("aria-hidden", "true");
    frame.style.cssText = "position:fixed;width:0;height:0;inset:0;border:0";
    document.body.appendChild(frame);
    try {
      const paper = frame.contentDocument;
      paper.documentElement.lang = document.documentElement.lang || "tr";
      paper.title = title;
      const stylesheet = document.getElementById("dernek-print-styles");
      if (stylesheet) {
        const link = paper.createElement("link");
        link.rel = "stylesheet";
        link.href = stylesheet.href;
        const ready = new Promise((resolve, reject) => {
          link.onload = resolve;
          link.onerror = reject;
        });
        paper.head.appendChild(link);
        await ready;
      }
      paper.body.appendChild(paper.importNode(source, true));
      await Promise.all([...paper.images].map(image => image.decode().catch(() => {})));
      const printWindow = frame.contentWindow;
      printWindow.addEventListener("afterprint", () => frame.remove(), { once: true });
      printWindow.focus();
      printWindow.print();
      setTimeout(() => frame.remove(), 60000);
    } catch (error) {
      frame.remove();
      throw error;
    }
  },
  printEvidence: async function (source, title) {
    const pdf = source?.querySelector(".document-preview iframe");
    if (pdf?.contentWindow) {
      pdf.contentWindow.focus();
      pdf.contentWindow.print();
      return;
    }
    const image = source?.querySelector(".document-preview img");
    if (!image) throw new Error("Evidence preview unavailable");
    await window.dernekUi.printPage(image, title);
  },
  downloadDocument: async function (filename, mime, stream) {
    const url = await window.dernekUi.createDocumentUrl(mime, stream);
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
  trapTabKey: function (container) {
    container.addEventListener("keydown", event => {
      if (event.key !== "Tab") return;
      const focusable = [...container.querySelectorAll(
        "a[href], button, input, select, textarea, summary, [tabindex]"
      )].filter(element => !element.matches(":disabled") &&
        element.tabIndex >= 0 && element.getClientRects().length > 0);
      if (!focusable.length) return;
      if (event.shiftKey && document.activeElement === focusable[0]) {
        event.preventDefault();
        focusable.at(-1).focus();
      } else if (!event.shiftKey && document.activeElement === focusable.at(-1)) {
        event.preventDefault();
        focusable[0].focus();
      }
    });
  },
  init: function () {
    try {
      var px = localStorage.getItem("dernek-font-px");
      if (px) document.documentElement.style.fontSize = px + "px";
      if (localStorage.getItem("dernek-dark") === "1") document.documentElement.classList.add("ui-dark");
      if (localStorage.getItem("dernek-background") === "gray") document.documentElement.dataset.uiBackground = "gray";
      const accent = localStorage.getItem("dernek-accent");
      window.dernekUi.applyAccent(accent);
    } catch (e) {}
  }
};
window.dernekUi.init();

// Dokunma tarayıcıları :active durumunu dokunma bitene kadar geciktirebilir.
let pressedTouchInput = null;
document.addEventListener("pointerdown", event => {
  if (event.pointerType !== "touch" || !event.isPrimary) return;
  const input = event.target.closest?.('input:not([type=checkbox], [type=radio], [type=file], [type=color]), select, textarea');
  if (!input || input.matches(":disabled, [readonly]")) return;
  pressedTouchInput = input;
  input.dataset.uiTouchPress = "";
}, { passive: true });
const releaseTouchInput = () => {
  if (pressedTouchInput) delete pressedTouchInput.dataset.uiTouchPress;
  pressedTouchInput = null;
};
for (const name of ["pointerup", "pointercancel", "lostpointercapture"]) {
  document.addEventListener(name, event => {
    if (event.isPrimary && event.pointerType === "touch") releaseTouchInput();
  }, { passive: true });
}
window.addEventListener("blur", releaseTouchInput);

document.addEventListener("click", event => {
  if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  const link = event.target.closest?.("a[data-portal-route]");
  if (!link || link.href === location.href) return;
  const path = link.pathname;
  if ((location.pathname === "/association" || location.pathname.startsWith("/association/")) &&
      (path === "/association" || path.startsWith("/association/"))) return;
  // Farklı portal oturumlarından geçiş tam sayfa isteğiyle yapılır.
  event.preventDefault();
  location.assign(link.href);
}, { capture: true });

document.addEventListener("click", event => {
  const account = document.querySelector(".ui-drawer-account[open]");
  if (account && !account.contains(event.target)) account.open = false;
});
document.addEventListener("keydown", event => {
  if (event.key !== "Escape") return;
  const account = event.target.closest?.(".ui-drawer-account[open]");
  if (!account) return;
  account.open = false;
  account.querySelector("summary")?.focus();
});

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
    } else if (mobile.matches && event.target.closest(".ui-drawer a[data-portal-route], .ui-tabbar a")) {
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
