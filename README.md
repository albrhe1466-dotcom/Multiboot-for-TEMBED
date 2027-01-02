# ⚡ LilyGO T-Embed CC1101 Plus MultiBoot Suite (v1.2.3)

[![Web Flasher](https://img.shields.io/badge/Web%20Flasher-Online%20(Chrome%2FEdge)-brightgreen?style=for-the-badge&logo=googlechrome)](https://albrhe1466-dotcom.github.io/Multiboot-for-TEMBED/)
[![Discord](https://img.shields.io/badge/Discord-Join%20Community-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/JEDH9fNPz)
[![Platform](https://img.shields.io/badge/Hardware-LilyGO%20T--Embed%20CC1101%20Plus-orange?style=for-the-badge)](https://albrhe1466-dotcom.github.io/Multiboot-for-TEMBED/)
[![Version](https://img.shields.io/badge/Version-v1.2.3-blue?style=for-the-badge)](https://github.com/albrhe1466-dotcom/Multiboot-for-TEMBED)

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

## 🛠️ Highlights in v1.2.3 — Fixed Double `1`s/`2`s Typing Bug (Win32 Unicode + UTF-8 Safe HID)

- **Fixed Typing Double `1`s / `2`s Instead of Letters (`v1.2.3`):**
  - Fixed the root cause in `USBHIDKeyboard::write()` where raw UTF-8 multibyte bytes (`>= 0x80`) were passed into `press(k)` (`k - 0x88`), mapping Arabic letters (like `ا` = `0xA7` → `'2'`, `ئ` = `0xA6` → `'1'`), accented letters, and smart quotes/dashes directly into `1`/`2` and Numpad `1`/`2`!
  - Replaced zero-tick `pdMS_TO_TICKS(1..9) == 0` delays (`CONFIG_FREERTOS_HZ = 100`) with sub-tick `hidDelayMs()` + bounded `tud_hid_ready()` waiting inside `s_report_mutex` so Shift and key-release reports are never dropped (eliminating stuck keys & double auto-repeats).
  - Added native Win32 **`SendInput` (`KEYEVENTF_UNICODE` + virtual-key hotkeys)** (`TYP` / `KEY`) over the existing zero-download outbound TCP stream (`zh_sd123.exe`, `0` PC listening ports), verified 100% accurate on English + symbols, Arabic, Turkish, French, and Spanish regardless of active Windows keyboard layout!
  - Guarded `self.usb.bad_usb_type` during active Agent Mode so it routes straight through the unified `v1.2.3` typing path.
  - Bumped USB descriptor `bcdDevice` to `0x0123` / `ZHILLY-V123` for clean Windows re-enumeration.

## 🛠️ Highlights from v1.2.2 — Deadlock Fix, 60 FPS Variable-Speed Mouse & Live Screen Share

- **Fixed Mouse Freezing After Typing (`v1.2.2`):**
  - Fixed the `net_mutex_` self-deadlock inside `CaptureAndExplainScreen()` (`self.pc.see_screen`) that froze Zhilly right after typing the Skydive client.
  - Fixed `USBHIDKeyboard::releaseAll()` snapping the cursor back to stale coordinates on every key release.
  - Added 60 FPS smooth Win32 cursor/click/drag/scroll commands (`MOV`, `CLK`, `DBL`, `DRG`, `SCR`) over the existing outbound TCP stream (`0` PC listening ports) with seamless hardware USB HID fallback.
- **Unmistakable Variable Cursor Speed (`self.pc.set_speed`):**
  - **`slow`** (`450–720ms`), **`medium`** (`220–360ms`), **`fast`** (`95–165ms`), **`very_fast`** (`35–65ms`), and **`auto`** (distance-adaptive Fitts's Law) — verified **0px** landing error.
- **Zero-Download Live Screen Share (`4`-Edge Cyan `0..1000` Grid):**
  - Labeled cyan coordinate grid on all 4 edges sent directly to XiaoZhi Vision so Zhilly sees every button, chat, and text bar before clicking.
- **Pure-Blue Animated Aura, Crisp `Georgia` Top Rectangle & 1 Single Replaced Cursor (`EN / AR / TR / FR / ES`):**
  - True per-pixel alpha `UpdateLayeredWindow` (zero purple fringe), `SetSystemCursor` solid-black rounded pointer (`(3, 2)` hotspot), auto-restores original cursor on Stop / `Ctrl+Alt+Q`, **0** downloadable `.exe` files.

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
