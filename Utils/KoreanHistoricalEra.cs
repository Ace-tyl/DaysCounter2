using System;

namespace DaysCounter2.Utils;

internal static class KoreanHistoricalEra
{
    // Prefer domestic era names. While foreign eras were in use, show the
    // regnal year from the chronicles instead (not always the accession year).
    // https://encykorea.aks.ac.kr/Article/E0037005
    private static readonly HistoricalEra[] Entries =
    [
        // Silla, following the traditional chronology of the Samguk Sagi.
        // Use short names without the early titles (거서간, 차차웅, 이사금, 마립간).
        // https://db.history.go.kr/ancient/level.do?levelId=sg_029r_0030
        new(-56, "신라 혁거세"),
        new(4, "신라 남해"),
        new(24, "신라 유리"),
        new(57, "신라 탈해"),
        new(80, "신라 파사"),
        new(112, "신라 지마"),
        new(134, "신라 일성"),
        new(154, "신라 아달라"),
        new(184, "신라 벌휴"),
        new(196, "신라 나해"),
        new(230, "신라 조분"),
        new(247, "신라 첨해"),
        new(262, "신라 미추"),
        new(284, "신라 유례"),
        new(298, "신라 기림"),
        new(310, "신라 흘해"),
        new(356, "신라 나물"),
        new(402, "신라 실성"),
        new(417, "신라 눌지"),
        new(458, "신라 자비"),
        new(479, "신라 소지"),
        new(500, "신라 지증왕"),
        new(514, "신라 법흥왕"),
        // Geonwon through Taehwa. In 650 Silla adopted the Tang era.
        new(536, "신라 건원"),
        new(551, "신라 개국"),
        new(568, "신라 대창"),
        new(572, "신라 홍제"),
        new(584, "신라 건복"),
        new(634, "신라 인평"),
        // Follow the Silla annals (647) where the chronological table gives 648.
        // https://db.history.go.kr/item/compareViewer.do?levelId=sg_005_0030_0060
        new(647, "신라 태화"),
        new(650, "신라 진덕여왕", First: 4),
        new(654, "신라 무열왕"),
        new(661, "신라 문무왕"),
        new(681, "신라 신문왕"),
        new(692, "신라 효소왕"),
        new(702, "신라 성덕왕"),
        new(737, "신라 효성왕"),
        new(742, "신라 경덕왕"),
        new(765, "신라 혜공왕"),
        new(780, "신라 선덕왕"),
        new(785, "신라 원성왕"),
        new(799, "신라 소성왕"),
        new(800, "신라 애장왕"),
        new(809, "신라 헌덕왕"),
        new(826, "신라 흥덕왕"),
        new(836, "신라 희강왕"),
        new(838, "신라 민애왕"),
        new(839, "신라 문성왕"),
        new(857, "신라 헌안왕"),
        new(861, "신라 경문왕"),
        new(875, "신라 헌강왕"),
        new(886, "신라 정강왕"),
        new(887, "신라 진성여왕"),
        new(897, "신라 효공왕"),
        new(912, "신라 신덕왕"),
        new(917, "신라 경명왕"),
        new(924, "신라 경애왕"),
        new(927, "신라 경순왕"),

        // Silla submitted in 935, the 18th year of Taejo of Goryeo.
        // Goryeosa, chronological tables, vols. 86–87.
        // https://db.history.go.kr/goryeo/level.do?levelId=kr_086r_0010_0020
        new(935, "고려 태조", First: 18),
        new(944, "고려 혜종"),
        new(946, "고려 정종"),
        new(950, "고려 광덕"),
        new(952, "고려 광종", First: 3),
        new(960, "고려 준풍"),
        new(964, "고려 광종", First: 15),
        new(976, "고려 경종"),
        new(982, "고려 성종"),
        new(998, "고려 목종"),
        new(1010, "고려 현종"),
        new(1032, "고려 덕종"),
        new(1035, "고려 정종"),
        new(1047, "고려 문종"),
        new(1084, "고려 선종"),
        new(1095, "고려 헌종"),
        new(1096, "고려 숙종"),
        new(1106, "고려 예종"),
        new(1123, "고려 인종"),
        new(1147, "고려 의종"),
        new(1171, "고려 명종"),
        new(1198, "고려 신종"),
        new(1205, "고려 희종"),
        new(1212, "고려 강종"),
        new(1214, "고려 고종"),
        new(1260, "고려 원종"),
        new(1275, "고려 충렬왕"),
        new(1309, "고려 충선왕"),
        new(1314, "고려 충숙왕"),
        new(1331, "고려 충혜왕"),
        // The chronicles number the restored reigns separately.
        new(1332, "고려 충숙왕"),
        new(1340, "고려 충혜왕"),
        new(1345, "고려 충목왕"),
        new(1349, "고려 충정왕"),
        new(1352, "고려 공민왕"),
        new(1375, "고려 우왕"),
        new(1389, "고려 공양왕"),

        // Use the first numbered year in the Annals of the Joseon Dynasty.
        // https://sillok.history.go.kr/eslk/about/veritableRecordsInfo.do?lang=ko
        new(1392, "조선 태조"),
        new(1399, "조선 정종"),
        new(1401, "조선 태종"),
        new(1419, "조선 세종"),
        new(1451, "조선 문종"),
        new(1453, "조선 단종"),
        new(1455, "조선 세조"),
        new(1469, "조선 예종"),
        new(1470, "조선 성종"),
        new(1495, "조선 연산군"),
        new(1506, "조선 중종"),
        new(1545, "조선 인종"),
        new(1546, "조선 명종"),
        new(1568, "조선 선조"),
        new(1609, "조선 광해군"),
        new(1623, "조선 인조"),
        new(1650, "조선 효종"),
        new(1660, "조선 현종"),
        new(1675, "조선 숙종"),
        new(1721, "조선 경종"),
        new(1725, "조선 영조"),
        new(1777, "조선 정조"),
        new(1801, "조선 순조"),
        new(1835, "조선 헌종"),
        new(1850, "조선 철종"),
        new(1864, "조선 고종"),
        // Gaeguk counts from 1392. The empire's last era ends in 1910.
        // https://encykorea.aks.ac.kr/Article/E0036603
        new(1894, "조선 개국", First: 503),
        new(1896, "조선 건양"),
        new(1897, "대한제국 광무"),
        new(1907, "대한제국 융희"),
    ];

    internal static ReadOnlySpan<HistoricalEra> Years => Entries;
}
