namespace DaysCounter2.Utils;

internal static partial class ChineseHistoricalEra
{
    private static readonly HistoricalEra[] Early =
    [
        // Western Zhou dates are reconstructed. Use 1043 BCE for 伯禽's first year
        // and the alternate reading 真公十四年 for 841 BCE in 史记·十二诸侯年表.
        // https://ctext.org/dictionary.pl?did=758&if=gb&remap=gb
        // https://zh.wikisource.org/zh-hans/史記/卷033
        new(-1042, "鲁公伯禽", "魯公伯禽"),
        new(-996, "鲁考公", "魯考公"),
        new(-992, "鲁炀公", "魯煬公"),
        new(-986, "鲁幽公", "魯幽公"),
        new(-972, "鲁魏公", "魯魏公"),
        new(-922, "鲁厉公", "魯厲公"),
        new(-885, "鲁献公", "魯獻公"),
        new(-853, "鲁真公", "魯真公"),
        new(-823, "鲁武公", "魯武公"),
        new(-814, "鲁懿公", "魯懿公"),
        new(-805, "鲁公伯御", "魯公伯御"),
        new(-794, "鲁孝公", "魯孝公"),

        // Follow the chronology used by the project's historical calendar source,
        // including 249 BCE as the last year of Lu. Short reigns without a
        // separate regnal year (子般, 子野, 子婴) do not reset the count.
        // https://ytliu0.github.io/ChineseCalendar/era_names_simp.html
        new(-767, "鲁惠公", "魯惠公"),
        new(-721, "鲁隐公", "魯隱公"),
        new(-710, "鲁桓公", "魯桓公"),
        new(-692, "鲁庄公", "魯莊公"),
        new(-660, "鲁闵公", "魯閔公"),
        new(-658, "鲁僖公", "魯僖公"),
        new(-625, "鲁文公", "魯文公"),
        new(-607, "鲁宣公", "魯宣公"),
        new(-589, "鲁成公", "魯成公"),
        new(-571, "鲁襄公", "魯襄公"),
        new(-540, "鲁昭公", "魯昭公"),
        new(-508, "鲁定公", "魯定公"),
        new(-493, "鲁哀公", "魯哀公"),
        new(-465, "鲁悼公", "魯悼公"),
        new(-427, "鲁元公", "魯元公"),
        new(-406, "鲁穆公", "魯穆公"),
        new(-375, "鲁共公", "魯共公"),
        new(-351, "鲁康公", "魯康公"),
        new(-342, "鲁景公", "魯景公"),
        new(-313, "鲁平公", "魯平公"),
        new(-294, "鲁文公", "魯文公"),
        new(-271, "鲁顷公", "魯頃公"),

        // Qin kept the regnal count when its king became emperor in 221 BCE.
        new(-247, "秦庄襄王", "秦莊襄王", 2),
        new(-245, "秦王政", "秦王政"),
        new(-220, "秦始皇", "秦始皇", 26),
        new(-208, "秦二世", "秦二世"),
        new(-205, "西汉高祖", "西漢高祖"),
        new(-193, "西汉惠帝", "西漢惠帝"),
        new(-186, "西汉高后", "西漢高后"),
        // Historians distinguish the restarts under 文帝 and 景帝 with
        // 前元, 中元 and 后元. Formal era names begin with 武帝's 建元.
        new(-178, "西汉文帝前元", "西漢文帝前元"),
        new(-162, "西汉文帝后元", "西漢文帝後元"),
        new(-155, "西汉景帝前元", "西漢景帝前元"),
        new(-148, "西汉景帝中元", "西漢景帝中元"),
        new(-142, "西汉景帝后元", "西漢景帝後元"),
    ];
}
