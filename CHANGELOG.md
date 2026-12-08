# DeskCategory（桌面分類）開發歷程紀錄

本文件記錄 **DeskCategory v1.0.0** 從架構定案、資安硬化、安裝打包到介面細節打磨的完整開發里程碑。

---

## v1.0.0（2026-12-09）

### 1. 核心架構與安全性設計
- **原生輕量架構**：採用 .NET Framework 4.8 WPF（x64）與 Win32 Interop 原生開發，零第三方外部套件相依，透過 `Build.bat` 與系統內建 `csc.exe` 即可編譯。
- **雙模式分類框**：
  - **虛擬分類框**：從 Windows 桌面拖入的捷徑、檔案、資料夾皆安全收納至本機專屬儲存區（`DesktopStorage`），拖出、右鍵移出或刪除分類框時自動還原回桌面；自其他資料夾加入則建立連結不搬動原檔。
  - **資料夾連結**：即時鏡像同步實體本機資料夾，支援框內瀏覽子資料夾與 `FileSystemWatcher` 自動更新。
- **系統層與路徑安全硬化**：
  - 啟動時透過 `SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32)` 與 `[DefaultDllImportSearchPaths]` 防範 DLL 劫持。
  - 嚴格阻擋未受信任的 UNC 網路路徑、任意 URI Scheme、NTFS ADS 與符號連結／Reparse Point 跨磁碟搬移。
  - 針對 OLE `Shell IDList Array` 解析進行逐層 PIDL 記憶體邊界檢查，並將 `shell:::{...}` 限制於標準桌面系統項目 CLSID 白名單。
  - 註冊全域例外攔截器（`DispatcherUnhandledException` 與 `AppDomain.UnhandledException`），發生非預期錯誤時立即卸載滑鼠勾點並恢復隱藏的原生桌面圖示。

### 2. 品牌識別、多語系與開源授權
- **雙語完整支援**：全介面、使用說明、設定對話框與錯誤訊息完整支援 **繁體中文（`zh-TW`）** 與 **English（`en-US`）** 即時切換。
- **原創圖示與視覺主題**：設計多尺寸原創圖示 `DeskCategory.ico`（16×16 至 256×256），內建 6 組深／淺色主題與直角卡片外觀（預設 95% 不透明度）。
- **GNU GPL v3.0 授權與贊助**：採用 GNU General Public License v3.0（[LICENSE](LICENSE)）開源發佈，並於偏好設定與專案頁面整合贊助支持入口（`.github/FUNDING.yml`）。

### 3. 安裝打包、自動更新與進階防竄改
- **WiX Per-User MSI 安裝包**：新增 `Installer/DeskCategory.wxs`，免系統管理員權限安裝至使用者目錄，依系統語系自動建立「桌面分類」或「DeskCategory」捷徑，支援無痛覆蓋升級與乾淨解除安裝。
- **GitHub Actions 自動發版**：建立 `.github/workflows/release.yml`，推送 `v*.*.*` Tag 時自動產出 `DeskCategory-<version>-x64.msi`、免安裝版 `.zip` 與 `SHA256SUMS.txt`。
- **三層防竄改保護**：
  1. 內建更新器（`UpdateService.cs`）鎖定官方 GitHub HTTPS 來源與跳轉驗證，強制比對 `SHA256SUMS.txt` 雜湊。
  2. 透過 `wintrust.dll`（`WinVerifyTrust`）實作 Windows Authenticode 數位簽章強驗與簽署者比對，簽章異常即刪除暫存檔並中止安裝。
  3. 整合 **GitHub Build Provenance Attestation**（`actions/attest-build-provenance`）建置來源證明與 **SignPath Foundation** 條件式程式碼簽章管線。

### 4. 桌面操作手感與 UI 細節打磨
- **向量圖釘與鎖定指示**：分類框標題列改用清晰向量圖釘圖示（展開為正向實心、捲起為 45° 空心），開啟「鎖定版面」時顯示標題鎖頭圖示並同步禁止項目拖入、拖出、排序、增刪、更名與刪框。
- **一致化視窗背景與游標回饋**：固定非預覽模式 `ResizeMode` 並透過 `WindowChrome.ResizeBorderThickness` 與 `MaxHeight` 切換，徹底消除展開與懸停展開的毛玻璃底色差異；移除按鈕與項目的預設手型游標，標題列僅於左鍵按住拖曳移動時切換為移動游標。
- **拖放排序插入指示線**：於虛擬分類框拖曳排序或跨框／外部拖入時，在圖示格（垂直線）與精簡清單（水平線）即時繪製藍色插入指示線並精準落點。
- **依介面語系建立桌面捷徑**：點擊「建立桌面捷徑」／「Create Desktop Shortcut」依目前介面語系分別建立 `桌面分類.lnk` 或 `DeskCategory.lnk`。

### 5. 佈局快照、即時桌面同步與系統項目重設計
- **完整結構與項目快照還原**：`LayoutSnapshot` 除位置大小與捲起狀態外，完整深拷貝所有分類框、外觀與項目順序；還原前跳出視窗提醒先備份目前佈局並說明機制，安全對帳還原桌面項目與系統圖示狀態，不存在於磁碟的舊項目會自動略過並回報。
- **即時 Shell 通知與拖出競態修復**：收納或還原檔案後即時發送 Unicode `SHChangeNotify`（`SHCNE_DELETE`／`SHCNE_CREATE`／`SHCNE_UPDATEDIR`）同步刷新 Windows 桌面，修正拖出時與檔案總管非同步搬移重疊導致的雙邊並存問題；無法搬離桌面的符號連結或雲端佔位檔改為顯式彈窗確認是否僅建立連結。
- **系統桌面項目生命週期管理**：記憶系統項目（如本機、資源回收筒）加入前是否原本顯示於桌面，搭配跨框參照檢查（`IsSystemClsidReferencedElsewhere`）與桌面範圍命中偵測（`IsPointOnDesktopArea`），確保拖出與刪框行為與一般項目一致。
- **偏好設定與快照分離匯出／匯入**：匯出 JSON 僅保留偏好設定、智慧分類規則與佈局快照（不含目前桌面分類框與顯示器佈局）；匯入包含快照的設定檔時，提供未預設選取的單選對話框（覆蓋目前快照／僅附加匯入快照），須擇一後方可確認，且完全不更動現有桌面分類框。
