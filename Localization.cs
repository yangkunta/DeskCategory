using System;
using System.Collections.Generic;

namespace DeskCategory
{
    public class LanguageOption
    {
        public string Code { get; set; }
        public string DisplayName { get; set; }
    }

    public static class Loc
    {
        private static string currentLanguage = "zh-TW";
        private static readonly Dictionary<string, string> ZhTw = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> EnUs = new Dictionary<string, string>(StringComparer.Ordinal);

        static Loc()
        {
            InitZhTw();
            InitEnUs();
        }

        public static string CurrentLanguage
        {
            get { return currentLanguage; }
        }

        public static string NormalizeLanguageCode(string code)
        {
            if (!string.IsNullOrWhiteSpace(code) &&
                code.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                return "en-US";
            }
            return "zh-TW";
        }

        public static void SetLanguage(string code)
        {
            currentLanguage = NormalizeLanguageCode(code);
        }

        public static List<LanguageOption> GetSupportedLanguages()
        {
            var list = new List<LanguageOption>();
            list.Add(new LanguageOption { Code = "zh-TW", DisplayName = "繁體中文 (Traditional Chinese)" });
            list.Add(new LanguageOption { Code = "en-US", DisplayName = "English" });
            return list;
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            Dictionary<string, string> table = currentLanguage == "en-US" ? EnUs : ZhTw;
            string val;
            if (table.TryGetValue(key, out val)) return val;
            if (ZhTw.TryGetValue(key, out val)) return val;
            return key;
        }

        public static string Tf(string key, params object[] args)
        {
            string fmt = T(key);
            try
            {
                return string.Format(fmt, args);
            }
            catch
            {
                return fmt;
            }
        }

