"use strict";
(function () {
  const STORAGE_KEY = "vnp-lang";
  const DICTS = {
    en: {
      "nav.download": "Download",
      "nav.verify": "Verify",
      "nav.features": "Features",
      "nav.changelog": "Changelog",
      "nav.github": "GitHub",
      "hero.tagline": "A fast, dark GUI client for Xray, sing-box, mihomo and Aether on Windows, Linux and macOS — with connection testing that shows you what actually works.",
      "hero.cta.download": "Download",
      "hero.cta.all": "All releases",
      "hero.detected": "We pick the right file for your platform — change it below if you need another.",
      "console.title": "v2rayNPlus download console",
      "platforms.title": "Downloads",
      "platforms.windows.desc": "The WPF client for Windows 10/11. Recommended for most users — the fastest and most complete build.",
      "platforms.windowsDesktop.desc": "The Avalonia desktop client, same engine with a cross-platform UI.",
      "platforms.linux.desc": "Packages for x64, ARM64 and more: zip, deb, rpm and Arch.",
      "platforms.macos.desc": "Intel and Apple Silicon builds.",
      "platforms.webapi.desc": "The headless WebAPI server for automation and remote use.",
      "platforms.size": "size",
      "platforms.download": "Download",
      "verify.title": "Verify your download",
      "verify.step1": "Import the signing key",
      "verify.step2": "Check the file against its signature",
      "verify.fingerprint": "Key fingerprint",
      "verify.key": "Download the public key (.asc)",
      "features.title": "What v2rayNPlus adds",
      "features.bunny": "Bunny Test",
      "features.bunny.desc": "Beyond a ping: real latency, dead-node exits, and YouTube, Netflix, Gemini and ChatGPT checks per config, with evidence.",
      "features.traffic": "Live traffic",
      "features.traffic.desc": "Per-config upload and download rates, live.",
      "features.none": "Release node",
      "features.none.desc": "Clear the selection to stop the core and free the system proxy, without closing the app.",
      "features.routing": "Iran-ready routing",
      "features.routing.desc": "Chocolate4U rules and Iran presets set up by default.",
      "features.fa": "Persian interface",
      "features.fa.desc": "A complete Persian translation, right to left.",
      "features.aether": "Aether core",
      "features.aether.desc": "Xray, sing-box, mihomo and the Aether core with Psiphon and WARP transports.",
      "changelog.title": "Recent releases",
      "changelog.empty": "Could not load the release list from GitHub — everything is still on the releases page.",
      "footer.made": "v2rayNPlus is a community fork.",
      "footer.credits": "Based on v2rayN by 2dust and PattN by patterniha.",
      "footer.license": "GPL-3.0 license.",
      "toast.copied": "Copied to clipboard",
      "lang.toggle": "فارسی"
    },
    fa: {
      "nav.download": "دانلود",
      "nav.verify": "بررسی امضا",
      "nav.features": "امکانات",
      "nav.changelog": "تغییرات",
      "nav.github": "گیت‌هاب",
      "hero.tagline": "یک رابط گرافیکی سریع و تاریک برای Xray، sing-box، mihomo و Aether روی ویندوز، لینوکس و مک — با تست اتصالی که نشان می‌دهد چه چیزی واقعاً کار می‌کند.",
      "hero.cta.download": "دانلود",
      "hero.cta.all": "همهٔ نسخه‌ها",
      "hero.detected": "فایل مناسب سیستم‌عامل شما را انتخاب می‌کنیم — اگر نسخهٔ دیگری لازم دارید، در پایین انتخاب کنید.",
      "console.title": "کنسول دانلود v2rayNPlus",
      "platforms.title": "دانلودها",
      "platforms.windows.desc": "کلاینت WPF برای ویندوز ۱۰ و ۱۱ — انتخاب اول برای بیشتر کاربران: کامل‌ترین و سریع‌ترین نسخه.",
      "platforms.windowsDesktop.desc": "کلاینت دسکتاپ Avalonia با همان موتور و رابط چندسکویی.",
      "platforms.linux.desc": "بسته‌ها برای x64 و ARM64 و معماری‌های دیگر: zip، deb، rpm و Arch.",
      "platforms.macos.desc": "نسخه‌های اینتل و Apple Silicon.",
      "platforms.webapi.desc": "سرور WebAPI بدون رابط گرافیکی برای اتوماسیون و استفادهٔ راه دور.",
      "platforms.size": "حجم",
      "platforms.download": "دانلود",
      "verify.title": "اصالت فایل را بررسی کنید",
      "verify.step1": "کلید امضا را وارد کنید",
      "verify.step2": "فایل را با امضایش بسنجید",
      "verify.fingerprint": "اثر انگشت کلید",
      "verify.key": "دانلود کلید عمومی (.asc)",
      "features.title": "v2rayNPlus چه می‌افزاید",
      "features.bunny": "تست بانی",
      "features.bunny.desc": "فراتر از یک پینگ: تأخیر واقعی، خروج سریع از نود مرده، و بررسی یوتیوب، نتفلیکس، جمینی و ChatGPT برای هر کانفیگ، با نمایش شواهد.",
      "features.traffic": "ترافیک زنده",
      "features.traffic.desc": "نرخ آپلود و دانلود لحظه‌ای برای هر کانفیگ.",
      "features.none": "نود آزادسازی",
      "features.none.desc": "با خالی‌کردن انتخاب، هسته متوقف و پروکسی سیستم آزاد می‌شود — بدون بستن برنامه.",
      "features.routing": "مسیریابی آمادهٔ ایران",
      "features.routing.desc": "قواعد Chocolate4U و پریست‌های ایران به‌صورت پیش‌فرض.",
      "features.fa": "رابط فارسی",
      "features.fa.desc": "ترجمهٔ کامل فارسی، راست‌به‌چپ.",
      "features.aether": "هستهٔ Aether",
      "features.aether.desc": "Xray، sing-box، mihomo و هستهٔ Aether با انتقال‌های Psiphon و WARP.",
      "changelog.title": "نسخه‌های اخیر",
      "changelog.empty": "دریافت فهرست نسخه‌ها از گیت‌هاب ممکن نشد — همه‌چیز در صفحهٔ releases در دسترس است.",
      "footer.made": "v2rayNPlus یک فورک اجتماعی است.",
      "footer.credits": "بر پایهٔ v2rayN از 2dust و PattN از patterniha.",
      "footer.license": "مجوز GPL-3.0.",
      "toast.copied": "در کلیپ‌بورد کپی شد",
      "lang.toggle": "English"
    }
  };
  let currentLang = "en";

  function detect() {
    let stored = null;
    try { stored = localStorage.getItem(STORAGE_KEY); } catch (err) { stored = null; }
    if (stored === "en" || stored === "fa") return stored;
    let navLang = "";
    try { navLang = navigator.language || ""; } catch (err) { navLang = ""; }
    return navLang.toLowerCase().indexOf("fa") === 0 ? "fa" : "en";
  }

  function has(dict, key) {
    return !!(dict && Object.prototype.hasOwnProperty.call(dict, key));
  }

  function t(key) {
    try {
      const lang = currentLang || detect();
      if (has(DICTS, lang) && has(DICTS[lang], key)) return DICTS[lang][key];
      if (has(DICTS.en, key)) return DICTS.en[key];
    } catch (err) {}
    return undefined;
  }

  function apply(lang) {
    try {
      const target = (lang === "en" || lang === "fa") ? lang : detect();
      currentLang = target;
      try { localStorage.setItem(STORAGE_KEY, target); } catch (err) {}
      const root = document.documentElement;
      if (root) {
        root.lang = target;
        root.dir = target === "fa" ? "rtl" : "ltr";
      }
      const dict = has(DICTS, target) ? DICTS[target] : DICTS.en;
      const nodes = document.querySelectorAll("[data-i18n]");
      for (let i = 0; i < nodes.length; i++) {
        const el = nodes[i];
        const key = el.getAttribute("data-i18n");
        if (has(dict, key)) el.textContent = dict[key];
      }
      const toggle = document.getElementById("lang-toggle");
      if (toggle && has(dict, "lang.toggle")) toggle.textContent = dict["lang.toggle"];
      window.dispatchEvent(new CustomEvent("i18n:applied", { detail: { lang: target } }));
    } catch (err) {}
  }

  function current() {
    return currentLang || detect();
  }

  function toggle() {
    apply(current() === "fa" ? "en" : "fa");
  }

  currentLang = detect();
  window.I18N = { DICTS: DICTS, t: t, apply: apply, current: current, toggle: toggle };
  apply(currentLang);
  const toggleButton = document.getElementById("lang-toggle");
  if (toggleButton) toggleButton.addEventListener("click", toggle);
})();
