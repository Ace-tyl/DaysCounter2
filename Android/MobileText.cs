using DaysCounter2.Lang;

namespace DaysCounter2.Mobile;

internal static class MobileText
{
    internal static string Cancel => Pick("Cancel", "取消", "取消", "إلغاء", "キャンセル", "취소", "Отмена", "Avbryt");
    internal static string Back => Pick("Back", "返回", "返回", "رجوع", "戻る", "뒤로", "Назад", "Tillbaka");
    internal static string Actions => Pick("Actions", "操作", "操作", "إجراءات", "操作", "작업", "Действия", "Åtgärder");
    internal static string Done => Pick("Done", "完成", "完成", "تم", "完了", "완료", "Готово", "Klar");
    internal static string NoEvents => Pick("No events", "没有事件", "沒有事件", "لا أحداث", "イベントなし", "이벤트 없음", "Нет событий", "Inga händelser");
    internal static string FileError => Pick("Could not read or save the file.", "无法读取或保存文件。", "無法讀取或儲存檔案。", "تعذّرت قراءة الملف أو حفظه.", "ファイルを読み込むか保存できませんでした。", "파일을 읽거나 저장할 수 없습니다.", "Не удалось прочитать или сохранить файл.", "Kunde inte läsa eller spara filen.");

    private static string Pick(string en, string zh, string zhTraditional, string ar, string ja, string ko, string ru, string sv) =>
        Resources.Culture?.Name switch
        {
            "zh-CN" => zh,
            "zh-HK" or "zh-TW" => zhTraditional,
            "ar" => ar,
            "ja" => ja,
            "ko" => ko,
            "ru" => ru,
            "sv-SE" => sv,
            _ => en,
        };
}