        private static void InitZhTw()
        {
            // App & Common
            ZhTw["app.name"] = "DeskCategory";
            ZhTw["app.title"] = "DeskCategory 桌類";
            ZhTw["app.already_running"] = "DeskCategory 桌面分類整理工具已經在背景執行中！\n請在右下角系統匣找到圖示進行操作。";
            ZhTw["app.fatal_error"] = "DeskCategory 發生未預期錯誤，已將紀錄儲存至：\n{0}\n\n若原生桌面圖示曾被隱藏，已自動協助恢復顯示。";
            ZhTw["common.ok"] = "確定";
            ZhTw["common.cancel"] = "取消";
            ZhTw["common.close"] = "關閉";
            ZhTw["common.apply_save"] = "套用並儲存";
            ZhTw["common.browse"] = "選擇...";
            ZhTw["common.unnamed"] = "未命名分類";
            ZhTw["common.new_category_default"] = "新分類";
            ZhTw["common.new_category_fmt"] = "新分類 {0}";
            ZhTw["common.tip_title"] = "DeskCategory 提示";

            // Themes
            ZhTw["theme.midnight"] = "午夜深藍（深色）";
            ZhTw["theme.arctic"] = "極光灰藍（深色）";
            ZhTw["theme.violet"] = "暮光紫韻（深色）";
            ZhTw["theme.snow"] = "簡約雪白（淺色）";
            ZhTw["theme.milktea"] = "莫蘭迪奶茶（淺色）";
            ZhTw["theme.sakura"] = "櫻花粉霧（淺色）";

            // Default Auto Rules
            ZhTw["rule.apps"] = "應用程式與捷徑";
            ZhTw["rule.docs"] = "文件與報表";
            ZhTw["rule.folders"] = "資料夾";
            ZhTw["rule.media"] = "圖片與影音";
            ZhTw["rule.archives"] = "壓縮與其他";

            // System Desktop Items
            ZhTw["sys.this_pc"] = "本機";
            ZhTw["sys.recycle_bin"] = "資源回收筒";
            ZhTw["sys.user_files"] = "使用者檔案";
            ZhTw["sys.network"] = "網路";
            ZhTw["sys.control_panel"] = "控制台";

            // Config / Security messages
            ZhTw["cfg.invalid_format"] = "設定檔格式無效。";
            ZhTw["cfg.too_large"] = "設定檔超過 10 MB 大小上限，已拒絕載入。";
            ZhTw["cfg.corrupt_backup"] = "設定檔讀取失敗，已備份損毀檔案至：\n{0}";
            ZhTw["cfg.save_failed"] = "無法儲存設定檔：{0}";
            ZhTw["cfg.public_desktop_admin"] = "「{0}」位於系統公用桌面且需要系統管理員權限才能移出，已先以捷徑連結加入分類框。";
            ZhTw["cfg.move_failed"] = "無法移出桌面項目「{0}」：{1}，已先以連結加入分類框。";
            ZhTw["cfg.restore_failed"] = "無法將項目「{0}」還原至桌面，仍保留於分類框內以避免遺失。";
            ZhTw["group.restore_locked_abort"] = "有 {0} 個收納項目因檔案正在使用中或權限不足而無法還原至桌面，已保留於原分類框內以免遺失。請關閉相關程式後再試。";
            ZhTw["settings.snap_locked_recovery_group"] = "無法還原項目（還原前保留）";
            ZhTw["cfg.reparse_not_moved"] = "「{0}」為符號連結或雲端佔位檔案，無法直接搬離桌面。";
            ZhTw["cfg.unmovable_desktop_confirm"] = "{0}\n\n是否改為「僅建立連結」加入分類框？（原檔案將保留於 Windows 桌面）";
            ZhTw["cfg.unsafe_path_blocked"] = "基於安全性考量，已阻擋不安全的網路路徑或未受允許的項目：\n{0}";

            // Group Window
            ZhTw["group.folder_badge"] = "資料夾連結";
            ZhTw["group.tip.search"] = "搜尋此分類項目";
            ZhTw["group.tip.sort"] = "排序方式";
            ZhTw["group.tip.rollup"] = "捲起 / 展開分類框";
            ZhTw["group.tip.pin_open"] = "已釘選展開（點擊捲起分類框）";
            ZhTw["group.tip.unpinned"] = "已捲起未釘選（點擊展開分類框）";
            ZhTw["group.tip.locked"] = "已鎖定版面與項目（禁止移動、縮放與增刪）";
            ZhTw["group.tip.menu"] = "分類框設定與功能";
            ZhTw["group.tip.back"] = "返回上一層資料夾";
            ZhTw["group.empty.virtual"] = "拖曳捷徑、檔案、資料夾或系統圖示到此處\n（或點擊右鍵選擇「加入檔案」）";
            ZhTw["group.empty.folder"] = "此資料夾目前為空";
            ZhTw["group.empty.search"] = "沒有符合搜尋條件的項目";
            ZhTw["group.folder_missing"] = "找不到資料夾：\n{0}";
            ZhTw["group.tooltip.file"] = "{0}\n路徑：{1}\n大小：{2:N0} KB\n修改時間：{3:yyyy-MM-dd HH:mm}";
            ZhTw["group.tooltip.other"] = "{0}\n路徑：{1}";
            ZhTw["group.open_failed"] = "無法開啟項目：\n{0}";
            ZhTw["group.file_op_failed"] = "操作檔案失敗：\n{0}";
            ZhTw["group.copy_clipboard_failed"] = "無法寫入剪貼簿（可能正被其他程式佔用）。";

            // Group Sort Menu
            ZhTw["sort.manual"] = "手動拖曳排序";
            ZhTw["sort.name"] = "依名稱排序";
            ZhTw["sort.type"] = "依檔案類型排序";
            ZhTw["sort.date"] = "依修改時間排序";
            ZhTw["sort.size"] = "依檔案大小排序";
            ZhTw["sort.desc"] = "降冪排列 (由大到小 / Z→A)";

            // Group Context Menu
            ZhTw["gmenu.add_files"] = "＋ 加入檔案或捷徑...";
            ZhTw["gmenu.add_folder"] = "📁 加入資料夾...";
            ZhTw["gmenu.add_sys"] = "🖥 加入桌面系統項目";
            ZhTw["gmenu.open_folder_explorer"] = "在檔案總管中開啟連結資料夾";
            ZhTw["gmenu.rename"] = "重新命名分類框...";
            ZhTw["gmenu.rename_title"] = "重新命名分類框";
            ZhTw["gmenu.rename_prompt"] = "請輸入新的分類名稱：";
            ZhTw["gmenu.style"] = "外觀與檢視設定（主題 / 顏色 / 透明度）...";
            ZhTw["gmenu.rollup"] = "捲起此分類框";
            ZhTw["gmenu.expand"] = "展開此分類框";
            ZhTw["gmenu.lock"] = "鎖定版面與項目（防止誤移動、縮放或增刪）";
            ZhTw["gmenu.new_virtual"] = "新增另一個虛擬分類框";
            ZhTw["gmenu.new_folder"] = "新增資料夾連結...";
            ZhTw["gmenu.remove"] = "✖ 移除此分類框";
            ZhTw["gmenu.remove_confirm_title"] = "確認移除";
            ZhTw["gmenu.remove_confirm_stored"] = "確定要移除分類框「{0}」嗎？\n（此分類框中有 {1} 個從桌面移入的項目，移除後將自動還原回 Windows 桌面）";
            ZhTw["gmenu.remove_confirm_virtual"] = "確定要移除分類框「{0}」嗎？\n（虛擬分類僅移除框體與清單，不會刪除電腦中的原始檔案）";
            ZhTw["gmenu.remove_confirm_folder"] = "確定要關閉資料夾連結「{0}」嗎？\n（不會刪除實體資料夾內容）";

            // Item Context Menu
            ZhTw["imenu.open"] = "開啟";
            ZhTw["imenu.empty_bin"] = "清空資源回收筒";
            ZhTw["imenu.run_admin"] = "以系統管理員身分執行";
            ZhTw["imenu.run_admin_failed"] = "無法執行：{0}";
            ZhTw["imenu.open_in_explorer"] = "在檔案總管中開啟";
            ZhTw["imenu.open_location"] = "開啟檔案所在位置";
            ZhTw["imenu.rename"] = "重新命名...";
            ZhTw["imenu.copy_path"] = "複製完整路徑";
            ZhTw["imenu.properties"] = "內容 (Windows 屬性)";
            ZhTw["imenu.remove_restore"] = "從分類框移出（還原回桌面）";
            ZhTw["imenu.remove_keep"] = "從此分類框移出（保留原檔）";
            ZhTw["imenu.trash"] = "刪除至資源回收筒";
            ZhTw["imenu.trash_confirm_title"] = "確認移至資源回收筒";
            ZhTw["imenu.trash_confirm_msg"] = "確定要將「{0}」移至資源回收筒嗎？\n路徑：{1}";
            ZhTw["imenu.trash_failed"] = "無法移至資源回收筒：{0}";

            // Rename & File Pickers
            ZhTw["rename.virtual_title"] = "重新命名項目顯示名稱";
            ZhTw["rename.virtual_prompt"] = "輸入在此分類框顯示的名稱（不會更動原檔案）：";
            ZhTw["rename.folder_title"] = "重新命名實體檔案/資料夾";
            ZhTw["rename.folder_prompt"] = "請輸入新的檔案或資料夾名稱：";
            ZhTw["rename.invalid_name"] = "檔案名稱不可包含路徑符號（\\ / : * ? \" < > |）或為「.」「..」。";
            ZhTw["rename.failed"] = "重新命名失敗：\n{0}";
            ZhTw["picker.files_title"] = "選擇要放入分類框的捷徑或檔案";
            ZhTw["picker.files_filter"] = "所有檔案 (*.*)|*.*";
            ZhTw["picker.folder_desc"] = "選擇要放入分類框的資料夾";

            // Group Style Dialog
            ZhTw["style.title"] = "分類框樣式與屬性設定";
            ZhTw["style.label_title"] = "分類框標題：";
            ZhTw["style.label_mode"] = "分類框模式：";
            ZhTw["style.mode_virtual"] = "虛擬分類（僅收納捷徑或建立連結）";
            ZhTw["style.mode_folder"] = "資料夾連結（同步實體資料夾）";
            ZhTw["style.custom_check"] = "為此分類框單獨自訂外觀樣式（未勾選則套用全域樣式）";
            ZhTw["style.presets_label"] = "快速套用流行配色主題：";
            ZhTw["style.header_color"] = "標題列顏色（Hex）：";
            ZhTw["style.body_color"] = "框內底色（Hex）：";
            ZhTw["style.opacity"] = "背景不透明度：";
            ZhTw["style.font_size"] = "項目文字大小：";
            ZhTw["style.view_mode"] = "檢視模式：";
            ZhTw["style.reset_global"] = "重設為全域樣式";
            ZhTw["style.invalid_folder"] = "請選擇有效的本機資料夾路徑（不支援網路 UNC 路徑）。";

            // View Modes
            ZhTw["view.large"] = "大圖示 (48×48)";
            ZhTw["view.medium"] = "中圖示 (36×36)";
            ZhTw["view.small"] = "小圖示 (24×24)";
            ZhTw["view.compact"] = "精簡清單";

            // Import Desktop Wizard
            ZhTw["import.title"] = "匯入桌面現有項目（智慧自動分類精靈）";
            ZhTw["import.detected_fmt"] = "在您的 Windows 桌面共偵測到 {0} 個捷徑/檔案/資料夾/系統項目：";
            ZhTw["import.subtitle"] = "系統已依副檔名規則自動分組，請勾選要建立的桌面分類框：";
            ZhTw["import.empty"] = "目前桌面上沒有可匯入的項目。";
            ZhTw["import.group_fmt"] = "{0}（{1} 個項目）";
            ZhTw["import.more_fmt"] = " ...等 {0} 項";
            ZhTw["import.move_items"] = "將原桌面的項目移入分類框（原桌面位置不再重複顯示，移出分類框時會自動還原）";
            ZhTw["import.hide_native"] = "匯入完成後，隱藏剩餘的 Windows 原生桌面圖示";
            ZhTw["import.create_btn"] = "建立分類框";

            // Settings Window
            ZhTw["settings.title"] = "DeskCategory 偏好設定與管理";
            ZhTw["settings.tab.general"] = "一般與系統";
            ZhTw["settings.tab.appearance"] = "外觀與主題";
            ZhTw["settings.tab.gestures"] = "手勢與快捷鍵";
            ZhTw["settings.tab.rules"] = "智慧分類規則";
            ZhTw["settings.tab.snapshots"] = "佈局快照與備份";

            ZhTw["settings.language"] = "介面語言 / Language：";
            ZhTw["settings.autostart"] = "Windows 開機時自動啟動 DeskCategory";
            ZhTw["settings.hide_native"] = "隱藏 Windows 原生桌面圖示";
            ZhTw["settings.restore_on_exit"] = "結束 DeskCategory 時自動恢復顯示 Windows 原生桌面圖示";
            ZhTw["settings.lock_layout"] = "鎖定桌面版面與分類項目（禁止移動、縮放與增刪項目）";
            ZhTw["settings.snap_grid"] = "拖曳時自動對齊桌面格線（{0}px）";
            ZhTw["settings.snap_groups"] = "拖曳時自動貼齊相鄰分類框邊緣";
            ZhTw["settings.monitor_desktop"] = "自動監控桌面新增檔案（新下載或儲存到桌面的項目自動歸類到對應分類框）";
            ZhTw["settings.auto_check_updates"] = "啟動時自動檢查版本更新（每 24 小時最多一次）";
            ZhTw["settings.check_updates_btn"] = "立即檢查更新";
            ZhTw["settings.version_fmt"] = "目前版本：v{0}（{1}）";
            ZhTw["settings.create_shortcut"] = "建立桌面捷徑";
            ZhTw["settings.create_shortcut_hint"] = "在桌面建立含圖示的 DeskCategory 啟動捷徑";
            ZhTw["settings.shortcut_created"] = "已在桌面建立捷徑：\n{0}";
            ZhTw["settings.shortcut_failed"] = "建立桌面捷徑失敗：{0}";

            ZhTw["settings.presets_label"] = "流行配色組合主題（點擊一鍵套用）：";
            ZhTw["settings.base_theme"] = "基礎明暗模式：";
            ZhTw["settings.dark_default"] = "深色預設";
            ZhTw["settings.light_default"] = "淺色預設";
            ZhTw["settings.enable_blur"] = "啟用 Windows 背景模糊特效";
            ZhTw["settings.global_header_color"] = "全域標題列預設顏色：";
            ZhTw["settings.global_body_color"] = "全域框內底色（Hex）：";
            ZhTw["settings.global_opacity"] = "全域背景不透明度：";
            ZhTw["settings.global_font"] = "全域預設字體大小：";
            ZhTw["settings.global_view"] = "全域預設檢視模式：";

            ZhTw["settings.hover_unroll"] = "捲起後滑鼠移入自動展開（移開後自動收合）";
            ZhTw["settings.dblclick_toggle"] = "雙擊桌面空白處快速隱藏 / 顯示所有分類框";
            ZhTw["settings.drag_create"] = "在桌面空白處按住滑鼠左鍵拖曳虛線建立新分類框（自動納入框內桌面項目）";
            ZhTw["settings.hotkeys_title"] = "全域快捷鍵設定：";
            ZhTw["settings.hotkey_search"] = "全域快速搜尋視窗快捷鍵：";
            ZhTw["settings.hotkey_new"] = "新增分類框快捷鍵（例如 Ctrl+Alt+N）：";
            ZhTw["settings.hotkey_toggle"] = "隱藏 / 顯示全部分類框快捷鍵（例如 Ctrl+Alt+H）：";

            ZhTw["settings.rules_hint"] = "「匯入桌面項目」或「自動監控桌面新檔案」時，會依下列規則順序自動分類：";
            ZhTw["settings.rule_folder_badge"] = "[配對所有資料夾]";
            ZhTw["settings.rule_fmt"] = "{0}  ({1})  — 副檔名：{2}";
            ZhTw["settings.rule_add_btn"] = "＋ 新增規則...";
            ZhTw["settings.rule_del_btn"] = "刪除選取規則";
            ZhTw["settings.rule_reset_btn"] = "恢復預設規則";
            ZhTw["settings.rule_add_title"] = "新增智慧分類規則";
            ZhTw["settings.rule_add_name_prompt"] = "分類名稱（例如：程式碼與腳本）：";
            ZhTw["settings.rule_add_ext_title"] = "輸入副檔名";
            ZhTw["settings.rule_add_ext_prompt"] = "請輸入副檔名清單（以逗號分隔，例如 .cs,.py,.js,.json）：";

            ZhTw["settings.display_sig"] = "目前螢幕配置簽章：";
            ZhTw["settings.snap_save_btn"] = "📸 儲存目前佈局快照";
            ZhTw["settings.snap_restore_btn"] = "還原選取快照";
            ZhTw["settings.snap_del_btn"] = "刪除快照";
            ZhTw["settings.snap_name_title"] = "儲存佈局快照";
            ZhTw["settings.snap_name_prompt"] = "請為此佈局快照命名：";
            ZhTw["settings.snap_prefix"] = "我的佈局 ";
            ZhTw["settings.snap_item_fmt"] = "{0}  —  {1}  ({2} 個框 | {3})";
            ZhTw["settings.snap_item_full_fmt"] = "{0}  —  {1}  ({2} 個框 / {3} 項 | {4})";
            ZhTw["settings.snap_select_first"] = "請先從清單中選取一個佈局快照。";
            ZhTw["settings.snap_confirm_title"] = "確認還原佈局快照";
            ZhTw["settings.snap_confirm_msg"] = "確定要還原佈局快照「{0}」嗎？\n\n⚠️ 若目前桌面佈局尚未備份，請先按「📸 儲存佈局快照」備份後再進行還原。\n\n還原運作機制說明：\n• 分類框結構、位置大小、捲起狀態、外觀樣式與框內項目順序將恢復至快照當下狀態。\n• 快照後才新增進分類框的桌面檔案，會安全還原回 Windows 桌面（一般檔案連結僅移出分類框，不刪除原檔）。\n• 快照內曾移回桌面的檔案會自動重新收納回分類框；已從磁碟刪除找不到的項目則會自動略過並回報數量。\n• 資料夾連結僅還原框體與路徑，不會異動實體資料夾內的檔案。";
            ZhTw["settings.snap_restored"] = "已還原佈局快照「{0}」（套用 {1} 個分類框）。";
            ZhTw["settings.snap_restored_full"] = "已還原佈局快照「{0}」（{1} 個分類框，共 {2} 個項目）。";
            ZhTw["settings.snap_restored_full_notes"] = "已還原佈局快照「{0}」（{1} 個分類框，共 {2} 個項目）。\n• 略過已不存在的檔案：{3} 項\n• 還原回桌面失敗（檔案可能被鎖定）：{4} 項";
            ZhTw["settings.snap_no_match"] = "快照「{0}」中沒有符合目前分類框的項目（原分類框可能已被刪除或重建）。";
            ZhTw["settings.export_btn"] = "匯出設定 JSON...";
            ZhTw["settings.import_btn"] = "從 JSON 還原設定...";
            ZhTw["settings.open_cfg_btn"] = "開啟設定資料夾";
            ZhTw["settings.restore_all_btn"] = "還原所有收納回桌面";
            ZhTw["settings.restore_all_confirm_title"] = "確認還原";
            ZhTw["settings.restore_all_confirm_msg"] = "確定要將所有分類框內從桌面移入的項目還原回 Windows 桌面嗎？";
            ZhTw["settings.restore_all_done"] = "已將 {0} 個桌面項目還原回 Windows 桌面。";

            // Quick Search
            ZhTw["search.title"] = "DeskCategory 快速搜尋";
            ZhTw["search.status"] = "輸入關鍵字搜尋全部分類項目  |  Enter 開啟  |  Ctrl+Enter 開啟位置  |  Esc 關閉";
            ZhTw["search.open_failed"] = "無法開啟項目：{0}";

            // Help Guide
            ZhTw["help.title"] = "DeskCategory — 使用說明與快速入門";
            ZhTw["help.heading"] = "歡迎使用 DeskCategory（桌面分類整理工具）";
            ZhTw["help.subheading"] = "讓您的 Windows 桌面保持整潔、直覺好找，同時保有隨時還原的安全彈性。";
            ZhTw["help.s1.title"] = "1. 建立與整理分類框";
            ZhTw["help.s1.body"] = "• 左鍵拖曳桌面空白處：按住滑鼠左鍵在桌面空白處拖出虛線矩形，放開後即可建立新分類框，並自動將虛線框內的桌面捷徑、檔案、資料夾與系統項目移入。\n• 系統匣快速建立：在右下角圖示按右鍵，可隨時新增「虛擬分類框」、「資料夾連結」或執行「匯入目前桌面項目（智慧分類）」。";
            ZhTw["help.s2.title"] = "2. 拖曳移入、移出與安全還原（支援系統項目）";
            ZhTw["help.s2.body"] = "• 從桌面拖入分類框：桌面上的捷徑、檔案、資料夾，以及系統項目（本機、資源回收筒、使用者檔案、網路、控制台）皆可加入分類框，原桌面位置不再重複佔位。\n• 拖出分類框 / 右鍵移出 / 刪除分類框：將項目拖到分類框外、右鍵「從分類框移出」或刪除整個分類框時，原桌面收納項目會自動還原回桌面。";
            ZhTw["help.s3.title"] = "3. 常用滑鼠手勢與全域快捷鍵";
            ZhTw["help.s3.body"] = "• 雙擊桌面空白處：快速隱藏 / 顯示所有桌面分類框。\n• 雙擊分類框標題列：捲起 / 展開分類框；開啟「滑鼠移入自動展開」後，滑鼠停在捲起的標題列即可暫時展開。\n• 快捷鍵：Alt+Space 全域快速搜尋  |  Ctrl+Alt+N 新增分類框  |  Ctrl+Alt+H 隱藏或顯示全部。";
            ZhTw["help.s4.title"] = "4. 外觀主題、多語系與備份還原";
            ZhTw["help.s4.body"] = "• 支援繁體中文與英文介面切換，提供 6 組精選流行配色（深淺各半），並可獨立自訂標題列顏色、框內底色與背景不透明度（預設 95%）。\n• 於「偏好設定 → 佈局快照與備份」可建立多組桌面佈局快照、匯出/匯入 JSON 設定檔，或一鍵還原所有收納項目。";
            ZhTw["help.dont_show"] = "下次啟動時不再顯示此使用說明";
            ZhTw["help.start_btn"] = "開始使用";
            ZhTw["sponsor.btn"] = "請我喝珍奶！";

            // Tray & Manager
            ZhTw["tray.tooltip"] = "DeskCategory 桌面分類整理工具";
            ZhTw["tray.new_virtual"] = "＋ 新增虛擬分類框";
            ZhTw["tray.new_folder"] = "📁 新增資料夾連結...";
            ZhTw["tray.quick_search"] = "🔍 全域快速搜尋 ({0})";
            ZhTw["tray.hide_groups"] = "👁 隱藏所有分類框";
            ZhTw["tray.show_groups"] = "👁 顯示所有分類框";
            ZhTw["tray.lock_layout"] = "🔒 鎖定版面與項目（防誤改）";
            ZhTw["tray.hide_native"] = "🖥 隱藏 Windows 原生桌面圖示";
            ZhTw["tray.import_wizard"] = "✨ 匯入目前桌面項目（智慧分類）...";
            ZhTw["tray.save_snapshot"] = "📸 儲存目前佈局快照...";
            ZhTw["tray.language"] = "🌐 介面語言 (Language)";
            ZhTw["tray.settings"] = "⚙ 偏好設定...";
            ZhTw["tray.help"] = "📖 使用說明...";
            ZhTw["tray.check_updates"] = "🔄 檢查更新...";
            ZhTw["tray.exit"] = "結束 DeskCategory";

            ZhTw["drag.create_with_count"] = "＋ 在此建立新分類框（自動移入 {0} 個桌面項目）";
            ZhTw["drag.create_empty"] = "＋ 在此建立空白分類框";
            ZhTw["drag.create_folder"] = "📁 在此建立資料夾連結...";
            ZhTw["drag.new_title"] = "新增桌面分類框";
            ZhTw["drag.new_prompt"] = "請輸入分類名稱：";
            ZhTw["folder.browse_desc"] = "選擇要連結到桌面「資料夾連結」的本機實體資料夾";
            ZhTw["new_virtual.title"] = "新增虛擬分類框";
            ZhTw["new_virtual.prompt"] = "請輸入分類名稱：";
            ZhTw["snapshot.default_prefix"] = "我的佈局 ";
            ZhTw["export.title"] = "匯出 DeskCategory 設定備份";
            ZhTw["export.filter"] = "JSON 設定檔 (*.json)|*.json";
            ZhTw["export.success"] = "已成功匯出設定至：\n{0}";
            ZhTw["export.failed"] = "匯出失敗：{0}";
            ZhTw["import_cfg.title"] = "從 JSON 還原 DeskCategory 設定";
            ZhTw["import_cfg.success"] = "已成功匯入偏好設定！（您目前的桌面分類框與項目保持不變）";
            ZhTw["import_cfg.failed"] = "還原設定失敗：{0}";
            ZhTw["import_snap.title"] = "匯入佈局快照選項";
            ZhTw["import_snap.prompt"] = "此設定檔包含 {0} 筆佈局快照紀錄（本次匯入僅套用偏好設定，不會更動您目前的桌面分類框與項目）。\n請選擇如何處理佈局快照紀錄：";
            ZhTw["import_snap.overwrite"] = "覆蓋目前的佈局快照紀錄";
            ZhTw["import_snap.append"] = "不覆蓋，僅附加匯入的佈局快照紀錄";
            ZhTw["import_snap.confirm_btn"] = "是";
            ZhTw["import_snap.cancel_btn"] = "取消";

            // Updates
            ZhTw["update.title"] = "DeskCategory 版本更新";
            ZhTw["update.available_heading"] = "發現新版本 v{0}";
            ZhTw["update.version_fmt"] = "目前版本：v{0}   →   最新版本：v{1}";
            ZhTw["update.notes_label"] = "更新內容：";
            ZhTw["update.notes_empty"] = "（此版本未提供額外更新說明）";
            ZhTw["update.btn_install"] = "一鍵下載並更新 (.msi)";
            ZhTw["update.btn_open_page"] = "開啟 GitHub 下載頁";
            ZhTw["update.btn_later"] = "稍後提醒";
            ZhTw["update.up_to_date"] = "您目前使用的已是最新版本（v{0}）。";
            ZhTw["update.no_release"] = "GitHub 尚未發佈任何正式版本（目前版本 v{0}）。";
            ZhTw["update.check_failed"] = "檢查更新失敗：{0}";
            ZhTw["update.downloading"] = "正在下載安裝程式... {0}%";
            ZhTw["update.verifying"] = "正在驗證 SHA-256 檔案雜湊...";
            ZhTw["update.missing_checksum"] = "此版本缺少 SHA256SUMS.txt 校驗檔，為確保安全已中止自動安裝，請改點「開啟 GitHub 下載頁」手動下載。";
            ZhTw["update.hash_mismatch"] = "檔案 SHA-256 驗證失敗，已刪除下載檔案。請改由 GitHub 頁面手動確認。";
            ZhTw["update.signature_invalid"] = "下載的安裝程式數位簽章驗證失敗或與官方發行者不符，為安全起見已中止安裝。";
            ZhTw["update.download_failed"] = "下載更新失敗：{0}";
            ZhTw["update.launching"] = "驗證通過！正在啟動安裝程式並關閉目前視窗...";
            ZhTw["update.no_msi_hint"] = "此版本未包含 .msi 安裝檔，請點擊「開啟 GitHub 下載頁」下載。";
        }

