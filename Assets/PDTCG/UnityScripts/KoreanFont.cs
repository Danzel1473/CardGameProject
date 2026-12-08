using TMPro;
using UnityEngine;

/// <summary>
/// 한글 표시용 TMP 폰트 제공자. TMP 기본 폰트(Liberation Sans)에는 한글이 없어서 네모(□)로 깨진다.
/// 우선순위: 1) Resources/KoreanFont.asset (직접 만든 TMP 폰트 에셋)  2) OS에 설치된 한글 폰트(프로토타입용 임시 대체)
/// 배포용으로는 1번(Noto Sans KR, Pretendard 등 상용 가능 폰트)을 반드시 쓸 것.
/// </summary>
public static class KoreanFont
{
    public static TMP_FontAsset Override;   // GameBootstrap의 인스펙터 슬롯에서 지정 (Resources 폴더 밖 에셋도 사용 가능)
    static TMP_FontAsset cached;
    static bool tried;

    static readonly string[] osCandidates =
    {
        "Malgun Gothic", "맑은 고딕",                         // Windows
        "Apple SD Gothic Neo", "AppleSDGothicNeo-Regular",    // macOS / iOS
        "Noto Sans CJK KR", "Noto Sans KR", "NotoSansCJK-Regular", "Droid Sans Fallback",   // Android / Linux
        "NanumGothic", "Nanum Gothic"
    };

    public static TMP_FontAsset Get()
    {
        if (Override != null) return Override;
        if (tried) return cached;
        tried = true;

        cached = Resources.Load<TMP_FontAsset>("KoreanFont");
        if (cached != null) return cached;

        string[] installed = Font.GetOSInstalledFontNames();
        foreach (var want in osCandidates)
        {
            foreach (var have in installed)
            {
                if (!string.Equals(want, have, System.StringComparison.OrdinalIgnoreCase)) continue;
                var font = Font.CreateDynamicFontFromOSFont(have, 36);
                if (font != null && font.HasCharacter('가'))
                {
                    cached = TMP_FontAsset.CreateFontAsset(font);
                    if (cached != null) return cached;
                }
            }
        }
        Debug.LogWarning("한글 폰트를 찾지 못했습니다. Assets/Resources/KoreanFont.asset (TMP Font Asset)을 만들어 주세요.");
        return null;
    }

    public static void Apply(TMP_Text t)
    {
        var f = Get();
        if (f != null) t.font = f;
    }
}
