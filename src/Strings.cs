using System;
using System.Collections.Generic;
using System.Globalization;

namespace XClip
{
    // The source language is also the fallback key. Only UI strings are translated.
    internal static class Strings
    {
        private static volatile int language;
        internal static int Language
        {
            get { return language; }
            set { language = value >= 0 && value < 4 ? value : 0; }
        }

        private static readonly Dictionary<string, string[]> translations =
            new Dictionary<string, string[]>(StringComparer.Ordinal);
        internal static IEnumerable<string> Keys { get { return translations.Keys; } }
        private static void Add(string zh, string en, string ja, string ko)
        {
            translations.Add(zh, new [] { zh, en, ja, ko });
        }

        internal static string T(string chinese, params object[] args)
        {
            if (chinese == null) return String.Empty;
            string[] variants;
            int lang = Language;
            string text = translations.TryGetValue(chinese, out variants) ? variants[lang] : chinese;
            if (args == null || args.Length == 0) return text;
            if (lang == 1 && Convert.ToString(args[0], CultureInfo.InvariantCulture) == "1")
            {
                switch (chinese)
                {
                    case "找到 {0} 条": text = "1 result"; break;
                    case "已跳过 {0} 条置顶记录": text = "Skipped 1 pinned item"; break;
                    case "包含手动勾选的 {0} 条置顶记录。\n删除后无法撤销。": text = "Includes 1 pinned item you selected.\nThis can’t be undone."; break;
                    case "共 {0} 条": text = "1 item"; break;
                    case "删除选中的 {0} 条记录？": text = "Delete 1 item?"; break;
                    case "已删除 {0} 条记录": text = "Deleted 1 item"; break;
                    case "{0} 条删除失败，请检查文件是否被占用": text = "Couldn’t delete 1 item. The file may be in use."; break;
                }
            }
            return String.Format(CultureInfo.CurrentCulture, text, args);
        }

