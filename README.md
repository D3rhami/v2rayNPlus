<img src="v2rayN/v2rayN.Desktop/Assets/v2rayNPlus-logo.png" width="80" alt="v2rayNPlus" align="left" />

# v2rayNPlus

### یک کلاینت گرافیکی برای ویندوز، لینوکس و مک‌او‌اس — A GUI client for Windows, Linux and macOS. Supports [Xray](https://github.com/XTLS/Xray-core), [sing-box](https://github.com/SagerNet/sing-box), [mihomo](https://github.com/MetaCubeX/mihomo) and [Aether](https://github.com/patterniha/Aether)

[![Release](https://img.shields.io/github/v/release/D3rhami/v2rayNPlus?logo=github&label=Release)](https://github.com/D3rhami/v2rayNPlus/releases)
[![Downloads](https://img.shields.io/github/downloads/D3rhami/v2rayNPlus/latest/total?logo=github&label=Downloads)](https://github.com/D3rhami/v2rayNPlus/releases)
[![GPG Signed](https://img.shields.io/badge/GPG-signed-4B32C3?logo=gnuprivacyguard)](#gpg-verification--بررسی-امضای-gpg)

[![Windows](https://img.shields.io/badge/Windows-supported-0078D6?logo=windows)](https://github.com/D3rhami/v2rayNPlus)
[![Linux](https://img.shields.io/badge/Linux-supported-FCC624?logo=linux&logoColor=000)](https://github.com/D3rhami/v2rayNPlus)
[![macOS](https://img.shields.io/badge/macOS-supported-000000?logo=apple)](https://github.com/D3rhami/v2rayNPlus)

<br clear="left" />

---

## Download / دانلود

Download the latest release here / آخرین نسخه را از این‌جا بگیرید:

[https://github.com/D3rhami/v2rayNPlus/releases](https://github.com/D3rhami/v2rayNPlus/releases)

> [!TIP]
> Release files are signed with GPG to verify authenticity and integrity, helping prevent mirror, ISP, or CDN hijacking.
>
> فایل‌های نسخه‌ها با GPG امضا می‌شوند تا اصالت و سلامت فایل قابل بررسی باشد و از دستکاریِ سایت‌های آینه، ISP یا CDN جلوگیری شود.

---

## Documentation / مستندات

Usage guides and configuration details are shared with the upstream project / راهنمای استفاده و تنظیمات، مشترک با پروژهٔ اصلی:

[https://github.com/2dust/v2rayN/wiki](https://github.com/2dust/v2rayN/wiki)

Release files introduction / معرفی فایل‌های انتشار: [Release files introduction](https://github.com/2dust/v2rayN/wiki/Release-files-introduction)

---

## Supported Platforms / پلتفرم‌های پشتیبانی‌شده

| Platform / پلتفرم | x64 | x86 | arm64 | riscv64 | loong64 | ppc64le |
| --- | --- | --- | --- | --- | --- | --- |
| Windows | ✅ | ✅ | ✅ | - | - | - |
| Linux | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| macOS | ✅ | - | ✅ | - | - | - |

---

## What v2rayNPlus adds / امکانات افزودهٔ v2rayNPlus

Fork chain / زنجیرهٔ فورک: [2dust/v2rayN](https://github.com/2dust/v2rayN) → [patterniha/PattN](https://github.com/patterniha/PattN) → **D3rhami/v2rayNPlus**

- **Bunny Test / تست بانی** — beyond a single ping: median latency with a fast dead-node exit, plus YouTube, Netflix, Gemini and ChatGPT reachability probes through each config, with the evidence shown next to every verdict / فراتر از یک پینگ ساده: تأخیر میانه با خروج سریع از نودهای مرده، به‌همراه بررسی دسترسی یوتیوب، نتفلیکس، جمینی و ChatGPT از مسیر هر کانفیگ، با نمایش شواهد کنار هر نتیجه.
- **(none) release node / نود آزادسازی** — clear the selection to stop the core and release the system proxy without closing the app / با خالی‌کردن انتخاب، هسته متوقف و پروکسی سیستم آزاد می‌شود، بدون بستن برنامه.
- **Live traffic columns / ستون‌های ترافیک زنده** — real-time Upload↑ / Download↓ rates per config / نرخ لحظه‌ای آپلود و دانلود برای هر کانفیگ.
- **Iran-ready routing / مسیریابی آماده برای ایران** — [Chocolate4U](https://github.com/Chocolate4U/Iran-v2ray-rules) geo sources and Iran routing presets by default / منابع جئو و پریست‌های مسیریابی ایران به‌صورت پیش‌فرض.
- **Persian UI / رابط فارسی** — full Persian translation alongside the other v2rayN languages / ترجمهٔ کامل فارسی در کنار سایر زبان‌ها.
- Carried over from PattN / به‌ارث‌رسیده از PattN: the Aether core, `cipherSuites` and the unsafe fingerprint option in settings and share links, and support for unencrypted VLESS/TROJAN configs on public addresses.

---

## GPG Verification / بررسی امضای GPG

Import the public key / کلید عمومی را وارد کنید:

```bash
curl -L https://github.com/D3rhami/v2rayNPlus/releases/latest/download/v2rayNPlus-public-key.asc | gpg --import
```

Verify a file / فایل را بررسی کنید:

```bash
gpg --verify v2rayNPlus-windows-64.zip.sig v2rayNPlus-windows-64.zip
```

### Fingerprint / اثر انگشت کلید

```text
73C7 0E96 E49C D14A 7991
F7D1 7FE9 07A8 F842 3682
```

---

## Build / ساخت

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```bash
# Windows (self-contained single exe)
dotnet publish ./v2rayN/v2rayN.csproj -c Release -r win-x64 -p:SelfContained=true -p:EnableWindowsTargeting=true

# Linux / macOS (Avalonia desktop app)
dotnet publish ./v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj -c Release -r linux-x64 -p:SelfContained=true
```

---

## Credits / قدردانی

- [2dust/v2rayN](https://github.com/2dust/v2rayN) — the base project / پروژهٔ پایه
- [patterniha/PattN](https://github.com/patterniha/PattN) — direct upstream (Iran presets, Aether core) / منبع مستقیم

### Support the upstream author / حمایت از نویسندهٔ پروژهٔ اصلی

If the upstream author's work helped you reach a free internet, consider supporting him / اگر کار نویسندهٔ پروژهٔ اصلی به شما اینترنت آزاد رساند، می‌توانید از او حمایت کنید:

- `USDT (BEP20)`: 0x76a768B53Ca77B43086946315f0BDF21156bF424
- `USDT (TRC20)`: TU5gKvKqcXPn8itp1DouBCwcqGHMemBm8o
- `TON (TON)`: UQAc-mZB3y7uxWHKiMmq0ORZEYgycWDWZ4V1k73HsXvTJx-i
- Telegram: @patterniha

## License / مجوز

[GPL-3.0](LICENSE)
