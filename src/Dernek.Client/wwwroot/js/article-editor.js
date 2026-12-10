// Shared local article editor. The business layer sanitizes all persisted HTML.
(() => {
  const marker = "<!--dernekotomasyonu-article-v1-->", maxText = 10000, maxStored = 32000;
  const states = new WeakMap();
  const tags = new Set("P DIV BR H1 H2 H3 STRONG B EM I U S STRIKE DEL UL OL LI BLOCKQUOTE PRE CODE A HR TABLE THEAD TBODY TR TH TD SPAN".split(" "));
  const forbidden = new Set("SCRIPT STYLE IFRAME OBJECT EMBED SVG MATH TEMPLATE IMG VIDEO AUDIO LINK META FORM".split(" "));
  function webUrl(raw) {
    const value = raw.trim();
    if (!value) return "";
    try {
      const url = new URL(value.includes("://") ? value : "https://" + value);
      return ["https:", "http:"].includes(url.protocol) && url.hostname && !url.username && !url.password ? url.href : "";
    } catch { return ""; }
  }
  function clean(html) {
    const source = document.createElement("template"); source.innerHTML = html;
    const result = document.createElement("div");
    function copy(node, target) {
      if (node.nodeType === Node.TEXT_NODE) { target.appendChild(document.createTextNode(node.textContent)); return; }
      if (node.nodeType !== Node.ELEMENT_NODE || forbidden.has(node.tagName)) return;
      if (!tags.has(node.tagName)) { node.childNodes.forEach(child => copy(child, target)); return; }
      const el = document.createElement(node.tagName.toLowerCase());
      if (node.tagName === "A") {
        const href = node.getAttribute("href");
        if (href && /^https?:\/\//i.test(href)) { const url = webUrl(href); if (url) el.setAttribute("href", url); }
      }
      if (node.tagName === "TD" || node.tagName === "TH")
        for (const attr of ["colspan","rowspan"]) {
          const n = Number(node.getAttribute(attr));
          if (Number.isInteger(n) && n > 1 && n <= 20) el.setAttribute(attr, String(n));
        }
      node.childNodes.forEach(child => copy(child, el)); target.appendChild(el);
    }
    source.content.childNodes.forEach(node => copy(node, result)); return result.innerHTML;
  }
  function init(root, value, html, disabled) {
    const q = s => root.querySelector(s), content = q("[data-article-content]"), hidden = q("[data-article-value]");
    const panel = q("[data-link-panel]"), urlField = q("[data-link-url]"), error = q("[data-link-error]");
    const count = q("[data-article-count]"), status = q("[data-article-status]"), toolbar = q(".article-toolbar"), block = q("[data-block]");
    const menu = q("[data-block-menu]"), options = [...menu.querySelectorAll("[data-block-option]")];
    let blockValue = "p";
    function setBlock(value) {
      const selected = options.find(o => o.dataset.blockOption === value) || options[0];
      blockValue = selected.dataset.blockOption;
      q("[data-block-label]").textContent = selected.querySelector("span").textContent;
      options.forEach(o => o.setAttribute("aria-selected", String(o === selected)));
    }
    function closeMenu() {
      if (menu.matches(":popover-open")) menu.hidePopover();
    }
    const controller = new AbortController(), opts = { signal: controller.signal };
    const state = { controller, value, disabled, preview: false, range: null };
    states.set(root, state); content.innerHTML = clean(html);
    state.lastMarkup = content.innerHTML;
    const inside = range => range && content.contains(range.commonAncestorContainer);
    function remember() {
      const s = window.getSelection();
      if (s && s.rangeCount && inside(s.getRangeAt(0))) state.range = s.getRangeAt(0).cloneRange();
    }
    function restore() {
      content.focus(); const s = window.getSelection();
      if (s && inside(state.range)) { s.removeAllRanges(); s.addRange(state.range); }
    }
    function update() {
      const n = content.textContent.length, tooLong = n > maxText || state.value.length > maxStored;
      count.textContent = n.toLocaleString("tr-TR") + " / " + maxText.toLocaleString("tr-TR") + " karakter";
      count.classList.toggle("article-limit", tooLong);
      content.classList.toggle("article-empty", !content.textContent.trim() && !content.querySelector("table"));
      status.textContent = tooLong ? "Metin sınırı aşıldı" : (content.innerText.trim() ? content.innerText.trim().split(/\s+/u).length : 0).toLocaleString("tr-TR") + " kelime";
      content.contentEditable = !state.preview && !state.disabled ? "true" : "false";
      toolbar.hidden = state.preview;
      if (state.preview || state.disabled) closeMenu();
      root.querySelectorAll("[data-command], [data-block]").forEach(control => {
        if (control.dataset.command === "preview") {
          control.setAttribute("aria-pressed", String(state.preview));
          q("[data-preview-label]").textContent = state.preview ? "Düzenle" : "Önizle";
        } else {
          control.disabled = state.disabled || state.preview;
          if (["undo","redo"].includes(control.dataset.command)) {
            try { control.disabled ||= !document.queryCommandEnabled(control.dataset.command); } catch {}
          }
        }
        if (["bold","italic","underline","strikeThrough","insertOrderedList","insertUnorderedList"].includes(control.dataset.command)) {
          try { control.setAttribute("aria-pressed", String(document.queryCommandState(control.dataset.command))); } catch {}
        }
      });
      if (inside(state.range)) {
        try { const type = String(document.queryCommandValue("formatBlock") || "p").toLowerCase(); setBlock(type.replace(/[<>]/g, "")); } catch {}
      }
    }
    function emit() {
      remember();
      const markup = clean(content.innerHTML), text = content.textContent;
      const encoded = text.trim() ? marker + markup : "";
      if (text.length > maxText || encoded.length > maxStored) {
        content.innerHTML = state.lastMarkup;
        state.range = null;
        update();
        status.textContent = "Metin sınırı aşıldı; son değişiklik eklenmedi.";
        count.classList.add("article-limit");
        return;
      }
      state.lastMarkup = markup;
      state.value = encoded; hidden.value = encoded;
      hidden.dispatchEvent(new Event("input", { bubbles: true }));
      update();
    }
    function command(name, arg = null) {
      if (state.disabled || state.preview) return;
      restore();
      try { document.execCommand("styleWithCSS", false, false); } catch {}
      document.execCommand(name, false, arg); emit();
    }
    root.addEventListener("mousedown", event => {
      if (event.target.closest("[data-command]")) { remember(); event.preventDefault(); }
    }, opts);
    root.addEventListener("click", event => {
      const button = event.target.closest("[data-command]");
      if (!button || !root.contains(button)) return;
      const name = button.dataset.command;
      if (name === "preview") { state.preview = !state.preview; panel.hidden = true; update(); }
      else if (name === "quote") command("formatBlock", blockValue === "blockquote" ? "p" : "blockquote");
      else if (name === "link") { remember(); panel.hidden = false; error.textContent = ""; urlField.value = ""; urlField.focus(); }
      else if (name === "table") command("insertHTML", "<table><tbody><tr><th>Başlık 1</th><th>Başlık 2</th></tr><tr><td>&nbsp;</td><td>&nbsp;</td></tr></tbody></table><p><br></p>");
      else command(name);
    }, opts);
    block.addEventListener("pointerdown", remember, opts);
    block.addEventListener("click", () => {
      if (state.disabled || state.preview) return;
      if (menu.matches(":popover-open")) { closeMenu(); return; }
      remember();
      const rect = block.getBoundingClientRect(), width = Math.min(248, innerWidth - 16);
      const height = Math.min(options.length * 44 + 18, 320, innerHeight - 16);
      menu.style.left = Math.max(8, Math.min(rect.left, innerWidth - width - 8)) + "px";
      menu.style.top = Math.max(8, Math.min(rect.bottom + 8 <= innerHeight - height ? rect.bottom + 8 : rect.top - height - 8, innerHeight - height - 8)) + "px";
      menu.showPopover();
      options.find(o => o.dataset.blockOption === blockValue)?.focus({ preventScroll: true });
    }, opts);
    menu.addEventListener("toggle", () => block.setAttribute("aria-expanded", String(menu.matches(":popover-open"))), opts);
    menu.addEventListener("click", event => {
      const option = event.target.closest("[data-block-option]");
      if (!option || state.disabled || state.preview) return;
      const value = option.dataset.blockOption;
      closeMenu(); command("formatBlock", value); setBlock(value);
    }, opts);
    menu.addEventListener("keydown", event => {
      const index = options.indexOf(document.activeElement);
      if (!["ArrowDown","ArrowUp","Home","End","Escape"].includes(event.key)) return;
      event.preventDefault();
      if (event.key === "Escape") { closeMenu(); block.focus({ preventScroll: true }); return; }
      const next = event.key === "Home" ? 0 : event.key === "End" ? options.length - 1 : (index + (event.key === "ArrowDown" ? 1 : -1) + options.length) % options.length;
      options[next].focus({ preventScroll: true });
    }, opts);
    window.addEventListener("resize", closeMenu, opts);
    q("[data-link-cancel]").addEventListener("click", () => { panel.hidden = true; restore(); }, opts);
    q("[data-link-apply]").addEventListener("click", () => {
      const url = webUrl(urlField.value);
      if (!url) { error.textContent = "Geçerli bir web adresi giriniz."; return; }
      panel.hidden = true; restore();
      if (window.getSelection()?.isCollapsed) {
        const a = document.createElement("a"); a.href = url; a.textContent = url; command("insertHTML", a.outerHTML);
      } else command("createLink", url);
    }, opts);
    urlField.addEventListener("keydown", e => {
      if (e.key === "Enter") { e.preventDefault(); q("[data-link-apply]").click(); }
      else if (e.key === "Escape") { panel.hidden = true; restore(); }
    }, opts);
    content.addEventListener("input", emit, opts);
    content.addEventListener("paste", e => {
      e.preventDefault(); if (state.disabled || state.preview) return;
      const html = e.clipboardData?.getData("text/html");
      if (html) command("insertHTML", clean(html));
      else command("insertText", e.clipboardData?.getData("text/plain") || "");
    }, opts);
    content.addEventListener("drop", e => e.preventDefault(), opts);
    document.addEventListener("selectionchange", () => { remember(); if (document.activeElement === content) update(); }, opts);
    state.update = (nextValue, nextHtml, nextDisabled) => {
      state.disabled = nextDisabled;
      if (nextValue !== state.value) { state.value = nextValue; content.innerHTML = clean(nextHtml); state.lastMarkup = content.innerHTML; state.range = null; }
      update();
    };
    update(); return state;
  }
  window.dernekArticle = {
    sync(root, value, html, disabled) {
      if (!root) return;
      const state = states.get(root);
      if (state) state.update(value, html, disabled); else init(root, value, html, disabled);
    },
    dispose(root) {
      const state = states.get(root);
      if (state) { const menu = root.querySelector("[data-block-menu]"); if (menu?.matches(":popover-open")) menu.hidePopover(); state.controller.abort(); states.delete(root); }
    }
  };
})();
