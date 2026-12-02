"use strict";
(function () {
  const SPACING_MS = 220;
  const LOAD_GRACE_MS = 1200;
  const TOAST_LIFE_MS = 2600;
  const TOAST_FADE_MS = 200;
  const MAX_TOASTS = 3;

  const releases = window.RELEASES || null;
  const SEQ = [
    "> detecting platform...",
    () => "> platform: " + window.VNP.platform + " · " + window.VNP.arch,
    "> matching asset..."
  ];

  let consoleLog = null;
  let seqIndex = 0;
  let readyName = null;
  let readyDrawn = false;
  let eventSeen = false;
  let reducedMotion = false;
  try { reducedMotion = typeof window.matchMedia === "function" && window.matchMedia("(prefers-reduced-motion: reduce)").matches; } catch (err) {}

  const detectedPlatform = detectPlatform();
  window.VNP = { platform: detectedPlatform, arch: detectArch(detectedPlatform) };
  window.APP = { toast: toast };

  init();

  function init() {
    const yearEl = document.getElementById("year");
    if (yearEl) yearEl.textContent = String(new Date().getFullYear());
    consoleLog = document.getElementById("console-log");
    if (consoleLog && consoleLog.children.length === 0) appendLine(staticTitle(), false);
    document.addEventListener("click", onClick);
    document.addEventListener("releases:loaded", onLoaded);
    document.addEventListener("releases:failed", onFailed);
    if (releases && releases.latest != null) {
      resolveReady(releases.latest);
    } else if (releases && typeof releases.load === "function") {
      setTimeout(ensureLoad, LOAD_GRACE_MS);
    }
    if (consoleLog) step();
  }

  function ensureLoad() {
    if (!releases || eventSeen || releases.latest != null || typeof releases.load !== "function") return;
    try { releases.load(); } catch (err) {}
  }

  function onLoaded() {
    eventSeen = true;
    resolveReady(releases && releases.latest ? releases.latest : null);
  }

  function onFailed() {
    eventSeen = true;
    resolveReady(releases && releases.FALLBACK ? releases.FALLBACK : null);
  }

  function staticTitle() {
    let title = "v2rayNPlus download console";
    try { const t = window.I18N && typeof window.I18N.t === "function" ? window.I18N.t("console.title") : null; if (t) title = t; } catch (err) {}
    return "> " + title;
  }

  function step() {
    if (seqIndex >= SEQ.length) return;
    const item = SEQ[seqIndex];
    appendLine(typeof item === "function" ? item() : item, false);
    seqIndex += 1;
    if (seqIndex < SEQ.length) {
      setTimeout(step, reducedMotion ? 0 : SPACING_MS);
    } else {
      drawReady();
    }
  }

  function drawReady() {
    if (readyDrawn || readyName === null || !consoleLog) return;
    readyDrawn = true;
    appendLine("> ready: " + readyName, true);
  }

  function resolveReady(rel) {
    if (readyName !== null || readyDrawn) return;
    const rec = pickRecommended(rel);
    if (!rec || !rec.name) return;
    readyName = rec.name;
    if (seqIndex >= SEQ.length) drawReady();
  }

  function pickRecommended(rel) {
    if (!releases || typeof releases.categorize !== "function" || !rel || !Array.isArray(rel.assets) || rel.assets.length === 0) return null;
    let rec = null;
    try {
      const groups = releases.categorize(rel.assets);
      rec = typeof window.VNP.recommend === "function" ? window.VNP.recommend(groups) : recommendFrom(groups);
    } catch (err) { rec = null; }
    return rec || rel.assets[0] || null;
  }

  function recommendFrom(groups) {
    const g = groups || {};
    const pick = (list, test) => (Array.isArray(list) && list.length > 0 ? list.find(test) || list[0] : null);
    const arch = window.VNP.arch;
    if (window.VNP.platform === "macos") {
      return pick(g.macos, (a) => a && a.name.endsWith(arch === "arm64" ? "macos-arm64.zip" : "macos-64.zip"));
    }
    if (window.VNP.platform === "linux") {
      return pick(g.linux, (a) => a && a.name.endsWith("linux-64.zip"));
    }
    return pick(g.windows, (a) => a && a.name.endsWith(arch === "arm64" ? "windows-arm64.zip" : arch === "x86" ? "windows-86.zip" : "windows-64.zip"));
  }

  function appendLine(text, accent) {
    if (!consoleLog) return;
    const line = document.createElement("div");
    if (accent) line.className = "console-line--accent";
    line.textContent = text;
    consoleLog.appendChild(line);
  }

  function toast(msg) {
    const root = document.getElementById("toast-root");
    if (!root) return;
    while (root.children.length >= MAX_TOASTS) root.removeChild(root.children[0]);
    const el = document.createElement("div");
    el.className = "toast";
    el.textContent = String(msg == null ? "" : msg);
    root.appendChild(el);
    setTimeout(() => {
      el.classList.add("toast--out");
      setTimeout(() => {
        if (el.parentNode) el.parentNode.removeChild(el);
      }, TOAST_FADE_MS);
    }, TOAST_LIFE_MS - TOAST_FADE_MS);
  }

  function onClick(event) {
    let btn = null;
    try { btn = event.target && typeof event.target.closest === "function" ? event.target.closest("[data-copy]") : null; } catch (err) { btn = null; }
    if (!btn) return;
    const text = btn.getAttribute("data-copy");
    if (text === null || text === "") return;
    copyText(text);
  }

  function copyText(text) {
    const done = () => toast(toastText());
    let job = null;
    try {
      if (navigator.clipboard && typeof navigator.clipboard.writeText === "function") {
        job = navigator.clipboard.writeText(text);
      }
    } catch (err) { job = null; }
    if (job && typeof job.then === "function") {
      job.then(done, () => legacyCopy(text, done));
    } else {
      legacyCopy(text, done);
    }
  }

  function legacyCopy(text, done) {
    try {
      const ta = document.createElement("textarea");
      ta.value = text;
      ta.setAttribute("readonly", "readonly");
      ta.style.cssText = "position:fixed;top:-1000px;opacity:0;";
      document.body.appendChild(ta);
      ta.select();
      try { ta.setSelectionRange(0, text.length); document.execCommand("copy"); } catch (err) {}
      if (ta.parentNode) ta.parentNode.removeChild(ta);
      done();
    } catch (err) {}
  }

  function toastText() {
    try {
      const i18n = window.I18N;
      const msg = i18n && typeof i18n.t === "function" ? i18n.t("toast.copied") : null;
      if (msg) return msg;
    } catch (err) {}
    return "Copied";
  }

  function detectPlatform() {
    let ua = "";
    let plat = "";
    try { ua = String(navigator.userAgent || ""); plat = String(navigator.platform || ""); } catch (err) {}
    const iPadLike = /iPad|iPhone|iPod/.test(ua) || (/Mac/i.test(plat) && (navigator.maxTouchPoints || 0) > 1);
    if (iPadLike || /Android|Mobile|Tablet|webOS|BlackBerry|IEMobile|Opera Mini|Windows Phone/i.test(ua)) return "other";
    if (/Win/i.test(plat) || /Windows NT/.test(ua)) return "windows";
    if (/Mac/i.test(plat) || /Mac OS X|Macintosh/.test(ua)) return "macos";
    if (/Linux|X11/.test(plat) || /Linux|X11/.test(ua)) return "linux";
    return "windows";
  }

  function detectArch(platform) {
    let ua = "";
    try { ua = String(navigator.userAgent || ""); } catch (err) {}
    if (/arm64|aarch64|armv[78]/i.test(ua)) return "arm64";
    if (platform === "windows" && (/WOW/.test(ua) || /x86/.test(ua))) return "x86";
    return "x64";
  }
})();