        private static void InitEnUs()
        {
            // App & Common
            EnUs["app.name"] = "DeskCategory";
            EnUs["app.title"] = "DeskCategory";
            EnUs["app.already_running"] = "DeskCategory is already running in the background!\nCheck the system tray icon at the bottom-right to manage it.";
            EnUs["app.fatal_error"] = "DeskCategory encountered an unexpected error. A log has been saved to:\n{0}\n\nAny hidden native desktop icons have been restored.";
            EnUs["common.ok"] = "OK";
            EnUs["common.cancel"] = "Cancel";
            EnUs["common.close"] = "Close";
            EnUs["common.apply_save"] = "Apply & Save";
            EnUs["common.browse"] = "Browse...";
            EnUs["common.unnamed"] = "Untitled";
            EnUs["common.new_category_default"] = "New Group";
            EnUs["common.new_category_fmt"] = "New Group {0}";
            EnUs["common.tip_title"] = "DeskCategory";

            // Themes
            EnUs["theme.midnight"] = "Midnight Blue (Dark)";
            EnUs["theme.arctic"] = "Arctic Slate (Dark)";
            EnUs["theme.violet"] = "Midnight Violet (Dark)";
            EnUs["theme.snow"] = "Minimal Snow (Light)";
            EnUs["theme.milktea"] = "Morandi Latte (Light)";
            EnUs["theme.sakura"] = "Sakura Mist (Light)";

            // Default Auto Rules
            EnUs["rule.apps"] = "Apps & Shortcuts";
            EnUs["rule.docs"] = "Documents & Reports";
            EnUs["rule.folders"] = "Folders";
            EnUs["rule.media"] = "Images & Media";
            EnUs["rule.archives"] = "Archives & Others";

            // System Desktop Items
            EnUs["sys.this_pc"] = "This PC";
            EnUs["sys.recycle_bin"] = "Recycle Bin";
            EnUs["sys.user_files"] = "User Files";
            EnUs["sys.network"] = "Network";
            EnUs["sys.control_panel"] = "Control Panel";

            // Config / Security messages
            EnUs["cfg.invalid_format"] = "Invalid configuration file format.";
            EnUs["cfg.too_large"] = "Configuration file exceeds the 10 MB limit and was rejected.";
            EnUs["cfg.corrupt_backup"] = "Failed to load configuration. A backup of the corrupted file was saved to:\n{0}";
            EnUs["cfg.save_failed"] = "Failed to save configuration: {0}";
            EnUs["cfg.public_desktop_admin"] = "\"{0}\" is on the Public Desktop and requires administrator rights to move. Added as a shortcut reference instead.";
            EnUs["cfg.move_failed"] = "Could not move desktop item \"{0}\": {1}. Added as a shortcut reference instead.";
            EnUs["cfg.restore_failed"] = "Could not restore \"{0}\" back to Desktop. Kept in group to avoid data loss.";
            EnUs["group.restore_locked_abort"] = "{0} managed item(s) could not be restored to Desktop (file may be locked or require elevation) and were kept in the group to prevent data loss.";
            EnUs["settings.snap_locked_recovery_group"] = "Unrestored Items (Preserved)";
            EnUs["cfg.reparse_not_moved"] = "\"{0}\" is a symbolic link or cloud placeholder and cannot be moved off Desktop.";
            EnUs["cfg.unmovable_desktop_confirm"] = "{0}\n\nAdd it to the group as a link only? (The original file will remain on your Windows Desktop.)";
            EnUs["cfg.unsafe_path_blocked"] = "Blocked an unsafe network path or disallowed item for security:\n{0}";

            // Group Window
            EnUs["group.folder_badge"] = "Linked";
            EnUs["group.tip.search"] = "Search in this group";
            EnUs["group.tip.sort"] = "Sort items";
            EnUs["group.tip.rollup"] = "Roll up / Expand";
            EnUs["group.tip.pin_open"] = "Pinned open (click to roll up)";
            EnUs["group.tip.unpinned"] = "Unpinned / rolled up (click to expand)";
            EnUs["group.tip.locked"] = "Layout and items locked (move, resize, add/remove disabled)";
            EnUs["group.tip.menu"] = "Group settings & actions";
            EnUs["group.tip.back"] = "Back to parent folder";
            EnUs["group.empty.virtual"] = "Drag shortcuts, files, folders, or system icons here\n(or right-click and choose \"Add Files\")";
            EnUs["group.empty.folder"] = "This folder is empty";
            EnUs["group.empty.search"] = "No matching items found";
            EnUs["group.folder_missing"] = "Folder not found:\n{0}";
            EnUs["group.tooltip.file"] = "{0}\nPath: {1}\nSize: {2:N0} KB\nModified: {3:yyyy-MM-dd HH:mm}";
            EnUs["group.tooltip.other"] = "{0}\nPath: {1}";
            EnUs["group.open_failed"] = "Unable to open item:\n{0}";
            EnUs["group.file_op_failed"] = "File operation failed:\n{0}";
            EnUs["group.copy_clipboard_failed"] = "Could not access the system clipboard.";

            // Group Sort Menu
            EnUs["sort.manual"] = "Manual Order";
            EnUs["sort.name"] = "Sort by Name";
            EnUs["sort.type"] = "Sort by Type";
            EnUs["sort.date"] = "Sort by Date Modified";
            EnUs["sort.size"] = "Sort by Size";
            EnUs["sort.desc"] = "Descending (Z→A / Largest first)";

            // Group Context Menu
            EnUs["gmenu.add_files"] = "+ Add Files or Shortcuts...";
            EnUs["gmenu.add_folder"] = "📁 Add Folder...";
            EnUs["gmenu.add_sys"] = "🖥 Add System Desktop Item";
            EnUs["gmenu.open_folder_explorer"] = "Open Linked Folder in Explorer";
            EnUs["gmenu.rename"] = "Rename Group...";
            EnUs["gmenu.rename_title"] = "Rename Group";
            EnUs["gmenu.rename_prompt"] = "Enter a new group name:";
            EnUs["gmenu.style"] = "Appearance & View Settings (Theme / Colors / Opacity)...";
            EnUs["gmenu.rollup"] = "Roll Up Group";
            EnUs["gmenu.expand"] = "Expand Group";
            EnUs["gmenu.lock"] = "Lock Layout & Items (Prevent move, resize, or edit)";
            EnUs["gmenu.new_virtual"] = "New Virtual Group";
            EnUs["gmenu.new_folder"] = "New Linked Folder...";
            EnUs["gmenu.remove"] = "✖ Remove This Group";
            EnUs["gmenu.remove_confirm_title"] = "Confirm Removal";
            EnUs["gmenu.remove_confirm_stored"] = "Remove group \"{0}\"?\n({1} item(s) moved from Desktop will be automatically restored to your Windows Desktop.)";
            EnUs["gmenu.remove_confirm_virtual"] = "Remove group \"{0}\"?\n(Virtual group removal only removes the container and never deletes original files.)";
            EnUs["gmenu.remove_confirm_folder"] = "Close Linked Folder \"{0}\"?\n(Files in the actual folder will NOT be deleted.)";

            // Item Context Menu
            EnUs["imenu.open"] = "Open";
            EnUs["imenu.empty_bin"] = "Empty Recycle Bin";
            EnUs["imenu.run_admin"] = "Run as Administrator";
            EnUs["imenu.run_admin_failed"] = "Unable to run: {0}";
            EnUs["imenu.open_in_explorer"] = "Open in File Explorer";
            EnUs["imenu.open_location"] = "Open File Location";
            EnUs["imenu.rename"] = "Rename...";
            EnUs["imenu.copy_path"] = "Copy Full Path";
            EnUs["imenu.properties"] = "Properties (Windows)";
            EnUs["imenu.remove_restore"] = "Remove from Group (Restore to Desktop)";
            EnUs["imenu.remove_keep"] = "Remove from Group (Keep Original)";
            EnUs["imenu.trash"] = "Delete to Recycle Bin";
            EnUs["imenu.trash_confirm_title"] = "Confirm Move to Recycle Bin";
            EnUs["imenu.trash_confirm_msg"] = "Move \"{0}\" to the Recycle Bin?\nPath: {1}";
            EnUs["imenu.trash_failed"] = "Failed to move to Recycle Bin: {0}";

            // Rename & File Pickers
            EnUs["rename.virtual_title"] = "Rename Display Label";
            EnUs["rename.virtual_prompt"] = "Enter the display name shown in this group (original file is untouched):";
            EnUs["rename.folder_title"] = "Rename File or Folder";
            EnUs["rename.folder_prompt"] = "Enter the new file or folder name:";
            EnUs["rename.invalid_name"] = "File name cannot contain path separators or invalid characters (\\ / : * ? \" < > |) or be \".\" / \"..\".";
            EnUs["rename.failed"] = "Rename failed:\n{0}";
            EnUs["picker.files_title"] = "Select shortcuts or files to add";
            EnUs["picker.files_filter"] = "All Files (*.*)|*.*";
            EnUs["picker.folder_desc"] = "Select a folder to add to this group";

            // Group Style Dialog
            EnUs["style.title"] = "Group Style & Properties";
            EnUs["style.label_title"] = "Group Title:";
            EnUs["style.label_mode"] = "Group Mode:";
            EnUs["style.mode_virtual"] = "Virtual Group (Organize links / desktop items)";
            EnUs["style.mode_folder"] = "Linked Folder (Live sync local folder)";
            EnUs["style.custom_check"] = "Customize appearance for this group (unchecked uses global theme)";
            EnUs["style.presets_label"] = "Quick Color Theme Presets:";
            EnUs["style.header_color"] = "Header Color (Hex):";
            EnUs["style.body_color"] = "Body Background Color (Hex):";
            EnUs["style.opacity"] = "Background Opacity:";
            EnUs["style.font_size"] = "Item Font Size:";
            EnUs["style.view_mode"] = "View Mode:";
            EnUs["style.reset_global"] = "Reset to Global Style";
            EnUs["style.invalid_folder"] = "Please select a valid local folder path (network UNC paths are not allowed).";

            // View Modes
            EnUs["view.large"] = "Large Icons (48×48)";
            EnUs["view.medium"] = "Medium Icons (36×36)";
            EnUs["view.small"] = "Small Icons (24×24)";
            EnUs["view.compact"] = "Compact List";

            // Import Desktop Wizard
            EnUs["import.title"] = "Import Desktop Items (Smart Auto-Categorize)";
            EnUs["import.detected_fmt"] = "Detected {0} shortcuts/files/folders/system items on your Windows Desktop:";
            EnUs["import.subtitle"] = "Items have been grouped automatically by rules. Select the groups to create:";
            EnUs["import.empty"] = "No desktop items found to import.";
            EnUs["import.group_fmt"] = "{0} ({1} items)";
            EnUs["import.more_fmt"] = " ...and {0} more";
            EnUs["import.move_items"] = "Move desktop items into groups (removes clutter from Desktop; restores if removed)";
            EnUs["import.hide_native"] = "Hide remaining native Windows desktop icons after import";
            EnUs["import.create_btn"] = "Create Groups";

            // Settings Window
            EnUs["settings.title"] = "DeskCategory Preferences & Management";
            EnUs["settings.tab.general"] = "General & System";
            EnUs["settings.tab.appearance"] = "Appearance & Themes";
            EnUs["settings.tab.gestures"] = "Gestures & Hotkeys";
            EnUs["settings.tab.rules"] = "Auto Rules";
            EnUs["settings.tab.snapshots"] = "Snapshots & Backup";

            EnUs["settings.language"] = "Interface Language:";
            EnUs["settings.autostart"] = "Start DeskCategory automatically with Windows";
            EnUs["settings.hide_native"] = "Hide native Windows desktop icons";
            EnUs["settings.restore_on_exit"] = "Automatically restore native desktop icons when exiting DeskCategory";
            EnUs["settings.lock_layout"] = "Lock desktop layout & group items (prevent moving, resizing, or adding/removing items)";
            EnUs["settings.snap_grid"] = "Snap to desktop grid when dragging ({0}px)";
            EnUs["settings.snap_groups"] = "Snap to adjacent group edges when dragging";
            EnUs["settings.monitor_desktop"] = "Auto-organize newly created desktop files using smart rules";
            EnUs["settings.auto_check_updates"] = "Automatically check for updates on startup (at most once every 24h)";
            EnUs["settings.check_updates_btn"] = "Check for Updates";
            EnUs["settings.version_fmt"] = "Current Version: v{0} ({1})";
            EnUs["settings.create_shortcut"] = "Create Desktop Shortcut";
            EnUs["settings.create_shortcut_hint"] = "Create a DeskCategory launcher shortcut with icon on Desktop";
            EnUs["settings.shortcut_created"] = "Desktop shortcut created:\n{0}";
            EnUs["settings.shortcut_failed"] = "Failed to create desktop shortcut: {0}";

            EnUs["settings.presets_label"] = "Curated Color Theme Presets (Click to apply):";
            EnUs["settings.base_theme"] = "Base Theme Mode:";
            EnUs["settings.dark_default"] = "Dark Default";
            EnUs["settings.light_default"] = "Light Default";
            EnUs["settings.enable_blur"] = "Enable Windows background blur effect";
            EnUs["settings.global_header_color"] = "Global Header Color (Hex):";
            EnUs["settings.global_body_color"] = "Global Body Background Color (Hex):";
            EnUs["settings.global_opacity"] = "Global Background Opacity:";
            EnUs["settings.global_font"] = "Global Item Font Size:";
            EnUs["settings.global_view"] = "Global Default View Mode:";

            EnUs["settings.hover_unroll"] = "Hover over rolled-up header to peek (auto-collapse on leave)";
            EnUs["settings.dblclick_toggle"] = "Double-click blank desktop to hide / show all groups";
            EnUs["settings.drag_create"] = "Left-drag on blank desktop to draw a box and create a new group";
            EnUs["settings.hotkeys_title"] = "Global Hotkeys:";
            EnUs["settings.hotkey_search"] = "Quick Search Window Hotkey:";
            EnUs["settings.hotkey_new"] = "New Group Hotkey (e.g., Ctrl+Alt+N):";
            EnUs["settings.hotkey_toggle"] = "Hide / Show All Groups Hotkey (e.g., Ctrl+Alt+H):";

            EnUs["settings.rules_hint"] = "Items are categorized in order by these rules during Desktop Import or Auto-Monitor:";
            EnUs["settings.rule_folder_badge"] = "[Matches All Folders]";
            EnUs["settings.rule_fmt"] = "{0}  ({1})  — Extensions: {2}";
            EnUs["settings.rule_add_btn"] = "+ Add Rule...";
            EnUs["settings.rule_del_btn"] = "Delete Selected";
            EnUs["settings.rule_reset_btn"] = "Reset Defaults";
            EnUs["settings.rule_add_title"] = "Add Smart Category Rule";
            EnUs["settings.rule_add_name_prompt"] = "Category name (e.g., Code & Scripts):";
            EnUs["settings.rule_add_ext_title"] = "File Extensions";
            EnUs["settings.rule_add_ext_prompt"] = "Enter extensions separated by commas (e.g., .cs,.py,.js,.json):";

            EnUs["settings.display_sig"] = "Current Display Signature: ";
            EnUs["settings.snap_save_btn"] = "📸 Save Layout Snapshot";
            EnUs["settings.snap_restore_btn"] = "Restore Selected";
            EnUs["settings.snap_del_btn"] = "Delete Snapshot";
            EnUs["settings.snap_name_title"] = "Save Layout Snapshot";
            EnUs["settings.snap_name_prompt"] = "Enter a name for this layout snapshot:";
            EnUs["settings.snap_prefix"] = "My Layout ";
            EnUs["settings.snap_item_fmt"] = "{0}  —  {1}  ({2} groups | {3})";
            EnUs["settings.snap_item_full_fmt"] = "{0}  —  {1}  ({2} groups / {3} items | {4})";
            EnUs["settings.snap_select_first"] = "Please select a layout snapshot from the list first.";
            EnUs["settings.snap_confirm_title"] = "Confirm Snapshot Restore";
            EnUs["settings.snap_confirm_msg"] = "Restore layout snapshot \"{0}\"?\n\n⚠️ If your current desktop layout has not been backed up yet, please click \"📸 Save Layout Snapshot\" first.\n\nHow Snapshot Restore Works:\n• Group structure, positions, sizes, roll-up state, styles, and item order will revert to this snapshot.\n• Desktop files added to groups after this snapshot will be safely restored back to your Windows Desktop (regular links are simply removed without deleting source files).\n• Snapshot desktop items currently on your Windows Desktop will be moved back into their groups; files deleted from disk will be skipped and reported.\n• Linked Folders only restore the group frame and folder path without modifying files inside.";
            EnUs["settings.snap_restored"] = "Restored layout snapshot \"{0}\" ({1} group(s) updated).";
            EnUs["settings.snap_restored_full"] = "Restored layout snapshot \"{0}\" ({1} group(s), {2} item(s)).";
            EnUs["settings.snap_restored_full_notes"] = "Restored layout snapshot \"{0}\" ({1} group(s), {2} item(s)).\n• Skipped missing files: {3}\n• Failed to restore to Desktop (file may be locked): {4}";
            EnUs["settings.snap_no_match"] = "No current groups matched snapshot \"{0}\" (the original groups may have been deleted or recreated).";
            EnUs["settings.export_btn"] = "Export JSON...";
            EnUs["settings.import_btn"] = "Restore JSON...";
            EnUs["settings.open_cfg_btn"] = "Open Config Folder";
            EnUs["settings.restore_all_btn"] = "Restore All Items to Desktop";
            EnUs["settings.restore_all_confirm_title"] = "Confirm Restore";
            EnUs["settings.restore_all_confirm_msg"] = "Restore all items moved from Desktop back to your Windows Desktop?";
            EnUs["settings.restore_all_done"] = "Restored {0} item(s) back to your Windows Desktop.";

            // Quick Search
            EnUs["search.title"] = "DeskCategory Quick Search";
            EnUs["search.status"] = "Type to search all groups  |  Enter: Open  |  Ctrl+Enter: Open Location  |  Esc: Close";
            EnUs["search.open_failed"] = "Unable to open item: {0}";

            // Help Guide
            EnUs["help.title"] = "DeskCategory — User Guide & Quick Start";
            EnUs["help.heading"] = "Welcome to DeskCategory (Desktop Organizer)";
            EnUs["help.subheading"] = "Keep your Windows desktop clean, organized, and effortlessly searchable while keeping every change reversible.";
            EnUs["help.s1.title"] = "1. Creating & Organizing Groups";
            EnUs["help.s1.body"] = "• Left-drag on blank desktop: Hold left mouse button on blank desktop to draw a dashed box, then release to create a new group and capture desktop items inside.\n• Tray menu: Right-click the system tray icon to create a Virtual Group, Linked Folder, or run Smart Desktop Import.";
            EnUs["help.s2.title"] = "2. Moving In, Dragging Out & Safe Restore (System Icons Included)";
            EnUs["help.s2.body"] = "• Drag desktop items in: Shortcuts, files, folders, and system items (This PC, Recycle Bin, User Files, Network, Control Panel) move cleanly into the group without cluttering Desktop.\n• Drag out / Right-click remove / Delete group: Items originally from Desktop are automatically restored back to your Windows Desktop.";
            EnUs["help.s3.title"] = "3. Mouse Gestures & Global Hotkeys";
            EnUs["help.s3.body"] = "• Double-click blank desktop: Quickly hide or show all desktop groups.\n• Double-click group header: Roll up / expand a group; enable Hover Unroll to peek when hovering over rolled-up headers.\n• Hotkeys: Alt+Space Quick Search  |  Ctrl+Alt+N New Group  |  Ctrl+Alt+H Toggle Visibility.";
            EnUs["help.s4.title"] = "4. Themes, Multi-Language & Backups";
            EnUs["help.s4.body"] = "• Switch between Traditional Chinese and English anytime, pick from 6 curated dark/light themes, or customize header/body colors and opacity (default 95%).\n• Save multi-monitor layout snapshots, export/import JSON backups, or restore all items from Preferences.";
            EnUs["help.dont_show"] = "Do not show this guide on startup";
            EnUs["help.start_btn"] = "Get Started";
            EnUs["sponsor.btn"] = "Give me a Boba!";

            // Tray & Manager
            EnUs["tray.tooltip"] = "DeskCategory Desktop Organizer";
            EnUs["tray.new_virtual"] = "+ New Virtual Group";
            EnUs["tray.new_folder"] = "📁 New Linked Folder...";
            EnUs["tray.quick_search"] = "🔍 Quick Search ({0})";
            EnUs["tray.hide_groups"] = "👁 Hide All Groups";
            EnUs["tray.show_groups"] = "👁 Show All Groups";
            EnUs["tray.lock_layout"] = "🔒 Lock Layout & Items";
            EnUs["tray.hide_native"] = "🖥 Hide Native Desktop Icons";
            EnUs["tray.import_wizard"] = "✨ Smart Import Desktop Items...";
            EnUs["tray.save_snapshot"] = "📸 Save Layout Snapshot...";
            EnUs["tray.language"] = "🌐 Language";
            EnUs["tray.settings"] = "⚙ Preferences...";
            EnUs["tray.help"] = "📖 User Guide...";
            EnUs["tray.check_updates"] = "🔄 Check for Updates...";
            EnUs["tray.exit"] = "Exit DeskCategory";

            EnUs["drag.create_with_count"] = "+ Create Group Here (Auto-move {0} desktop items)";
            EnUs["drag.create_empty"] = "+ Create Empty Group Here";
            EnUs["drag.create_folder"] = "📁 Create Linked Folder Here...";
            EnUs["drag.new_title"] = "New Desktop Group";
            EnUs["drag.new_prompt"] = "Enter a group name:";
            EnUs["folder.browse_desc"] = "Select a local folder to mirror in the Linked Folder";
            EnUs["new_virtual.title"] = "New Virtual Group";
            EnUs["new_virtual.prompt"] = "Enter a group name:";
            EnUs["snapshot.default_prefix"] = "My Layout ";
            EnUs["export.title"] = "Export DeskCategory Backup";
            EnUs["export.filter"] = "JSON Config (*.json)|*.json";
            EnUs["export.success"] = "Configuration exported successfully to:\n{0}";
            EnUs["export.failed"] = "Export failed: {0}";
            EnUs["import_cfg.title"] = "Restore DeskCategory Backup from JSON";
            EnUs["import_cfg.success"] = "Preferences imported successfully! (Your current desktop groups and items remain unchanged.)";
            EnUs["import_cfg.failed"] = "Restore failed: {0}";
            EnUs["import_snap.title"] = "Import Layout Snapshots";
            EnUs["import_snap.prompt"] = "This settings file contains {0} layout snapshot record(s) (importing only applies preferences and will not touch your current desktop groups or items).\nChoose how to handle layout snapshots:";
            EnUs["import_snap.overwrite"] = "Overwrite current layout snapshot records";
            EnUs["import_snap.append"] = "Keep current records and append imported snapshots";
            EnUs["import_snap.confirm_btn"] = "Yes";
            EnUs["import_snap.cancel_btn"] = "Cancel";

            // Updates
            EnUs["update.title"] = "DeskCategory Software Update";
            EnUs["update.available_heading"] = "New Version v{0} Available";
            EnUs["update.version_fmt"] = "Current: v{0}   →   Latest: v{1}";
            EnUs["update.notes_label"] = "Release Notes:";
            EnUs["update.notes_empty"] = "(No release notes provided for this release)";
            EnUs["update.btn_install"] = "Download & Install (.msi)";
            EnUs["update.btn_open_page"] = "Open GitHub Release Page";
            EnUs["update.btn_later"] = "Remind Me Later";
            EnUs["update.up_to_date"] = "You are already running the latest version (v{0}).";
            EnUs["update.no_release"] = "No public releases found on GitHub yet (current v{0}).";
            EnUs["update.check_failed"] = "Failed to check for updates: {0}";
            EnUs["update.downloading"] = "Downloading installer... {0}%";
            EnUs["update.verifying"] = "Verifying SHA-256 checksum...";
            EnUs["update.missing_checksum"] = "SHA256SUMS.txt is missing for this release. Auto-install was aborted for safety; please use Open GitHub Release Page.";
            EnUs["update.hash_mismatch"] = "SHA-256 verification failed. Downloaded file deleted for safety.";
            EnUs["update.signature_invalid"] = "The downloaded installer's digital signature is invalid or does not match the official publisher. Installation was aborted for safety.";
            EnUs["update.download_failed"] = "Update download failed: {0}";
            EnUs["update.launching"] = "Verified! Launching installer and exiting DeskCategory...";
            EnUs["update.no_msi_hint"] = "No .msi installer asset found in this release. Please use Open GitHub Release Page.";
        }
    }
}
