"use strict";
(function () {
  const REPO_URL = "https://github.com/D3rhami/v2rayNPlus";
  const API_LATEST = "https://api.github.com/repos/D3rhami/v2rayNPlus/releases/latest";
  const API_HISTORY = "https://api.github.com/repos/D3rhami/v2rayNPlus/releases?per_page=5";
  const FALLBACK_BASE = REPO_URL + "/releases/download/0.0.1.02/";
  const FALLBACK_NAMES = [
    "v2rayNPlus-windows-64.zip",
    "v2rayNPlus-windows-arm64.zip",
    "v2rayNPlus-windows-86.zip",
    "v2rayNPlus-windows-64-desktop.zip",
    "v2rayNPlus-windows-64-desktop-aot.zip",
    "v2rayNPlus-windows-arm64-desktop.zip",
    "v2rayNPlus-windows-arm64-desktop-aot.zip",
    "v2rayNPlus-windows-86-desktop.zip",
    "v2rayNPlus-macos-64.zip",
    "v2rayNPlus-macos-arm64.zip",
    "v2rayNPlus-64.dmg",
    "v2rayNPlus-arm64.dmg",
    "v2rayNPlus-linux-64.zip",
    "v2rayNPlus-linux-arm64.zip",
    "v2rayNPlus-linux-64.deb",
    "v2rayNPlus-linux-arm64.deb",
    "v2rayNPlus-linux-rhel-64.rpm",
    "v2rayNPlus-linux-arch-64.pkg.tar.zst",
    "v2rayNPlus-windows-64-WebAPI.zip",
    "v2rayNPlus-windows-64-WebAPI-update.zip",
    "v2rayNPlus-public-key.asc"
  ];
  const GROUP_KEYS = ["windows", "windowsDesktop", "linux", "macos", "webapi"];

  let fellBack = false;

  const RELEASES = {
    load: load,
    latest: null,
    history: [],
    categorize: categorize,
    publicKey: null,
    FALLBACK: {
      tag: "0.0.1.02",
      date: "2026-12-02T17:00:00Z",
      url: REPO_URL + "/releases/latest",
      assets: FALLBACK_NAMES.map((name) => ({ name: name, url: FALLBACK_BASE + name, size: 0, count: 0 }))
    }
  };
  window.RELEASES = RELEASES;

  function dom(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  async function fetchJson(url) {
    const controller = typeof AbortController === "function" ? new AbortController() : null;
    const timer = controller ? setTimeout(() => controller.abort(), 15000) : null;
    try {
      const res = await fetch(url, {
        headers: { Accept: "application/vnd.github+json" },
        signal: controller ? controller.signal : undefined
      });
      if (!res.ok) throw new Error("HTTP " + res.status);
      return await res.json();
    } finally {
      if (timer !== null) clearTimeout(timer);
    }
  }

  function mapAsset(a) {
    a = a || {};
    return {
      name: String(a.name || ""),
      url: String(a.browser_download_url || ""),
      size: Number(a.size) || 0,
      count: Number(a.download_count) || 0
    };
  }

  function mapRelease(r) {
    r = r || {};
    return {
      tag: String(r.tag_name || "").replace(/^v/, ""),
      date: String(r.published_at || ""),
      url: String(r.html_url || ""),
      body: typeof r.body === "string" ? r.body : "",
      assets: Array.isArray(r.assets) ? r.assets.map(mapAsset) : []
    };
  }

  function weight(name) {
    if (name.endsWith(".zip")) return 0;
    if (name.endsWith(".deb") || name.endsWith(".rpm") || name.endsWith(".pkg.tar.zst")) return 1;
    if (name.endsWith(".dmg")) return 2;
    return 3;
  }

  function byWeight(a, b) {
    const delta = weight(a.name) - weight(b.name);
    if (delta !== 0) return delta;
    return a.name < b.name ? -1 : a.name > b.name ? 1 : 0;
  }

  function categorize(assets) {
    const groups = { windows: [], windowsDesktop: [], linux: [], macos: [], webapi: [], publicKey: null };
    if (!Array.isArray(assets)) return groups;
    const sigs = new Set();
    for (const a of assets) {
      if (a && typeof a.name === "string" && a.name.endsWith(".sig")) sigs.add(a.name);
    }
    for (const a of assets) {
      if (!a || typeof a.name !== "string" || !a.name || !a.url) continue;
      const name = a.name;
      if (sigs.has(name)) continue;
      if (sigs.has(name + ".sig")) a.sigUrl = a.url + ".sig";
      if (name === "v2rayNPlus-public-key.asc") groups.publicKey = a;
      else if (name.includes("-desktop")) groups.windowsDesktop.push(a);
      else if (name.includes("WebAPI") || name === "WebAPI-update.json") groups.webapi.push(a);
      else if (name.startsWith("v2rayNPlus-windows")) groups.windows.push(a);
      else if (name.includes("-linux-") || ((name.endsWith(".deb") || name.endsWith(".rpm") || name.endsWith(".pkg.tar.zst")) && name.toLowerCase().includes("linux"))) groups.linux.push(a);
      else if (name.includes("-macos-") || name.endsWith(".dmg")) groups.macos.push(a);
    }
    for (const key of GROUP_KEYS) groups[key].sort(byWeight);
    return groups;
  }

  function humanBytes(bytes) {
    const n = Number(bytes);
    if (!n || !isFinite(n) || n <= 0) return "";
    const units = ["B", "KB", "MB", "GB"];
    let value = n;
    let unit = 0;
    while (value >= 1024 && unit < units.length - 1) {
      value /= 1024;
      unit += 1;
    }
    return (unit === 0 ? String(Math.round(value)) : value.toFixed(1)) + " " + units[unit];
  }

  function headingToGroup(text) {
    const t = String(text || "").trim().toLowerCase();
    if (!t) return null;
    if (t.includes("desktop")) return "windowsDesktop";
    if (t.includes("webapi")) return "webapi";
    if (t.includes("linux")) return "linux";
    if (t.includes("mac")) return "macos";
    if (t.includes("windows")) return "windows";
    return null;
  }

  function shortName(name) {
    let s = String(name || "");
    if (s.startsWith("v2rayNPlus-")) s = s.slice(11);
    const dot = s.indexOf(".");
    if (dot > 0) s = s.slice(0, dot);
    return s;
  }

  function recommend(groups) {
    const g = groups || {};
    const vnp = window.VNP || {};
    const arch = vnp.arch;
    const pick = (list, test) => {
      if (!Array.isArray(list) || list.length === 0) return null;
      return list.find(test) || list[0];
    };
    if (vnp.platform === "macos") {
      return pick(g.macos, (a) => (arch === "arm64" ? a.name.endsWith("macos-arm64.zip") : a.name.endsWith("macos-64.zip")));
    }
    if (vnp.platform === "linux") {
      return pick(g.linux, (a) => a.name.endsWith("linux-64.zip"));
    }
    return pick(g.windows, (a) => (arch === "arm64" ? a.name.endsWith("windows-arm64.zip") : arch === "x86" ? a.name.endsWith("windows-86.zip") : a.name.endsWith("windows-64.zip")));
  }

  function ensureVNP() {
    if (!window.VNP || typeof window.VNP !== "object") {
      let platform = "other";
      let arch = "x64";
      try {
        const ua = String(navigator.userAgent || "");
        if (/Win/i.test(ua)) platform = "windows";
        else if (/Mac/i.test(ua) && !/iPhone|iPad/i.test(ua)) platform = "macos";
        else if (/Linux|X11/i.test(ua) && !/Android/i.test(ua)) platform = "linux";
        if (/arm64|aarch64/i.test(ua)) arch = "arm64";
      } catch (err) {}
      window.VNP = { platform: platform, arch: arch };
    }
    if (typeof window.VNP.recommend !== "function") window.VNP.recommend = recommend;
  }

  function buildRow(asset) {
    const row = dom("div", "asset-row");
    const link = dom("a", "asset-name", asset.name);
    link.href = asset.url;
    link.target = "_blank";
    link.rel = "noopener";
    row.appendChild(link);
    row.appendChild(dom("span", "asset-size", humanBytes(asset.size)));
    if (asset.sigUrl) {
      const sig = dom("a", "asset-sig sig", ".sig");
      sig.href = asset.sigUrl;
      sig.title = ".sig";
      sig.target = "_blank";
      sig.rel = "noopener";
      row.appendChild(sig);
    }
    return row;
  }

  function setRecommended(groups) {
    const holder = document.getElementById("dl-recommended");
    if (!holder) return;
    const anchor = (holder.tagName || "").toUpperCase() === "A" ? holder : holder.querySelector("a.btn--primary") || holder.querySelector("a");
    if (!anchor) return;
    ensureVNP();
    const rec = window.VNP.recommend(groups) || (RELEASES.latest && RELEASES.latest.assets[0]) || null;
    if (!rec) return;
    anchor.href = rec.url;
    const short = shortName(rec.name);
    let label = "Download " + short;
    if (window.I18N && typeof window.I18N.t === "function") {
      const translated = window.I18N.t("hero.cta.download");
      if (translated) label = translated + " · " + short;
    }
    anchor.textContent = label;
  }

  function renderBody(target, text) {
    let list = null;
    for (const raw of String(text || "").split(/\r?\n/)) {
      const line = raw.trim();
      if (!line) {
        list = null;
        continue;
      }
      const bullet = line.match(/^[-*+]\s+(.+)$/);
      if (bullet) {
        if (!list) list = target.appendChild(dom("ul"));
        list.appendChild(dom("li", null, bullet[1]));
      } else {
        list = null;
        target.appendChild(dom("p", null, line));
      }
    }
  }

  function buildRelease(item) {
    const article = dom("article", "release");
    const head = dom("div", "release-head");
    head.appendChild(dom("span", "release-tag", "v" + item.tag));
    head.appendChild(dom("span", "release-date", item.date ? String(item.date).slice(0, 10) : ""));
    const total = Array.isArray(item.assets) ? item.assets.reduce((sum, a) => sum + (a.count || 0), 0) : 0;
    if (total > 0) head.appendChild(dom("span", "release-count", "· " + total + " downloads"));
    article.appendChild(head);
    const body = dom("div", "release-body");
    const text = typeof item.body === "string" ? item.body.trim() : "";
    if (text.length >= 8) {
      renderBody(body, text);
    } else {
      body.appendChild(dom("p", null, (Array.isArray(item.assets) ? item.assets.length : 0) + " files"));
    }
    article.appendChild(body);
    if (item.url) {
      const more = dom("a", "release-more", "more");
      more.href = item.url;
      more.target = "_blank";
      more.rel = "noopener";
      article.appendChild(more);
    }
    return article;
  }

  async function populate() {
    const latest = RELEASES.latest;
    if (!latest) return;
    const groups = categorize(latest.assets);
    RELEASES.publicKey = groups.publicKey;
    const badge = document.getElementById("badge-version");
    if (badge) badge.textContent = "v" + latest.tag;
    const cards = document.querySelectorAll(".platform");
    for (const card of cards) {
      const h3 = card.querySelector("h3");
      const key = h3 ? headingToGroup(h3.textContent) : null;
      const rows = card.querySelector(".asset-rows");
      if (!key || !rows) continue;
      rows.textContent = "";
      for (const asset of groups[key]) rows.appendChild(buildRow(asset));
      if (key === "windows") {
        const total = groups.windows.reduce((sum, a) => sum + (a.count || 0), 0);
        if (total > 0) {
          const count = dom("span", "asset-count asset-count--dim", " · " + total + " downloads");
          count.style.color = "var(--dim)";
          rows.appendChild(count);
        }
      }
    }
    setRecommended(groups);
    const root = document.getElementById("releases-root");
    if (root) {
      root.textContent = "";
      if (!fellBack) {
        for (const item of RELEASES.history.slice(0, 5)) root.appendChild(buildRelease(item));
      }
    }
    if (fellBack) {
      const empty = document.querySelector(".changelog-empty");
      if (empty) empty.hidden = false;
    }
  }

  async function load() {
    fellBack = false;
    try {
      const pair = await Promise.all([fetchJson(API_LATEST), fetchJson(API_HISTORY)]);
      const latestRaw = pair[0];
      if (!latestRaw || typeof latestRaw !== "object" || !latestRaw.tag_name || !Array.isArray(latestRaw.assets)) throw new Error("unexpected release payload");
      RELEASES.latest = mapRelease(latestRaw);
      RELEASES.history = (Array.isArray(pair[1]) ? pair[1] : []).slice(0, 5).map(mapRelease);
      await populate().catch(() => {});
      emit("releases:loaded");
    } catch (err) {
      fellBack = true;
      RELEASES.latest = RELEASES.FALLBACK;
      RELEASES.history = [];
      await populate().catch(() => {});
      emit("releases:failed");
    }
  }

  function emit(type) {
    try {
      document.dispatchEvent(new CustomEvent(type));
    } catch (err) {}
  }

  ensureVNP();
})();
