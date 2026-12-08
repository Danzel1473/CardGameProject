using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 연출 설정 (로컬 저장, PlayerPrefs). 연출 배속 대신 "어떤 연출을 건너뛸지"를 항목별로 고른다.
/// 연출은 클라이언트 표시일 뿐이라 온라인 대전에서도 게임 진행(서버 판정)에는 영향이 없다.
/// </summary>
public static class GameSettings
{
    public class Option
    {
        public string Key, Label;
        public Option(string key, string label) { Key = key; Label = label; }
    }

    // 설정창에 표시되는 순서
    public static readonly Option[] Options =
    {
        new Option("skip_appear", "일반 등장 연출 건너뛰기"),
        new Option("skip_digivolve", "일반 진화 연출 건너뛰기"),
        new Option("skip_special", "특수 연출 건너뛰기 (카드별 연출 → 일반 연출로 대체)"),
        new Option("skip_battle", "전투 타격 연출 건너뛰기 (정지·화면 흔들림)"),
        new Option("skip_security", "시큐리티 공개 연출 건너뛰기"),
        new Option("skip_mulligan", "멀리건 셔플 연출 건너뛰기"),
        new Option("skip_toast", "효과 발동 표시 건너뛰기"),
    };

    static readonly Dictionary<string, bool> cache = new Dictionary<string, bool>();

    public static bool Get(string key)
    {
        bool v;
        if (!cache.TryGetValue(key, out v)) { v = PlayerPrefs.GetInt("fx." + key, 0) == 1; cache[key] = v; }
        return v;
    }

    public static void Set(string key, bool on)
    {
        cache[key] = on;
        PlayerPrefs.SetInt("fx." + key, on ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static bool SkipAppearFx { get { return Get("skip_appear"); } }
    public static bool SkipDigivolveFx { get { return Get("skip_digivolve"); } }
    public static bool SkipSpecialFx { get { return Get("skip_special"); } }
    public static bool SkipBattleFx { get { return Get("skip_battle"); } }
    public static bool SkipSecurityFx { get { return Get("skip_security"); } }
    public static bool SkipMulliganFx { get { return Get("skip_mulligan"); } }
    public static bool SkipToast { get { return Get("skip_toast"); } }
}
