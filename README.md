# ⚡ LilyGO T-Embed CC1101 Plus MultiBoot Suite (v1.2.1)

[![Web Flasher](https://img.shields.io/badge/Web%20Flasher-Online%20(Chrome%2FEdge)-brightgreen?style=for-the-badge&logo=googlechrome)](https://albrhe1466-dotcom.github.io/Multiboot-for-TEMBED/)
[![Discord](https://img.shields.io/badge/Discord-Join%20Community-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/JEDH9fNPz)
[![Platform](https://img.shields.io/badge/Hardware-LilyGO%20T--Embed%20CC1101%20Plus-orange?style=for-the-badge)](https://albrhe1466-dotcom.github.io/Multiboot-for-TEMBED/)
[![Version](https://img.shields.io/badge/Version-v1.2.1-blue?style=for-the-badge)](https://github.com/albrhe1466-dotcom/Multiboot-for-TEMBED)

An all-in-one MultiBoot firmware suite and interactive Web Serial Flasher designed specifically for the **LilyGO T-Embed CC1101 Plus (ESP32-S3)**. Run dual-boot setups combining **Flipper Zero ESP32**, **Bruce RF**, and **Zhilly Voice AI** with zero-glitch switching, standalone FAT32 SD card packs, and clean hardware control.

---

## 🌐 Instant Web Flasher
👉 **GitHub Pages Web Flasher:** https://albrhe1466-dotcom.github.io/Multiboot-for-TEMBED/  
👉 **Backup Mirror (Vercel):** https://multiboot-for-tembed.vercel.app  
*(Open in Google Chrome or Microsoft Edge with USB-C connected)*

💬 **Join our Discord Community:**  
**https://discord.gg/JEDH9fNPz**

---

## 🚀 Dual-Boot Configurations

1. **Option 1: Flipper Zero + Bruce** (Dual-boot: Switch right inside the Flipper main menu between NFC & IR, or directly from Bruce).
2. **Option 2: Bruce + Zhilly AI** (Dual-boot RF tools + dedicated single-language AI voice assistant).
3. **Option 3: Flipper Zero + Zhilly AI** (Dual-boot Flipper apps & CC1101 tools + Zhilly AI voice assistant).

---

## 🛠️ Highlights in v1.2.1 — Pure-Blue Animated Aura, Georgia Rectangle, Live Screen Share & Adaptive Speed

- **Pure-Blue Animated Skydive Aura & Crisp `Georgia` Top Rectangle:**
  - Replaced legacy magenta `TransparencyKey` with true per-pixel alpha **`UpdateLayeredWindow` (`Format32bppPArgb`)** — zero purple fringes, smooth opening fade-in + gentle breathing pure-blue edge glow, and a crisp top-center **rectangle** rendered in **`Georgia`** font.
- **Zero-Download Live Screen Share (`self.pc.see_screen`):**
  - Captures your primary screen with a labeled cyan **`0..1000` X/Y coordinate grid** and sends it directly to XiaoZhi Vision via the T-Embed (`0` PC listening ports, `0` downloads, `0` browser popups) so Zhilly clicks the exact button, chat, or text bar every time.
- **Adaptive Variable Cursor Speed (`self.pc.set_speed`):**
  - Supports **`slow`**, **`medium`**, **`fast`**, **`very_fast`**, and **`auto`** (Fitts's Law distance-adaptive scaling) with up to `55` smooth cubic ease-out steps, guaranteed exact landing coordinate + `30ms` settle pause before clicking, and smooth multi-tick scrolling.
- **1 Single Replaced Cursor & ZERO PC Software Downloads:**
  - Replaces Windows' real system cursor in-place (`SetSystemCursor`, chunky solid-black rounded pointer, exact `(3, 2)` hotspot) — never 2 cursors! Original cursor auto-restores on `self.pc.stop`, `Ctrl+Alt+Q`, or exit.
- **5 Languages Supported (`EN / AR / TR / FR / ES`):**
  - Dedicated standalone firmware binaries for **English**, **Arabic**, **Turkish**, **French**, and **Spanish** with localized permission prompts & active-control warnings.

## 🛠️ Highlights from v1.1.1.4

- **Bruce SD Card Bootloop & Display Hardware Fixes:**
  - Resolved the GPIO `40` hardware conflict on LilyGO T-Embed CC1101 Plus (`TFT_RST` set to `-1` software reset so it no longer collides with speaker `WCLK` on GPIO `40`).
  - Removed the `fillScreen(TFT_RED)` debug pre-fill in `ST7789_Init.h` that caused half-red screen flicker during initialization, and fixed swapped `SCK`/`MISO` constants in `pins_arduino.h`.
  - Lowered shared ST7789 SPI bus frequency to 40 MHz alongside an 80-clock SD wake/retry guard in `setupSdCard()` (`1 MHz` fallback + 8-file FATFS handle minimum) so SD cards stay clean across soft reboots between Bruce, Flipper, and Zhilly.
  - Closed leaked file handles and hardened JSON/pin validation in `config.cpp`, `configPins.cpp` (`sys_i2c` `.to<JsonObject>()` and `W5500_bus` fix), and `theme.cpp` (no blocking red stripe at boot), plus added automatic RTC Safe Boot recovery in `main.cpp` if corrupted SD settings cause consecutive crashes.

---

## 👑 Credits & Special Thanks

- 🤖 **Zhilly Voice AI:** Developed by **siberbaba (sacriphanius)** ([GitLab](https://gitlab.com/sacriphanius/Zhilly) / [GitHub](https://github.com/siberbaba))
- 🦈 **Bruce Firmware:** Developed by **BruceDevices** ([GitHub](https://github.com/brucedevices/firmware))
- 🐬 **Flipper Zero ESP32 Port:** Flipper Community
