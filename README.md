# v2rayNPlus

[![Release](https://img.shields.io/github/v/release/D3rhami/v2rayNPlus?style=flat-square)](https://github.com/D3rhami/v2rayNPlus/releases)
[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-blue?style=flat-square)](LICENSE)

A [v2rayN](https://github.com/2dust/v2rayN) fork for everyday proxy use on Windows (also runs on Linux and macOS), with faster connectivity testing, a release-mode node, live traffic columns, and Iran-ready routing presets.

Fork chain: [2dust/v2rayN](https://github.com/2dust/v2rayN) → [patterniha/PattN](https://github.com/patterniha/PattN) → **D3rhami/v2rayNPlus**.

## What it adds

- **Bunny Test** — a per-config connectivity test that goes beyond a single ping: it checks reachability (median latency over several attempts, with a fast dead-node exit) and probes YouTube, Netflix, Gemini and ChatGPT availability through each config, with the evidence shown next to every verdict so you can tell "blocked site" from "dead node".
- **(none) release node** — clear your selection to the built-in `(none)` node to stop the core and release the system proxy without closing the app.
- **Live traffic columns** — the server list shows real-time Upload↑ / Download↓ rates per config instead of daily totals.
- **Stacked quick-action buttons** — the most common actions are grouped into stacked buttons on the main window.
- **Dark UI** — a Material Design–based dark interface.
- **Persian UI** — full Persian (Farsi) translation alongside the other v2rayN languages.
- **Iran routing rules** — [Chocolate4U](https://github.com/Chocolate4U/Iran-v2ray-rules) geo sources and Iran routing presets are set up by default on fresh installs.
- **neko-style hotkeys** — keyboard shortcuts for common actions (test, refresh, clipboard, quit, …) following the neko layout.
- Carried over from PattN: the **Aether core** in addition to Xray-core, sing-box and mihomo; `cipherSuites` and the unsafe fingerprint option in settings and share links; and support for connecting to unencrypted VLESS/TROJAN configs on public addresses.

## Download

Grab the latest build from the [Releases](https://github.com/D3rhami/v2rayNPlus/releases) page:

| Asset | Platform |
|---|---|
| `v2rayNPlus-windows-64.zip` / `v2rayNPlus-windows-arm64.zip` | Windows x64 / ARM64 |
| `v2rayNPlus-linux-64.zip` / `v2rayNPlus-linux-arm64.zip` / `v2rayNPlus-linux-riscv64.zip` / `v2rayNPlus-linux-loong64.zip` | Linux |
| `v2rayNPlus-macos-64.zip` / `v2rayNPlus-macos-arm64.zip` | macOS (Intel / Apple Silicon) |

The in-app updater downloads new releases from this repository, so updates work out of the box.

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
# Windows (self-contained single exe)
dotnet publish ./v2rayN/v2rayN.csproj -c Release -r win-x64 -p:SelfContained=true -p:EnableWindowsTargeting=true

# Linux / macOS (Avalonia desktop app)
dotnet publish ./v2rayN/v2rayN.Desktop/v2rayN.Desktop.csproj -c Release -r linux-x64 -p:SelfContained=true
```

Replace `linux-x64` with the runtime identifier you need (`osx-x64`, `osx-arm64`, `linux-arm64`, …). Release publishes are self-contained and single-file, so the output runs without an installed .NET runtime.

## Credits

- [2dust/v2rayN](https://github.com/2dust/v2rayN) — the base project
- [patterniha/PattN](https://github.com/patterniha/PattN) — direct upstream (Iran presets, Aether core)
- [Xray-core](https://github.com/XTLS/Xray-core), [sing-box](https://github.com/SagerNet/sing-box), [mihomo](https://github.com/MetaCubeX/mihomo) — proxy cores
- [Chocolate4U/Iran-v2ray-rules](https://github.com/Chocolate4U/Iran-v2ray-rules) — Iran routing rules

### Support

If the upstream author's work helped you reach a free internet, consider supporting him:

- `USDT (BEP20)`: 0x76a768B53Ca77B43086946315f0BDF21156bF424
- `USDT (TRC20)`: TU5gKvKqcXPn8itp1DouBCwcqGHMemBm8o
- `TON (TON)`: UQAc-mZB3y7uxWHKiMmq0ORZEYgycWDWZ4V1k73HsXvTJx-i
- Telegram: @patterniha

## License

[GPL-3.0](LICENSE)