        static Strings()
        {
            Add("双击放大查看，滚轮缩放", "Double-click to preview, then scroll to zoom.", "ダブルクリックでプレビュー、ホイールで拡大・縮小", "두 번 클릭하여 미리 보고 휠로 확대하거나 축소하세요.");
            Add("图片预览", "Image preview", "画像プレビュー", "이미지 미리 보기");
            Add("返回列表 (Esc)", "Back to history (Esc)", "履歴に戻る (Esc)", "기록으로 돌아가기 (Esc)");
            Add("复制原图", "Copy original image", "元の画像をコピー", "원본 이미지 복사");
            Add("正在打开原图…", "Opening original image…", "元の画像を読み込み中…", "원본 이미지를 여는 중…");
            Add("滚轮缩放 · 拖动查看 · 双击切换原始大小", "Scroll to zoom · Drag to pan · Double-click for 100%", "ホイールで拡大縮小 · ドラッグで移動 · ダブルクリックで等倍", "휠로 확대/축소 · 끌어서 이동 · 두 번 클릭하여 원본 크기");
            Add("放大 (+)", "Zoom in (+)", "拡大 (+)", "확대 (+)");
            Add("缩小 (−)", "Zoom out (−)", "縮小 (−)", "축소 (−)");
            Add("原始大小 (100%)", "Actual size (100%)", "実際のサイズ (100%)", "원본 크기 (100%)");
            Add("适应窗口", "Fit to window", "全体表示", "창에 맞춤");
            Add("点击⭐收藏", "⭐ Star on GitHub", "⭐ スターを付ける", "⭐ 스타 누르기");
            Add("在浏览器中打开项目页，点击 Star 收藏", "Open the project in your browser and click Star", "ブラウザーでプロジェクトを開き、Star をクリック", "브라우저에서 프로젝트를 열고 Star를 누르세요");
            Add("在默认浏览器中打开 GitHub 仓库", "Open the GitHub repository in your default browser", "既定のブラウザーで GitHub リポジトリを開く", "기본 브라우저에서 GitHub 저장소 열기");
            Add("无法打开浏览器，请检查默认浏览器设置", "Couldn’t open the browser. Check your default browser.", "ブラウザーを開けません。既定の設定を確認してください。", "브라우저를 열 수 없습니다. 기본 브라우저 설정을 확인하세요.");
            Add("剪贴板已变化，未覆盖新内容", "Clipboard changed. Your new content was kept.", "クリップボードが変更されたため、上書きしませんでした。", "클립보드가 변경되어 새 내용을 유지했습니다.");
            Add("无法打开原图，请检查本地文件", "Couldn’t open the image. Check the local file.", "画像を開けません。ローカルファイルを確認してください。", "이미지를 열 수 없습니다. 로컬 파일을 확인하세요.");
            Add("搜索文本和图片中的文字", "Search text and words in images", "テキストと画像内の文字を検索", "텍스트 및 이미지 속 글자 검색");
            Add("按 Ctrl + F 搜索，空格分隔多个关键词", "Ctrl + F to search. Separate keywords with spaces.", "Ctrl + F で検索。複数のキーワードはスペースで区切ります。", "Ctrl + F로 검색합니다. 여러 검색어는 공백으로 구분하세요.");
            Add("清空搜索", "Clear search", "検索をクリア", "검색어 지우기");
            Add("搜索中…", "Searching…", "検索中…", "검색 중…");
            Add("识别中…", "Reading images…", "画像認識中…", "이미지 인식 중…");
            Add("无识别包", "OCR unavailable", "OCR 利用不可", "OCR 사용 불가");
            Add("部分跳过", "Partial results", "一部未処理", "일부 결과 누락");
            Add("未找到本机文字识别语言包。\n仍可搜索文本和已识别的图片。", "No local OCR language is available.\nText and previously indexed images are searchable.", "OCR の言語パックがありません。\nテキストと認識済みの画像は検索できます。", "로컬 OCR 언어 팩이 없습니다.\n텍스트와 이미 인식된 이미지는 검색할 수 있습니다.");
            Add("部分内容无法读取或识别。", "Some items could not be read or recognized.", "読み取りまたは認識できない項目があります。", "일부 항목을 읽거나 인식하지 못했습니다.");
            Add("正在本机识别图片，剩余 {0} 张", "Reading images on this PC. {0} remaining.", "この PC で画像の文字を認識中です。残り {0} 枚。", "이 PC에서 이미지를 인식 중입니다. {0}개 남았습니다.");
            Add("找到 {0} 条", "{0} results", "検索結果 {0} 件", "검색 결과 {0}개");
            Add("正在搜索…", "Searching…", "検索中…", "검색 중…");
            Add("正在识别图片…", "Reading text in images…", "画像内の文字を認識中…", "이미지 속 글자 인식 중…");
            Add("没有匹配的记录", "No results", "一致する履歴はありません", "일치하는 기록이 없습니다");
            Add("正在查找本地历史记录。", "Searching local history.", "この PC の履歴を検索しています。", "로컬 기록을 검색하고 있습니다.");
            Add("请尝试其他关键词或切换分类。", "Try another keyword or category.", "キーワードや分類を変えてみてください。", "다른 검색어나 분류를 사용해 보세요.");
            Add("图片文字由本机 Windows 离线识别", "Windows recognizes image text offline on this PC.", "画像の文字はこの PC 上で Windows がオフライン認識します。", "Windows가 이 PC에서 이미지 속 글자를 오프라인으로 인식합니다.");
            Add("置顶", "Pin", "ピン留め", "상단 고정");
            Add("取消置顶", "Unpin", "ピン留めを解除", "고정 해제");
            Add("已置顶", "Pinned", "ピン留め済み", "상단 고정됨");
            Add("无法保存置顶状态，请检查目录权限", "Couldn’t save the pin. Check folder permissions.", "ピン留め状態を保存できません。フォルダーの権限を確認してください。", "고정 상태를 저장할 수 없습니다. 폴더 권한을 확인하세요.");
            Add("仅清理搜索结果，全选跳过置顶", "Results only. Select all skips pins.", "検索結果のみ。ピン留めは全選択の対象外", "검색 결과만 정리 · 전체 선택 시 고정 제외");
            Add("全选会跳过置顶记录", "Select all skips pinned items", "すべて選択ではピン留めした項目を除外します", "전체 선택 시 고정된 항목은 제외됩니다");
            Add("已跳过 {0} 条置顶记录", "Skipped {0} pinned items", "ピン留めした {0} 件を除外しました", "고정된 항목 {0}개를 제외했습니다");
            Add("删除这条置顶记录？", "Delete this pinned item?", "ピン留めした項目を削除しますか？", "이 고정된 항목을 삭제할까요?");
            Add("包含手动勾选的 {0} 条置顶记录。\n删除后无法撤销。", "Includes {0} pinned items you selected.\nThis can’t be undone.", "手動で選択したピン留め済みの項目が {0} 件含まれます。\n削除は取り消せません。", "직접 선택한 고정 항목 {0}개가 포함되어 있습니다.\n삭제 후에는 복구할 수 없습니다.");
            Add("X剪贴板", "X Clipboard", "Xクリップボード", "X 클립보드");
            Add("本地剪贴板历史", "Local clipboard history", "ローカルのクリップボード履歴", "로컬 클립보드 기록");
            Add("打开 X剪贴板", "Open X Clipboard", "Xクリップボードを開く", "X 클립보드 열기");
            Add("设置", "Settings", "設定", "설정");
            Add("退出", "Quit", "終了", "종료");
            Add("暂停记录", "Pause capture", "記録を一時停止", "기록 일시 중지");
            Add("继续记录", "Resume capture", "記録を再開", "기록 재개");
            Add("已暂停", "Paused", "一時停止中", "일시 중지됨");
            Add("X剪贴板 · 已暂停", "X Clipboard · Paused", "Xクリップボード · 一時停止中", "X 클립보드 · 일시 중지됨");
            Add("已暂停记录", "Capture paused", "記録を一時停止しました", "기록을 일시 중지했습니다");
            Add("已恢复记录", "Capture resumed", "記録を再開しました", "기록을 재개했습니다");
            Add("记录导航", "History navigator", "履歴ナビゲーション", "기록 탐색");
            Add("未能保存窗口大小", "Couldn’t save the window size.", "ウィンドウのサイズを保存できません。", "창 크기를 저장할 수 없습니다.");
            Add("返回", "Back", "戻る", "뒤로");
            Add("隐藏到系统托盘 (Esc)", "Hide to system tray (Esc)", "通知領域に隠す (Esc)", "시스템 트레이로 숨기기 (Esc)");
            Add("全部", "All", "すべて", "전체");
            Add("文本", "Text", "テキスト", "텍스트");
            Add("图片", "Images", "画像", "이미지");
            Add("仅复制到剪贴板", "Copy without pasting", "コピーのみ", "복사만 하기");
            Add("昨天", "Yesterday", "昨日", "어제");
            Add("共 0 条", "0 items", "0 件", "0개");
            Add("共 {0} 条", "{0} items", "{0} 件", "{0}개");
            Add("正在读取…", "Loading…", "読み込み中…", "불러오는 중…");
            Add("正在读取历史…", "Loading history…", "履歴を読み込み中…", "기록을 불러오는 중…");
            Add("还没有记录", "No history yet", "履歴はありません", "아직 기록이 없습니다");
            Add("还没有文本记录", "No text yet", "テキストはありません", "아직 텍스트가 없습니다");
            Add("还没有图片记录", "No images yet", "画像はありません", "아직 이미지가 없습니다");
            Add("记录已暂停，点击上方「已暂停」继续。", "Click Paused above to resume capture.", "上の「一時停止中」で記録を再開できます。", "위의 ‘일시 중지됨’을 눌러 기록을 재개하세요.");
            Add("复制或剪切文本、表情和图片后，\n它们会保存在这里。", "Text, emoji and images you copy or cut\nwill appear here.", "コピーまたは切り取ったテキスト、絵文字、\n画像がここに表示されます。", "복사하거나 잘라낸 텍스트, 이모지, 이미지가\n여기에 표시됩니다.");
            Add("复制的文字和表情会保存在这里。", "Copied text and emoji will appear here.", "コピーしたテキストや絵文字が表示されます。", "복사한 텍스트와 이모지가 여기에 표시됩니다.");
            Add("复制图片或截图后，它们会保存在这里。", "Copied images and screenshots appear here.", "コピーした画像やスクリーンショットが\nここに表示されます。", "복사한 이미지와 스크린샷이 여기에 표시됩니다.");

            Add("清理", "Clean up", "整理", "정리");
            Add("选择要清理的记录", "Select items to delete", "削除する履歴を選択", "삭제할 항목 선택");
            Add("清理记录", "Clean up history", "履歴を整理", "기록 정리");
            Add("没有可清理的记录", "No items to delete", "削除できる履歴はありません", "삭제할 항목이 없습니다");
            Add("全选", "Select all", "すべて選択", "전체 선택");
            Add("取消全选", "Deselect all", "選択を解除", "전체 해제");
            Add("取消", "Cancel", "キャンセル", "취소");
            Add("删除", "Delete", "削除", "삭제");
            Add("删除 (0)", "Delete (0)", "削除 (0)", "삭제 (0)");
            Add("删除 ({0})", "Delete ({0})", "削除 ({0})", "삭제 ({0})");
            Add("删除这条记录？", "Delete this item?", "この履歴を削除しますか？", "이 항목을 삭제할까요?");
            Add("这条记录将从本地历史中删除，无法撤销。", "This item will be removed from local history. This can’t be undone.", "この端末の履歴から削除します。元に戻せません。", "로컬 기록에서 이 항목을 삭제합니다. 이 작업은 되돌릴 수 없습니다.");
            Add("删除选中的记录？", "Delete selected items?", "選択した履歴を削除しますか？", "선택한 항목을 삭제할까요?");
            Add("删除选中的 {0} 条记录？", "Delete {0} items?", "{0} 件の履歴を削除しますか？", "선택한 항목 {0}개를 삭제할까요?");
            Add("仅删除选中的本地历史，无法撤销。\n系统剪贴板中的当前内容会保留。", "This permanently deletes local items.\nYour clipboard won’t change.", "選んだ履歴は元に戻せません。\n現在のクリップボードは変わりません。", "삭제한 기록은 복원할 수 없습니다.\n현재 클립보드 내용은 유지됩니다.");
            Add("确认删除", "Delete", "削除", "삭제");
            Add("删除中…", "Deleting…", "削除中…", "삭제 중…");
            Add("已删除 {0} 条记录", "Deleted {0} items", "{0} 件削除しました", "항목 {0}개를 삭제했습니다");
            Add("{0} 条删除失败，请检查文件是否被占用", "Couldn’t delete {0} items. Files may be in use.", "{0} 件削除できませんでした。ファイルが使用中か確認してください。", "항목 {0}개를 삭제하지 못했습니다. 파일이 사용 중인지 확인하세요.");

            Add("外观与语言", "Appearance & language", "外観と言語", "화면 및 언어");
            Add("外观", "Appearance", "外観", "화면 모드");
            Add("显示风格", "Display style", "表示スタイル", "표시 스타일");
            Add("液态玻璃", "Liquid Glass", "リキッドガラス", "리퀴드 글라스");
            Add("扁平化", "Flat", "フラット", "플랫");
            Add("扁平化界面使用蓝色，图标跟随 Windows 强调色", "Flat controls use blue. The icon follows the Windows accent color.", "フラット表示は青を使い、アイコンは Windows のアクセント カラーに合わせます。", "플랫 화면은 파란색을 사용하고 아이콘은 Windows 강조색을 따릅니다.");
            Add("明", "Light", "ライト", "라이트");
            Add("暗", "Dark", "ダーク", "다크");
            Add("跟随系统", "System", "システム", "시스템");
            Add("图标和界面颜色随 Windows 强调色变化", "The icon and interface follow the Windows accent color.", "アイコンと画面の配色は Windows のアクセント カラーに合わせて変わります。", "아이콘과 화면 색상이 Windows 강조색에 맞춰 바뀝니다.");
            Add("同时跟随 Windows 的应用明暗模式", "Also follow the Windows app light or dark mode.", "Windows のアプリのライト／ダーク モードにも連動します。", "Windows 앱의 밝은 모드와 어두운 모드도 따릅니다.");
            Add("语言", "Language", "言語", "언어");
            Add("快捷键", "Shortcuts", "ショートカット", "단축키");
            Add("呼出面板", "Show panel", "パネルを表示", "패널 열기");
            Add("单击后按下新快捷键", "Click, then press a new shortcut", "クリックして新しいキーを押してください", "클릭한 후 새 단축키를 누르세요");
            Add("接管 Win + V", "Use Win + V", "Win + V を使う", "Win + V 사용");
            Add("按 Win + V 测试","Press Win + V to test","Win + V でテスト","Win + V로 테스트");
            Add("已收到 Win + V","Win + V received","Win + V を受信しました","Win + V 수신됨");
            Add("Win + V 测试成功","Win + V test passed","Win + V のテストに成功しました","Win + V 테스트 성공");
            Add("管理员辅助","Admin help","管理者補助","관리자 지원");
            Add("停用辅助","Stop help","補助を停止","지원 중지");
            Add("等待 Windows 确认","Waiting for Windows","Windows の確認待ち","Windows 확인 대기 중");
            Add("接管失败，请用备用快捷键","Use your other shortcut","別のキーを使用してください","다른 단축키를 사용하세요");
            Add("仅本次运行。需 Windows 授权，仅处理 Win + V，不读取剪贴板。","For this session only. Requires Windows approval. Handles only Win + V and never reads the clipboard.","今回のみ。Windows の承認が必要です。Win + V のみを処理し、クリップボードは読みません。","이번 실행에만 적용됩니다. Windows 승인이 필요합니다. Win + V만 처리하며 클립보드를 읽지 않습니다.");
            Add("停止辅助，恢复普通模式","Stop the helper and return to standard mode","補助を停止して通常モードに戻す","지원을 중지하고 일반 모드로 돌아가기");
            Add("已取消，继续使用普通模式","Cancelled. Standard mode is still on.","キャンセルしました。通常モードを続けます。","취소했습니다. 일반 모드를 유지합니다.");
            Add("辅助已退出，已恢复普通模式","Helper closed. Standard mode restored.","補助が終了し、通常モードに戻りました。","지원이 종료되어 일반 모드로 돌아왔습니다.");
            Add("辅助未启动，请使用同一账户授权或改用备用快捷键","Helper unavailable. Approve with the same account or use your other shortcut.","補助を起動できません。同じアカウントで承認するか、別のキーをお使いください。","지원을 시작할 수 없습니다. 같은 계정으로 승인하거나 다른 단축키를 사용하세요.");
            Add("仅在 X剪贴板运行时生效", "Only while X Clipboard is running", "Xクリップボードの実行中のみ有効", "X 클립보드 실행 중에만 적용됩니다");
            Add("常规", "General", "一般", "일반");
            Add("开机自启", "Start at sign-in", "ログイン時に起動", "로그인 시 자동 실행");
            Add("点击记录时自动粘贴", "Paste on click", "クリックで貼り付け", "클릭하면 자동 붙여넣기");
            Add("本地存储", "Local storage", "ローカルストレージ", "로컬 저장소");
            Add("存储空间", "Storage", "ストレージ", "저장 공간");
            Add("历史记录占用", "History size", "履歴のサイズ", "기록 용량");
            Add("正在统计…", "Calculating…", "計算中…", "계산 중…");
            Add("打开文件夹", "Open folder", "フォルダーを開く", "폴더 열기");
            Add("仅保存在本机，使用当前 Windows 账户加密", "Stored locally, encrypted for your Windows account", "この PC のみで保存し、Windows アカウントで暗号化", "이 PC에만 저장하며 Windows 계정으로 암호화합니다");
            Add("本机加密保存", "Encrypted on this PC", "この PC に暗号化して保存", "이 PC에 암호화하여 저장");

            Add("请按下组合键…", "Press shortcut…", "キーを押す…", "단축키 입력…");
            Add("按 Ctrl 或 Alt 搭配字母、数字或 F1–F11\n可加 Shift，按 Esc 取消", "Press Ctrl or Alt with a letter, number or F1–F11.\nShift is optional. Esc cancels.", "Ctrl か Alt と英数字または F1〜F11 を押します。\nShift も使用できます。Esc で中止します。", "Ctrl 또는 Alt와 문자, 숫자 또는 F1~F11을 누르세요.\nShift도 함께 쓸 수 있습니다. Esc로 취소합니다.");
            Add("请用 Ctrl 或 Alt 搭配字母、数字或 F1–F11\nCtrl + C / X / V 保留给系统", "Use Ctrl or Alt with a letter, number or F1–F11.\nCtrl + C / X / V are reserved.", "Ctrl か Alt と英数字または F1〜F11 を使います。\nCtrl + C / X / V は使用できません。", "Ctrl 또는 Alt와 문자, 숫자 또는 F1~F11을 쓰세요.\nCtrl + C / X / V는 사용할 수 없습니다.");
            Add("快捷键已被占用，请换一组或按 Esc", "Shortcut in use. Try another or press Esc.", "使用中です。別のキーを押すか Esc で中止してください。", "이미 사용 중입니다. 다른 단축키를 누르거나 Esc로 취소하세요.");
            Add("{0} 不可用，请单击更换快捷键", "{0} is unavailable. Click to change it.", "{0} は使えません。クリックして変更してください。", "{0} 단축키를 쓸 수 없습니다. 클릭하여 변경하세요.");
            Add("{0} 已被占用，请在设置中更换", "{0} is in use. Choose another shortcut in Settings.", "{0} は使用中です。設定で変更してください。", "{0} 단축키가 사용 중입니다. 설정에서 변경하세요.");
            Add("Win + V 不可用，请使用自定义快捷键", "Win + V is unavailable. Use your custom shortcut.", "Win + V は使えません。設定したショートカットをお使いください。", "Win + V를 쓸 수 없습니다. 사용자 지정 단축키를 사용하세요.");

            Add("记录无法读取", "Can’t read this item", "履歴を読み込めません", "항목을 읽을 수 없습니다");
            Add("此记录无法读取，可在清理中删除", "Can’t read this item. Use Clean up to delete it.", "読み込めません。「整理」から削除できます。", "읽을 수 없는 항목입니다. ‘정리’에서 삭제할 수 있습니다.");
            Add("窗口或剪贴板已变化，请重新选择", "The window or clipboard changed. Select the item again.", "ウィンドウかクリップボードが変わりました。選び直してください。", "창 또는 클립보드가 변경되었습니다. 다시 선택하세요.");
            Add("写入剪贴板失败，请重试", "Couldn’t copy to the clipboard. Try again.", "クリップボードにコピーできません。もう一度お試しください。", "클립보드에 복사하지 못했습니다. 다시 시도하세요.");
            Add("已复制", "Copied", "コピーしました", "복사됨");
            Add("已复制，可按 Ctrl + V 粘贴", "Copied. Press Ctrl + V to paste.", "コピーしました。Ctrl + V で貼り付けます。", "복사했습니다. Ctrl + V로 붙여넣으세요.");
            Add("未自动粘贴，请确认内容后按 Ctrl + V", "Auto-paste failed. Check the contents, then press Ctrl + V.", "自動貼り付けができません。内容を確認して Ctrl + V を押してください。", "자동 붙여넣기를 하지 못했습니다. 내용을 확인하고 Ctrl + V를 누르세요.");
            Add("无法读取这条记录，请检查本地文件", "Can’t read this item. Check the local file.", "読み込めません。ローカルファイルを確認してください。", "항목을 읽을 수 없습니다. 로컬 파일을 확인하세요.");
            Add("无法读取开机自启状态", "Can’t read the startup setting.", "自動起動の設定を読み込めません。", "시작 설정을 읽을 수 없습니다.");
            Add("无法读取", "Unavailable", "取得できません", "읽기 실패");
            Add("无法打开存储文件夹", "Can’t open the storage folder.", "保存先フォルダーを開けません。", "저장 폴더를 열 수 없습니다.");
            Add("设置仅本次有效，请检查存储目录权限", "Settings apply to this session only. Check folder permissions.", "設定は今回のみ有効です。保存先の権限を確認してください。", "설정이 이번 실행에만 적용됩니다. 폴더 권한을 확인하세요.");
            Add("无法更新开机自启，请检查权限和程序位置", "Can’t change startup. Check permissions and the app location.", "自動起動を変更できません。権限とアプリの場所を確認してください。", "시작 설정을 변경할 수 없습니다. 권한과 앱 위치를 확인하세요.");
            Add("无法读取历史目录，请检查文件夹权限", "Can’t read history. Check folder permissions.", "履歴を読み込めません。フォルダーの権限を確認してください。", "기록을 읽을 수 없습니다. 폴더 권한을 확인하세요.");
            Add("正在保存大量内容，已跳过本条", "Skipped this item while saving a large batch.", "大量のデータを保存中のため、この項目をスキップしました。", "저장 중인 데이터가 많아 이 항목을 건너뛰었습니다.");
            Add("这条记录保存失败，请检查磁盘空间和目录权限", "Couldn’t save this item. Check disk space and folder permissions.", "保存できません。空き容量とフォルダーの権限を確認してください。", "항목을 저장하지 못했습니다. 디스크 공간과 폴더 권한을 확인하세요.");
            Add("无法启动 X剪贴板，请检查本地文件夹权限或重新启动。\n\n", "Couldn’t start X Clipboard. Check local folder permissions or restart the app.\n\n", "Xクリップボードを起動できません。フォルダーの権限を確認するか、アプリを再起動してください。\n\n", "X 클립보드를 시작하지 못했습니다. 로컬 폴더 권한을 확인하거나 앱을 다시 시작하세요.\n\n");
            Add("无法监听系统剪贴板", "Can’t monitor the system clipboard.", "システムのクリップボードを監視できません。", "시스템 클립보드를 모니터링할 수 없습니다.");
            Add("无法注册剪贴板格式", "Can’t register a clipboard format.", "クリップボードの形式を登録できません。", "클립보드 형식을 등록할 수 없습니다.");
            Add("复制过于频繁，未保存此条记录", "Items were copied too quickly. This item wasn’t saved.", "コピーが続いたため、この項目は保存できませんでした。", "복사가 너무 빨라 이 항목을 저장하지 못했습니다.");
            Add("内容过大，未保存此条记录", "This item is too large to save.", "サイズが大きすぎるため保存できません。", "항목이 너무 커서 저장할 수 없습니다.");
            Add("读取剪贴板失败", "Can’t read the clipboard.", "クリップボードを読み取れません。", "클립보드를 읽을 수 없습니다.");
            Add("剪贴板被占用，请重试", "Clipboard in use. Try again.", "クリップボードは使用中です。もう一度お試しください。", "클립보드가 사용 중입니다. 다시 시도하세요.");
            Add("图片过大或格式不支持，未保存", "Image not saved. It’s too large or in an unsupported format.", "画像が大きすぎるか、未対応の形式のため保存できません。", "이미지가 너무 크거나 지원하지 않는 형식이라 저장할 수 없습니다.");
            Add("无法将记录写入剪贴板", "Can’t copy this item to the clipboard.", "この項目をクリップボードにコピーできません。", "이 항목을 클립보드에 복사할 수 없습니다.");
            Add("本地数据文件夹不可用。", "The local data folder is unavailable.", "ローカルデータフォルダーを使用できません。", "로컬 데이터 폴더를 사용할 수 없습니다.");
            Add("存储目录是链接，请改用本地目录。", "The storage folder is a link. Choose a local folder.", "保存先がリンクです。ローカルフォルダーを指定してください。", "저장 폴더가 링크입니다. 로컬 폴더를 사용하세요.");
            Add("请将程序放在较短的本地路径。", "Move the app to a shorter local path.", "アプリを短いローカルパスに移動してください。", "앱을 더 짧은 로컬 경로로 옮기세요.");
        }
    }
}
