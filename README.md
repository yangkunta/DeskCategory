<div align="center">

# DeskCategory (桌面分類)

**輕量、高安全性、繁英雙語的 Windows 10 / 11 桌面分類整理工具**  
*A lightweight, security-hardened, bilingual (繁體中文 / English) Windows 10/11 desktop category organizer — built with native .NET Framework 4.8 WPF (x64) and zero third-party dependencies.*

[![Latest Release](https://img.shields.io/github/v/release/yangkunta/DeskCategory?style=flat-square&color=2563EB&label=Release)](https://github.com/yangkunta/DeskCategory/releases/latest)
[![Total Downloads](https://img.shields.io/github/downloads/yangkunta/DeskCategory/total?style=flat-square&color=10B981&label=Downloads)](https://github.com/yangkunta/DeskCategory/releases)
[![Build & Release](https://img.shields.io/github/actions/workflow/status/yangkunta/DeskCategory/release.yml?branch=main&style=flat-square&label=CI%20Build)](https://github.com/yangkunta/DeskCategory/actions)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square&logo=windows)](https://github.com/yangkunta/DeskCategory/releases/latest)
[![Language](https://img.shields.io/badge/UI-%E7%B9%81%E9%AB%94%E4%B8%AD%E6%96%87%20%2F%20English-7C3AED?style=flat-square)](#%E7%B9%81%E9%AB%94%E4%B8%AD%E6%96%87)

[🌐 官方介紹頁 / Website](https://yangkunta.github.io/DeskCategory/) • [⬇️ 下載最新版 / Download](https://github.com/yangkunta/DeskCategory/releases/latest) • [繁體中文](#繁體中文) • [English](#english) • [🧋 贊助 / Sponsor](https://line2any.bobaboba.me)

</div>

<div align="center">
  <img src="docs/assets/demo-zh-TW.gif" alt="DeskCategory 繁體中文功能操作動圖展示" width="820" />
</div>

---

## 繁體中文

**DeskCategory（桌面分類）** 是一款專為 Windows 10 / 11 設計的免費開源桌面分類整理工具。您可以在桌面上自由建立多個「虛擬分類框」或「資料夾連結」，將捷徑、檔案、資料夾以及系統圖示（本機、資源回收筒、使用者檔案、網路、控制台）有條理地歸類管理，讓桌面時刻保持清爽整潔，且所有整理動作皆可隨時安全還原。

> **為什麼選擇 DeskCategory？**  
> 零第三方相依套件、零遙測本機運作無廣告（可於偏好設定關閉版本檢查）、免系統管理員權限即可安裝，且程式碼全開源並附帶建置來源驗證（Build Provenance Attestation）。

### 快速下載與安裝

| 版本 | 適用情境 | 下載連結 |
| :--- | :--- | :--- |
| **Per-User 安裝包 (`.msi`)** | 推薦多數使用者，免系統管理員權限、自動建立開始功能表與桌面捷徑、支援無痛升級與內建自動更新驗證 | [前往 Releases 下載 MSI](https://github.com/yangkunta/DeskCategory/releases/latest) |
| **免安裝可攜版 (`.zip`)** | 解壓縮後直接執行 `DeskCategory.exe`，適合隨身碟或不想寫入安裝紀錄的使用者 | [前往 Releases 下載 ZIP](https://github.com/yangkunta/DeskCategory/releases/latest) |

> [!NOTE]
> 若初次執行時遇到 Windows SmartScreen 藍色提示，可點選「其他資訊 → 仍要執行」（專案已整合 SignPath Foundation 免費開源簽章流程，申請審核通過後將自動具備數位簽章）；亦可透過 `gh attestation verify` 驗證官方建置來源，或執行 `Build.bat` 本機自行編譯。

<!-- 靜態截圖展示版位（放入 docs/assets/themes-preview.png 後取消註解）
<p align="center">
  <img src="docs/assets/themes-preview.png" alt="DeskCategory 主題與桌面分類預覽" width="820" />
</p>
-->

### 核心特色

1. **雙模式分類框**
   - **虛擬分類框**：從 Windows 桌面拖入捷徑、檔案、資料夾或系統項目後，原桌面位置不再重複佔位；移出分類框、拖到框外或刪除分類框時自動還原回桌面。若從檔案總管其他資料夾拖入，則僅建立連結，不搬動原始檔案。
   - **資料夾連結**：即時鏡像同步本機實體資料夾，支援框內直接進入子資料夾瀏覽（附 `←` 返回上層按鈕）與檔案異動自動更新。
2. **直覺桌面手勢與快捷鍵**
   - 貼合桌面底層，不佔工作列與 `Alt+Tab`，按 `Win+D` 顯示桌面依然存在。
   - **左鍵拖曳桌面空白處**：按住滑鼠左鍵在桌面空白處拖出虛線矩形，放開即可建立新分類框並**自動納入框內桌面項目**（點在既有圖示上拖曳則直接移動圖示，不誤觸虛線）。
   - **雙擊桌面空白處**：快速隱藏 / 顯示所有桌面分類框。
   - **雙擊標題列捲起 / 懸停展開**：收合分類框節省空間，滑鼠移入標題列自動暫時展開。
   - **全域快速搜尋 (`Alt+Space`)**：跨所有分類框與連結資料夾即時搜尋並以 `Enter` 開啟項目（`Ctrl+Enter` 開啟所在位置）。
3. **俐落直角外觀與 6 組精選主題**
   - 90° 直角現代卡片設計，預設 **95% 不透明度**（可調至 100%）。
   - 內建 **6 組流行配色主題（深色 3 組 / 淺色 3 組）**，支援全域與個別分類框獨立自訂標題列顏色、框內底色、字體大小與 4 種檢視模式（大圖示 / 中圖示 / 小圖示 / 精簡清單）。
4. **雙語介面切換（繁體中文 / English）**
   - 可隨時從 **系統匣 → 🌐 介面語言** 或 **偏好設定 → 一般與系統** 一鍵切換介面語言。
5. **智慧分類與佈局備份**
   - 首次啟動提供操作說明與自動啟動「智慧桌面匯入精靈」，依副檔名規則自動分組（支援開機自動啟動與桌面新檔案自動歸類）。
   - 支援多螢幕解析度佈局記憶、命名快照、JSON 設定匯出/還原，以及「一鍵還原所有收納項目回桌面」。

### 快捷鍵與滑鼠手勢一覽

| 操作 | 功能說明 |
| :--- | :--- |
| `桌面空白處左鍵拖曳虛線` | 建立新分類框並自動移入框內桌面項目 |
| `雙擊桌面空白處` | 快速隱藏 / 顯示所有桌面分類框 |
| `雙擊分類框標題列` | 捲起 / 展開該分類框 |
| `拖曳項目到框外` | 從分類框移出並自動還原回桌面（不複製） |
| `Alt + Space` | 開啟全域快速搜尋視窗 |
| `Ctrl + Alt + N` | 新增虛擬分類框 |
| `Ctrl + Alt + H` | 隱藏 / 顯示所有分類框 |

### 安全性與穩定度強化設計

- **DLL 與系統執行檔防劫持**：啟動時透過 `SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32)` 與 `[DefaultDllImportSearchPaths]` 鎖定只載入 `System32` 系統 DLL，並以完整系統路徑啟動 `explorer.exe`。
- **路徑遍歷與 UNC/URI 防護**：嚴格正規化驗證所有本機路徑與 `DesktopStorage` 還原路徑，阻擋未經授權的 UNC 網路路徑（防止 Net-NTLMv2 洩漏）、URI Scheme 執行與 NTFS Reparse Point 跨磁碟遍歷。
- **Shell CLSID 白名單與 CIDA 邊界檢查**：僅允許標準 Windows 桌面系統 CLSID，並在解析 OLE `Shell IDList Array` 前逐層驗證 PIDL 記憶體邊界。
- **異常復原保護**：註冊全域未處理例外攔截器，發生非預期錯誤時自動紀錄日誌並立即恢復被隱藏的原生桌面圖示與滑鼠勾點。

### 編譯、安裝與更新

- **系統需求**：Windows 10 / 11 (x64)、.NET Framework 4.8（Windows 內建）。
- **安裝方式**：於 GitHub Releases 下載 `DeskCategory-<version>-x64.msi`（Per-User 安裝，免系統管理員權限）或免安裝 `.zip`。
- **自動更新**：內建 GitHub Releases 版本檢查（每 24 小時最多檢查一次，可於偏好設定關閉或手動檢查），並強制驗證 `SHA256SUMS.txt` 雜湊與 Windows Authenticode 簽章後才啟動 `.msi` 安裝程式。
- **防竄改與官方來源驗證**：每次正式 Release 皆附帶 `SHA256SUMS.txt` 與 **GitHub Build Provenance Attestation**（可透過 `gh attestation verify DeskCategory-<version>-x64.msi --owner yangkunta` 驗證建置來源），並已整合 **SignPath Foundation** 免費開源程式碼簽章流程。
- **自行編譯**：執行 `Build.bat`，將使用系統內建 `csc.exe` 編譯出 `DeskCategory.exe`（無需安裝 Visual Studio 或第三方套件）。
- **啟動方式**：執行 `DeskCategory.exe`，程式將常駐於右下角系統匣。

### 程式碼簽章與隱私權政策

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- 僅限由 GitHub Actions（`.github/workflows/release.yml`）從公開原始碼自動建置之官方版本，不蒐集任何個人資料或遙測統計；完整條款請參閱 [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md)。

### 贊助與支持

如果 DeskCategory 對您有幫助，歡迎請作者喝杯珍奶支持開發與維護：

[![請我喝珍奶！](https://img.shields.io/badge/%E8%AB%8B%E6%88%91%E5%96%9D%E7%8F%8D%E5%A5%B6%EF%BC%81-A0ADA6?style=for-the-badge)](https://line2any.bobaboba.me)

---

## English

<div align="center">
  <img src="docs/assets/demo-en-US.gif" alt="DeskCategory English Feature Walkthrough GIF" width="820" />
</div>

**DeskCategory** is a lightweight, security-hardened, open-source Windows 10/11 desktop organizer. Built purely with native .NET Framework 4.8 WPF (x64) and Win32 Interop, it requires zero external runtimes, runs offline with zero telemetry (optional GitHub release check can be disabled in Preferences) and zero ads, and keeps every desktop organization action cleanly reversible.

### Quick Download

| Package | Best For | Download |
| :--- | :--- | :--- |
| **Per-User Installer (`.msi`)** | Recommended for most users — no admin elevation required, automatic Start Menu/Desktop shortcuts, seamless upgrades & verified auto-updates | [Latest MSI Release](https://github.com/yangkunta/DeskCategory/releases/latest) |
| **Portable Archive (`.zip`)** | Extract and run `DeskCategory.exe` directly with zero installation footprint | [Latest Portable ZIP](https://github.com/yangkunta/DeskCategory/releases/latest) |

> [!NOTE]
> If Windows SmartScreen displays an unrecognized app prompt on early builds, click **More info → Run anyway** (SignPath Foundation free OSS code signing is integrated in our release pipeline and pending onboarding), verify the artifact with `gh attestation verify`, or compile directly from source via `Build.bat`.

### Key Features

1. **Dual-Mode Desktop Groups**
   - **Virtual Groups**: Drag shortcuts, files, folders, or Windows system desktop items (*This PC, Recycle Bin, User Files, Network, Control Panel*) from your Desktop into a group to declutter your workspace. Dragging an item out, removing it via context menu, or deleting the group automatically restores those items back to your Desktop. Files added from non-Desktop folders are linked without moving the originals.
   - **Linked Folders**: Live-mirror any local folder on your desktop with real-time file watching and built-in subfolder navigation (`←` Back button).
2. **Intuitive Mouse Gestures & Global Hotkeys**
   - Anchored to the desktop layer (hidden from Taskbar and `Alt+Tab`; stays visible on `Win+D`).
   - **Left-drag on blank desktop**: Draw a dashed rectangle on empty desktop space to create a new group and automatically capture any desktop icons inside the selection (dragging directly on an existing icon behaves normally without triggering box creation).
   - **Double-click blank desktop**: Toggle visibility of all groups.
   - **Roll-up & Hover Peek**: Double-click a group header to roll it up; hover over a rolled-up header to peek inside.
   - **Quick Search (`Alt+Space`)**: Launcher-style instant search across all groups and Linked Folders (`Enter` to open, `Ctrl+Enter` to reveal in Explorer).
3. **Sharp Modern UI & 6 Curated Themes**
   - Crisp 90° square corners with **95% default opacity** (adjustable up to 100%).
   - Includes **6 curated color themes (3 Dark / 3 Light)** plus independent per-group or global customization for header color, body background color, font size, and 4 view modes (*Large / Medium / Small Icons, Compact List*).
4. **Bilingual Support (`zh-TW` / `en-US`)**
   - Switch instantly between **繁體中文 (Traditional Chinese)** and **English** from **System Tray → 🌐 Language** or **Preferences → General & System**.
5. **Smart Auto-Categorization & Layout Snapshots**
   - First launch displays an interactive User Guide and automatically offers the **Smart Desktop Import Wizard** to group existing desktop items by extension rules.
   - Supports multi-monitor display signature memory, named layout snapshots, JSON backup export/restore, and one-click restore of all managed desktop items.

### Shortcuts & Gestures

| Action | Description |
| :--- | :--- |
| `Left-drag on blank desktop` | Draw a dashed box to create a new group & auto-move captured items |
| `Double-click blank desktop` | Quickly hide or show all desktop groups |
| `Double-click group header` | Roll up / expand a group |
| `Drag item outside group` | Restore desktop item back to uncategorized state (never copies) |
| `Alt + Space` | Open Global Quick Search |
| `Ctrl + Alt + N` | Create a new Virtual Group |
| `Ctrl + Alt + H` | Toggle visibility of all groups |

### Security & Stability Hardening

- **DLL & Binary Hijacking Defense**: Locks DLL loading to `System32` via `SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32)` and `[DefaultDllImportSearchPaths]`, and invokes `explorer.exe` exclusively via its full `%SystemRoot%` path.
- **Path Traversal & UNC/URI Blocking**: Canonicalizes paths with `Path.GetFullPath`, enforces strict desktop-only restoration, blocks untrusted UNC shares (preventing Net-NTLMv2 leaks) and arbitrary URI schemes, and skips NTFS reparse points during cross-volume moves.
- **CLSID Allowlist & Safe CIDA Parsing**: Restricts `shell:::{...}` activation to the 5 standard desktop CLSIDs and validates all `ITEMIDLIST` offsets/terminators in `"Shell IDList Array"` before native `ILCombine`.
- **Crash-Safe Recovery**: Registers global unhandled exception handlers (`DispatcherUnhandledException` & `AppDomain.UnhandledException`) to log diagnostics and automatically restore hidden desktop icons and unhook mouse hooks on fatal errors.

### Building, Installing & Updating

- **Requirements**: Windows 10 / 11 (x64) with .NET Framework 4.8 (built into Windows).
- **Installer**: Download `DeskCategory-<version>-x64.msi` (per-user installer, no admin elevation required) or the portable `.zip` from GitHub Releases.
- **Auto-Update**: Built-in GitHub Releases version checker (up to once every 24h on startup, configurable in Preferences) that strictly enforces `SHA256SUMS.txt` and Windows Authenticode signature verification before launching the `.msi` installer.
- **Anti-Tampering & Provenance Verification**: Every official release ships with `SHA256SUMS.txt` and **GitHub Build Provenance Attestations** (verify authenticity via `gh attestation verify DeskCategory-<version>-x64.msi --owner yangkunta`), with **SignPath Foundation** free OSS code signing wired into the release pipeline.
- **Build from source**: Run `Build.bat` to compile `DeskCategory.exe` directly with the built-in `csc.exe` compiler (no Visual Studio or third-party dependencies required).
- **Run**: Launch `DeskCategory.exe`; manage groups from the desktop or the system tray icon.

### Code Signing & Privacy Policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Applies strictly to official automated GitHub Actions builds from this repository with zero telemetry or personal data collection; full details in [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

### Support / Sponsor

If you find DeskCategory useful, consider supporting its ongoing development:

[![Give me a Boba!](https://img.shields.io/badge/Give%20me%20a%20Boba!-A0ADA6?style=for-the-badge)](https://line2any.bobaboba.me)

---

## License

GNU General Public License v3.0 (GPL-3.0) — see [LICENSE](LICENSE) for details.
