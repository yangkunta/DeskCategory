# Code Signing & Privacy Policy

## Code Signing Policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

### Scope & Provenance
- **Covered Artifacts**: Official release binaries (`DeskCategory.exe` distributed in both `DeskCategory-<version>-x64.msi` and `DeskCategory-<version>-x64-portable.zip`, plus the `.msi` installer itself) published through [GitHub Releases](https://github.com/yangkunta/DeskCategory/releases).
- **Automated Build Pipeline**: All official releases are built directly from public source code in [`yangkunta/DeskCategory`](https://github.com/yangkunta/DeskCategory) via GitHub Actions ([`.github/workflows/release.yml`](.github/workflows/release.yml)) without manual binary uploads.
- **Verification**: Every release includes `SHA256SUMS.txt` and GitHub Build Provenance Attestations (`gh attestation verify DeskCategory-<version>-x64.msi --owner yangkunta`).
- **License**: GNU General Public License v3.0 ([GPL-3.0](LICENSE)), with zero proprietary or commercially dual-licensed components.

### Team Roles & Security
- **Committers, Reviewers, and Approvers**: `yangkunta` (repository owner and maintainer).
- **Account Security**: Multi-Factor Authentication (MFA) is enforced on the maintainer GitHub account and SignPath management access.

---

## Privacy Policy

DeskCategory is a local-first Windows desktop organizer designed with strict privacy boundaries:

1. **Zero Telemetry & Zero Personal Data Collection**: DeskCategory does not collect, store, transmit, or sell personal information, usage analytics, crash telemetry, or file inventories.
2. **Local Storage Only**: All group layouts, preferences, named snapshots, `DesktopStorage` items, and diagnostic `crash.log` files remain strictly on the user's local machine under `%AppData%\DeskCategory` (downloaded `.msi` update packages are staged under `%LocalAppData%\DeskCategory\Updates`).
3. **Optional Update Check**: By default, DeskCategory performs at most one read-only HTTPS request every 24 hours on startup to the public GitHub Releases API (`https://api.github.com/repos/yangkunta/DeskCategory/releases/latest`) to check for new versions. No user identifiers or machine telemetry are sent, and this check can be disabled at any time in **Preferences → General & System**.
4. **Update Verification**: Any downloaded update package is verified against `SHA256SUMS.txt` and Windows Authenticode checks before execution (invalid/untrusted signatures are always rejected, and signed builds strictly enforce a matching publisher subject).

---

## 繁體中文摘要（程式碼簽章與隱私權政策）

- **免費開源程式碼簽章**：本專案之正式版簽章由 [SignPath.io](https://about.signpath.io) 提供基礎設施，並由 [SignPath Foundation](https://signpath.org) 核發開源憑證。
- **簽章範圍與可驗證性**：僅限由 GitHub Actions（`.github/workflows/release.yml`）從公開原始碼自動編譯產出之官方 `DeskCategory.exe`（含可攜版 `.zip` 內主程式）與 `DeskCategory-<version>-x64.msi`，並附帶 `SHA256SUMS.txt` 與 GitHub Build Provenance Attestation。
- **零遙測與純本機隱私保護**：本軟體不蒐集任何個人資料、使用統計或桌面檔案清單，所有設定、快照、`DesktopStorage` 與 `crash.log` 皆儲存於本機 `%AppData%\DeskCategory`（更新安裝檔暫存於 `%LocalAppData%\DeskCategory\Updates`）。唯一的背景自動對外連線為可於「偏好設定」關閉的 GitHub Releases 版本更新檢查（每 24 小時最多一次唯讀查詢）。
