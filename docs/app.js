(function () {
  "use strict";

  const REPO_OWNER = "yangkunta";
  const REPO_NAME = "DeskCategory";
  const ALLOWED_DOWNLOAD_PREFIX = `https://github.com/${REPO_OWNER}/${REPO_NAME}/releases/download/`;

  const translations = {
    "zh-TW": {
      brandName: "DeskCategory 桌面分類",
      navFeatures: "核心特色",
      navShortcuts: "快捷手勢",
      navSecurity: "安全驗證",
      navFaq: "常見問題",
      pillFree: "免費開源 GPL-3.0",
      pillNoAdmin: "免管理員權限",
      heroTitle: "讓混亂的 Windows 桌面，一拖瞬間變整齊。",
      heroSubtitle:
        "專為 Windows 10 / 11 (x64) 打造的原生輕量桌面整理工具。零第三方相依套件、零遙測本機運作（僅含可關閉之版本更新檢查）、雙語介面一鍵切換，所有收納動作 100% 安全可逆。",
      ctaMsi: "下載安裝版 (.msi)",
      ctaMsiSub: "推薦・免系統管理員權限",
      ctaZip: "免安裝可攜版 (.zip)",
      ctaZipSub: "解壓即用・不寫入安裝紀錄",
      sysReq: "系統需求：Windows 10 / 11 (x64)（內建 .NET Framework 4.8）",
      allReleases: "查看所有版本與 SHA256 校驗碼",
      previewLabel: "實機操作展示（點擊放大檢視）",
      gifDurationBadge: "1280×720 HD",
      demoBox1: "工作文件",
      demoRollup: "雙擊捲起 / 展開",
      itemReport: "Q4 企劃書.docx",
      itemSheet: "預算表.xlsx",
      itemSpec: "架構規格.pdf",
      itemAssets: "設計素材",
      demoBox2: "資料夾連結：Downloads",
      itemBack: "返回上層",
      demoSearch: "全域快速搜尋所有分類框與資料夾…",
      featuresTitle: "專為高效 Windows 桌面打造的六大核心功能",
      featuresSub: "不綁帳號、不連網偷傳資料，只給你純粹流暢的桌面分類體驗。",
      f1Title: "雙模式分類框（虛擬 + 實體連結）",
      f1Desc:
        "虛擬分類框會將桌面捷徑、檔案與「本機 / 資源回收筒」等系統圖示整潔收納而不重複佔位；拖出或刪除即自動還原。資料夾連結則即時鏡像本機目錄並支援框內進子資料夾。",
      f2Title: "左鍵拖曳框選、雙擊瞬間隱身",
      f2Desc:
        "在桌面空白處按住左鍵拖出虛線，放開即建立新分類框並自動納入框內圖示；雙擊桌面空白處可一鍵隱藏或顯示所有分類框，Win+D 顯示桌面依然穩固貼合底層。",
      f3Title: "標題列捲起與懸停預覽",
      f3Desc:
        "雙擊分類框標題列即可收合為精簡標題條，釋放桌布空間；滑鼠移入時自動暫時展開，移開後自動收起。",
      f4Title: "Alt + Space 全域快速搜尋",
      f4Desc:
        "無論分類框是否捲起或隱藏，按下 Alt + Space 即可跨所有分類框與連結資料夾即時搜尋，Enter 直接開啟檔案，Ctrl + Enter 開啟所在資料夾。",
      f5Title: "智慧自動歸類與多螢幕快照",
      f5Desc:
        "內建「智慧桌面匯入精靈」依副檔名規則自動分組，支援桌面新檔案自動歸類、多螢幕解析度佈局記憶、命名快照還原與 JSON 偏好匯出。",
      f6Title: "俐落直角主題與繁英雙語",
      f6Desc:
        "90° 直角現代卡片外觀，內建 6 組深淺配色主題、4 種檢視模式（大/中/小圖示與精簡清單），可隨時一鍵切換繁體中文與 English。",
      shortcutsTitle: "順手好記的滑鼠手勢與快捷鍵",
      s1Key: "桌面空白處左鍵拖曳",
      s1Desc: "框選建立新分類框並自動收入圖示",
      s2Key: "雙擊桌面空白處",
      s2Desc: "快速隱藏 / 顯示所有桌面分類框",
      s3Key: "雙擊分類框標題列",
      s3Desc: "捲起收合 / 展開該分類框",
      s4Desc: "開啟全域快速搜尋視窗",
      s5Desc: "新增一個虛擬分類框",
      s6Desc: "快速切換隱藏 / 顯示所有分類框",
      securityTitle: "開源透明與企業級安全強化",
      securitySub: "桌面工具擁有高頻檔案操作權限，我們把資安防護當作核心規格來設計。",
      t1Title: "DLL 防劫持與路徑防護",
      t1Desc:
        "啟動時透過 SetDefaultDllDirectories 鎖定僅從 System32 載入系統 DLL，阻擋不可信 UNC 網路路徑、任意 URI Scheme 與跨磁碟 NTFS 符號連結遍歷。",
      t2Title: "建置來源可公開驗證",
      t2Desc:
        "所有正式版皆由 GitHub Actions 從公開原始碼建置，隨附 SHA256SUMS.txt 與 GitHub Build Provenance Attestation；Free code signing provided by SignPath.io, certificate by SignPath Foundation。",
      t3Title: "免 Visual Studio 本機自編譯",
      t3Desc:
        "不放心預編譯執行檔？直接 Clone 原始碼執行 Build.bat，使用 Windows 內建 csc.exe 幾秒內即可自行編譯出完整 DeskCategory.exe。",
      faqTitle: "常見問題 (FAQ)",
      q1: "下載執行時出現 Windows SmartScreen 藍色提示怎麼辦？",
      a1: "由於開源專案剛發佈且尚未具備高價商業 EV 憑證，Windows 可能會顯示「已保護您的電腦」提示。您可以點選「其他資訊 → 仍要執行」，或透過 Release 附帶的 SHA256SUMS.txt 與 GitHub Attestation 驗證檔案未遭竄改。我們也正在申請 SignPath Foundation 免費開源憑證中。",
      q2: "把桌面檔案拖進虛擬分類框後，原始檔案會被搬去哪裡？會遺失嗎？",
      a2: "不會遺失。從桌面拖入的項目會安全託管於本機應用程式的 DesktopStorage 中（因此桌面不再重複顯示）；只要您將項目拖回桌面、右鍵移出、刪除分類框，或點擊系統匣「一鍵還原所有收納項目回桌面」，所有檔案都會完整無損回到桌面。",
      q3: "支援雙螢幕或不同解析度嗎？",
      a3: "支援！DeskCategory 會依據目前螢幕組合簽章記憶各解析度下的分類框座標與大小，切換外接螢幕時不會亂跑位；同時支援命名佈局快照與 JSON 匯出備份。",
      footerLicense: "依據 GNU General Public License v3.0 (GPL-3.0) 開源授權釋出。",
      policyLink: "簽章與隱私權政策",
      reportIssue: "問題回報 / Issues",
      sponsorBtn: "🧋 請作者喝珍奶 / Sponsor"
    },
    "en-US": {
      brandName: "DeskCategory",
      navFeatures: "Features",
      navShortcuts: "Shortcuts",
      navSecurity: "Security",
      navFaq: "FAQ",
      pillFree: "Free & Open Source (GPL-3.0)",
      pillNoAdmin: "No Admin Required",
      heroTitle: "Declutter your Windows desktop with a single drag.",
      heroSubtitle:
        "A lightweight, native .NET 4.8 WPF desktop organizer for Windows 10 / 11 (x64). Zero third-party dependencies, offline with zero telemetry (optional GitHub release check), instant zh-TW/EN switching, and fully reversible organization.",
      ctaMsi: "Download Installer (.msi)",
      ctaMsiSub: "Recommended • Per-User, No Admin Needed",
      ctaZip: "Portable Archive (.zip)",
      ctaZipSub: "Extract & Run • Zero Install Footprint",
      sysReq: "Requires Windows 10 / 11 (x64) with built-in .NET Framework 4.8",
      allReleases: "All Releases & SHA256 Checksums",
      previewLabel: "Live UI Walkthrough (Click to enlarge)",
      gifDurationBadge: "1280×720 HD",
      demoBox1: "Work Docs",
      demoRollup: "Roll up / Expand",
      itemReport: "Q4_Plan.docx",
      itemSheet: "Budget.xlsx",
      itemSpec: "Architecture.pdf",
      itemAssets: "Design Assets",
      demoBox2: "Linked Folder: Downloads",
      itemBack: "Parent folder",
      demoSearch: "Quick-search across all groups & folders…",
      featuresTitle: "Six Core Capabilities Built for Speed & Clarity",
      featuresSub: "No accounts, no telemetry, no background bloat — just clean desktop organization.",
      f1Title: "Dual Modes (Virtual Groups + Linked Folders)",
      f1Desc:
        "Virtual Groups cleanly house desktop shortcuts, files, and system items (This PC, Recycle Bin) without duplicates and restore them automatically when dragged out or deleted. Linked Folders mirror real directories with live subfolder browsing.",
      f2Title: "Left-Drag to Group, Double-Click to Hide",
      f2Desc:
        "Draw a dashed rectangle on blank desktop space to create a group and capture enclosed icons automatically. Double-click empty desktop space to hide or reveal all groups at once.",
      f3Title: "Header Roll-Up & Hover Peek",
      f3Desc:
        "Double-click any group header to roll it up into a slim bar and reclaim wallpaper space; hover over the bar to peek inside automatically.",
      f4Title: "Alt + Space Global Quick Search",
      f4Desc:
        "Press Alt + Space anytime — even when groups are hidden or rolled up — to search across every group and linked folder. Hit Enter to open or Ctrl + Enter to reveal in Explorer.",
      f5Title: "Smart Auto-Categorization & Snapshots",
      f5Desc:
        "Auto-group existing and newly added desktop files by extension rules, remember layouts per multi-monitor setup, and save/restore named layout snapshots or export JSON settings.",
      f6Title: "Sharp 90° Themes & Instant Bilingual UI",
      f6Desc:
        "Modern 90° square-corner cards with 6 curated Dark/Light themes, 4 view modes (Large/Medium/Small Icons, Compact List), and instant 繁體中文 / English switching.",
      shortcutsTitle: "Intuitive Mouse Gestures & Global Hotkeys",
      s1Key: "Left-drag on blank desktop",
      s1Desc: "Draw selection box to create a group & capture icons",
      s2Key: "Double-click blank desktop",
      s2Desc: "Hide or show all desktop groups instantly",
      s3Key: "Double-click group header",
      s3Desc: "Roll up or expand the group",
      s4Desc: "Open Global Quick Search",
      s5Desc: "Create a new Virtual Group",
      s6Desc: "Toggle visibility of all groups",
      securityTitle: "Open-Source Transparency & Security Hardening",
      securitySub: "Desktop tools handle your personal files every day — security is a first-class feature.",
      t1Title: "DLL Hijacking & Path Traversal Defense",
      t1Desc:
        "Locks native DLL loading to System32 via SetDefaultDllDirectories, blocks untrusted UNC shares and arbitrary URI schemes, and skips NTFS reparse points during cross-volume moves.",
      t2Title: "Verifiable Official Releases",
      t2Desc:
        "Every official release is built in GitHub Actions from public source with SHA256SUMS.txt and GitHub Build Provenance Attestations. Free code signing provided by SignPath.io, certificate by SignPath Foundation.",
      t3Title: "Zero-Dependency Local Build",
      t3Desc:
        "Prefer compiling from source yourself? Clone the repo and run Build.bat — it compiles cleanly in seconds using Windows' built-in csc.exe without Visual Studio.",
      faqTitle: "Frequently Asked Questions",
      q1: "Why does Windows SmartScreen show a blue prompt on first run?",
      a1: "New open-source executables without an expensive commercial EV certificate may trigger SmartScreen's unrecognized-app prompt. Click 'More info -> Run anyway', verify the download via SHA256SUMS.txt or 'gh attestation verify', or build from source with Build.bat. SignPath Foundation free OSS code signing is also being onboarded.",
      q2: "Where do my desktop files go inside a Virtual Group? Can they be lost?",
      a2: "They stay safe on your PC inside the app's local DesktopStorage folder (so they don't appear twice on the desktop). Dragging an item out, removing it, deleting the group, or clicking 'Restore All Items to Desktop' moves everything cleanly back to your desktop.",
      q3: "Does it work across multiple monitors or resolution changes?",
      a3: "Yes! DeskCategory remembers group coordinates per display configuration signature and supports named layout snapshots plus JSON preferences export.",
      footerLicense: "Released under the GNU General Public License v3.0 (GPL-3.0).",
      policyLink: "Code Signing & Privacy Policy",
      reportIssue: "Report an Issue",
      sponsorBtn: "🧋 Give me a Boba! / Sponsor"
    }
  };

  function detectInitialLang() {
    try {
      const saved = localStorage.getItem("deskcategory_lang");
      if (saved === "zh-TW" || saved === "en-US") return saved;
    } catch (_) {
      // Ignore storage errors in restricted environments
    }
    const navLang = (navigator.language || "zh-TW").toLowerCase();
    return navLang.startsWith("zh") ? "zh-TW" : "en-US";
  }

  let currentLang = detectInitialLang();

  function applyTranslations(lang) {
    const dict = translations[lang] || translations["zh-TW"];
    document.documentElement.lang = lang === "zh-TW" ? "zh-Hant" : "en";
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (dict[key]) {
        el.textContent = dict[key];
      }
    });
    const toggleBtn = document.getElementById("langToggle");
    if (toggleBtn) {
      toggleBtn.textContent = lang === "zh-TW" ? "English" : "繁體中文";
    }

    const gifSrc = lang === "zh-TW" ? "assets/demo-zh-TW.gif" : "assets/demo-en-US.gif";
    const gifAlt =
      lang === "zh-TW"
        ? "DeskCategory 繁體中文實機操作展示動圖"
        : "DeskCategory English Live UI Walkthrough GIF";
    const heroGif = document.getElementById("heroDemoGif");
    const lightboxImg = document.getElementById("lightboxImg");
    if (heroGif && heroGif.getAttribute("src") !== gifSrc) {
      heroGif.setAttribute("src", gifSrc);
      heroGif.setAttribute("alt", gifAlt);
    }
    if (lightboxImg && lightboxImg.getAttribute("src") !== gifSrc) {
      lightboxImg.setAttribute("src", gifSrc);
      lightboxImg.setAttribute("alt", gifAlt);
    }
  }

  function initLanguageToggle() {
    applyTranslations(currentLang);
    const toggleBtn = document.getElementById("langToggle");
    if (!toggleBtn) return;
    toggleBtn.addEventListener("click", () => {
      currentLang = currentLang === "zh-TW" ? "en-US" : "zh-TW";
      try {
        localStorage.setItem("deskcategory_lang", currentLang);
      } catch (_) {
        // Ignore storage errors
      }
      applyTranslations(currentLang);
    });
  }

  function initDemoLightbox() {
    const heroGif = document.getElementById("heroDemoGif");
    const lightbox = document.getElementById("gifLightbox");
    const closeBtn = document.getElementById("lightboxClose");
    if (!heroGif || !lightbox) return;

    const closeLightbox = () => {
      lightbox.hidden = true;
    };

    heroGif.addEventListener("click", () => {
      lightbox.hidden = false;
    });
    if (closeBtn) {
      closeBtn.addEventListener("click", closeLightbox);
    }
    lightbox.addEventListener("click", (e) => {
      if (e.target === lightbox) closeLightbox();
    });
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && !lightbox.hidden) closeLightbox();
    });
  }

  async function hydrateLatestReleaseLinks() {
    const apiUrl = `https://api.github.com/repos/${REPO_OWNER}/${REPO_NAME}/releases/latest`;
    try {
      const res = await fetch(apiUrl, { headers: { Accept: "application/vnd.github+json" } });
      if (!res.ok) return;
      const data = await res.json();

      if (typeof data.tag_name === "string" && /^v\d+\.\d+\.\d+$/.test(data.tag_name)) {
        const badge = document.getElementById("releaseVersionBadge");
        if (badge) badge.textContent = data.tag_name;
      }

      if (!Array.isArray(data.assets)) return;

      const msiAsset = data.assets.find(
        (a) =>
          typeof a.name === "string" &&
          a.name.endsWith(".msi") &&
          typeof a.browser_download_url === "string" &&
          a.browser_download_url.startsWith(ALLOWED_DOWNLOAD_PREFIX)
      );
      const zipAsset = data.assets.find(
        (a) =>
          typeof a.name === "string" &&
          a.name.endsWith("-portable.zip") &&
          typeof a.browser_download_url === "string" &&
          a.browser_download_url.startsWith(ALLOWED_DOWNLOAD_PREFIX)
      );

      if (msiAsset) {
        const msiBtn = document.getElementById("downloadMsiBtn");
        if (msiBtn) msiBtn.href = msiAsset.browser_download_url;
      }
      if (zipAsset) {
        const zipBtn = document.getElementById("downloadZipBtn");
        if (zipBtn) zipBtn.href = zipAsset.browser_download_url;
      }
    } catch (_) {
      // Keep default /releases/latest fallback links on network/rate-limit failure
    }
  }

  document.addEventListener("DOMContentLoaded", () => {
    initLanguageToggle();
    initDemoLightbox();
    hydrateLatestReleaseLinks();
  });
})();
