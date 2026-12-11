using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DigiCore;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 카드 데이터 도구 (메뉴: PDTCG/카드).
///  - 현재 카드를 카드별 JSON으로 내보내기: Assets/Resources/CardData/Cards/&lt;색&gt;/&lt;카드번호&gt;.json
///  - 카드 데이터 검사: 게임의 엄격 로더와 **같은 코드**(CardJsonSchema, CardCatalogIO.TryToCard)로 읽어 보고,
///    그 위에 중복 카드번호, 파일 이름, 자주 나오는 실수 같은 의미 검사를 더한다.
///    검사에서 오류가 없는 카드는 게임에서도 반드시 읽힌다.
///  - C# ↔ JSON 일치 검증: C#로 정의된 카드와 내보낸 JSON이 필드 단위로 같은지 확인한다.
/// </summary>
public static class CardDataTools
{
    public const string CardsDir = "Assets/Resources/CardData/Cards";
    public const string BundlePath = "Assets/Resources/CardData/cards.json";

    static string Abs(string rel) { return Path.Combine(Path.GetDirectoryName(Application.dataPath), rel); }

    // ====================== 메뉴 ======================
    [MenuItem("PDTCG/카드/현재 카드를 카드별 JSON으로 내보내기")]
    static void ExportMenu()
    {
        bool overwrite = false;
        string dir = Abs(CardsDir);
        if (Directory.Exists(dir) && Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories).Length > 0)
            overwrite = EditorUtility.DisplayDialog("카드별 JSON 내보내기", "이미 카드 JSON 파일이 있습니다.\n같은 이름의 파일을 덮어쓸까요?\n(건너뛰기: 없는 파일만 새로 만듭니다)", "덮어쓰기", "건너뛰기");
        int skipped;
        int n = ExportPerCardJson(overwrite, out skipped);
        EditorUtility.DisplayDialog("카드별 JSON 내보내기", n + "개 파일을 썼고, " + skipped + "개는 건너뛰었습니다.\n위치: " + CardsDir, "확인");
    }

    [MenuItem("PDTCG/카드/카드 데이터 검사")]
    static void ValidateMenu() { Show("카드 데이터 검사", Validate(true)); }

    [MenuItem("PDTCG/카드/C# 카드 ↔ JSON 일치 검증")]
    static void VerifyMenu() { Show("C# 카드 ↔ JSON 일치 검증", Verify()); }

    [MenuItem("PDTCG/카드/외부 카드 폴더 열기 (persistentDataPath)")]
    static void OpenExternalMenu()
    {
        Directory.CreateDirectory(CardCatalogIO.ExternalCardsFolder);
        EditorUtility.RevealInFinder(CardCatalogIO.ExternalCardsFolder);
    }

    static void Show(string title, Report r)
    {
        r.LogAll();
        EditorUtility.DisplayDialog(title, r.Summary() + (r.Errors.Count + r.Warnings.Count > 0 ? "\n\n자세한 내용은 Console 창을 보세요." : ""), "확인");
    }

    // ====================== 내보내기 ======================
    public static int ExportPerCardJson(bool overwrite, out int skipped)
    {
        skipped = 0;
        int written = 0;
        var bad = Path.GetInvalidFileNameChars();
        foreach (var c in CardDatabase.All)
        {
            if (c.Id.IndexOfAny(bad) >= 0) { Debug.LogWarning("카드번호 '" + c.Id + "' 에 파일 이름으로 쓸 수 없는 글자가 있어 건너뜁니다"); skipped++; continue; }
            string dir = Abs(CardsDir + "/" + FolderOf(c));
            string path = Path.Combine(dir, c.Id + ".json");
            if (File.Exists(path) && !overwrite) { skipped++; continue; }
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonUtility.ToJson(CardCatalogIO.ToJson(c), true) + "\n");
            written++;
        }
        AssetDatabase.Refresh();
        return written;
    }

    static string FolderOf(CardData c)
    {
        if (c.Colors == CardColor.None) return "None";
        int bits = 0;
        foreach (CardColor k in Enum.GetValues(typeof(CardColor)))
            if (k != CardColor.None && (c.Colors & k) != 0) bits++;
        return bits > 1 ? "Multi" : c.Colors.ToString();
    }

    // ====================== 리포트 ======================
    public class Report
    {
        public readonly List<string> Errors = new List<string>(), Warnings = new List<string>();
        public int Cards, Files;
        public void Error(string who, string msg) { Errors.Add(who + ": " + msg); }
        public void Warn(string who, string msg) { Warnings.Add(who + ": " + msg); }
        public string Summary() { return "카드 " + Cards + "장 (파일 " + Files + "개) 검사 - 오류 " + Errors.Count + "개, 경고 " + Warnings.Count + "개"; }
        public void LogAll()
        {
            foreach (var e in Errors) Debug.LogError("[카드 검사] " + e);
            foreach (var w in Warnings) Debug.LogWarning("[카드 검사] " + w);
            Debug.Log("[카드 검사] " + Summary());
        }
        public string Text()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Summary());
            foreach (var e in Errors) sb.AppendLine("오류: " + e);
            foreach (var w in Warnings) sb.AppendLine("경고: " + w);
            return sb.ToString();
        }
    }

    class Entry
    {
        public string File, Tier, Label;
        public object Raw;
        public CardJson Json;     // JsonUtility로 읽은 결과 (읽기에 실패하면 null)
        public bool Bundle;
    }

    // ====================== 수집 ======================
    static string RelLabel(string abs)
    {
        string root = Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
        string p = abs.Replace('\\', '/');
        return p.StartsWith(root) ? p.Substring(root.Length) : p;
    }

    static List<Entry> Collect(Report r, bool includeExternal)
    {
        var list = new List<Entry>();
        string dir = Abs(CardsDir);
        if (Directory.Exists(dir))
        {
            var files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var f in files) AddFile(list, r, f, "Resources/Cards");
        }
        string bundle = Abs(BundlePath);
        if (File.Exists(bundle)) AddFile(list, r, bundle, "Resources/cards.json");
        if (includeExternal)
        {
            string ext = CardCatalogIO.ExternalCardsFolder;
            if (Directory.Exists(ext))
            {
                var files = Directory.GetFiles(ext, "*.json", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.Ordinal);
                foreach (var f in files) AddFile(list, r, f, "외부 Cards");
            }
            if (File.Exists(CardCatalogIO.ExternalPath)) AddFile(list, r, CardCatalogIO.ExternalPath, "외부 cards.json");
        }
        return list;
    }

    static void AddFile(List<Entry> list, Report r, string file, string tier)
    {
        r.Files++;
        string label = RelLabel(file);
        string text = File.ReadAllText(file);
        object root;
        try { root = CardJsonSchema.ParseRaw(text); }
        catch (Exception ex) { r.Error(label, "JSON 문법 오류 - " + ex.Message); return; }
        var obj = root as Dictionary<string, object>;
        if (obj == null) { r.Error(label, "최상위가 객체({})가 아닙니다"); return; }

        if (obj.ContainsKey("cards"))
        {
            var arr = obj["cards"] as List<object>;
            if (arr == null) { r.Error(label, "'cards' 는 배열([])이어야 합니다"); return; }
            CardFile cf = null;
            try { cf = JsonUtility.FromJson<CardFile>(text); }
            catch (Exception ex) { r.Error(label, "JsonUtility 로 읽지 못했습니다 - " + ex.Message); }
            for (int i = 0; i < arr.Count; i++)
            {
                CardJson j = cf != null && cf.cards != null && i < cf.cards.Length ? cf.cards[i] : null;
                list.Add(new Entry { File = file, Tier = tier, Label = label + "[" + i + "]", Raw = arr[i], Json = j, Bundle = true });
            }
        }
        else
        {
            CardJson j = null;
            try { j = JsonUtility.FromJson<CardJson>(text); }
            catch (Exception ex) { r.Error(label, "JsonUtility 로 읽지 못했습니다 - " + ex.Message); }
            list.Add(new Entry { File = file, Tier = tier, Label = label, Raw = obj, Json = j, Bundle = false });
        }
    }

    // ====================== 검사 ======================
    public static Report Validate(bool includeExternal)
    {
        var r = new Report();
        var entries = Collect(r, includeExternal);
        r.Cards = entries.Count;

        var names = new HashSet<string>();
        foreach (var c in CardDatabase.All) names.Add(c.Name);
        foreach (var e in entries) if (e.Json != null && !string.IsNullOrEmpty(e.Json.name)) names.Add(e.Json.name);

        var firstOf = new Dictionary<string, Entry>();   // 같은 위치(tier) 안에서의 중복만 오류
        foreach (var e in entries)
        {
            // 1) 게임의 엄격 로더와 같은 검사: 스키마(오타 키, 값 타입) + 필수 값 + enum
            var errs = CardJsonSchema.CheckKeys(e.Raw);
            CardData card = null;
            if (e.Json != null) CardCatalogIO.TryToCard(e.Json, out card, errs);
            else errs.Add("카드를 읽지 못했습니다");

            string id = e.Json != null ? e.Json.id : null;
            string who = string.IsNullOrEmpty(id) ? e.Label : e.Label + " (" + id + ")";
            foreach (var m in errs) r.Error(who, m);
            if (string.IsNullOrEmpty(id)) continue;

            // 2) 중복 / 파일 이름
            string key = e.Tier + "|" + id;
            Entry prev;
            if (firstOf.TryGetValue(key, out prev)) r.Error(who, "카드번호 '" + id + "' 가 같은 위치의 다른 파일(" + prev.Label + ")과 중복됩니다");
            else firstOf[key] = e;
            if (!e.Bundle && Path.GetFileNameWithoutExtension(e.File) != id)
                r.Warn(who, "파일 이름이 카드번호와 다릅니다 (" + Path.GetFileName(e.File) + ")");
            if (string.IsNullOrEmpty(e.Json.colors)) r.Warn(who, "colors 가 비어 있어 None 으로 처리됩니다");

            // 3) 로더가 읽을 수 있는 카드만 의미 검사
            if (card != null && errs.Count == 0) CheckSemantics(e.Json, who, names, r);
        }
        return r;
    }

    static bool Is(string v, string name) { return string.Equals(v, name, StringComparison.OrdinalIgnoreCase); }

    static void CheckSemantics(CardJson j, string who, HashSet<string> names, Report r)
    {
        bool digimon = Is(j.type, "Digimon");
        bool egg = Is(j.type, "DigiEgg"), tamer = Is(j.type, "Tamer"), option = Is(j.type, "Option");

        if (j.cost < 0) r.Error(who, "cost 가 음수입니다");
        if (digimon)
        {
            if (j.level <= 0) r.Error(who, "디지몬인데 level 이 0 이하입니다");
            if (j.dp <= 0) r.Warn(who, "디지몬인데 dp 가 0 이하입니다");
            else if (j.dp % 1000 != 0) r.Warn(who, "dp " + j.dp + " 가 1000 단위가 아닙니다. 의도한 값인가요?");
        }
        else
        {
            if (j.dp != 0) r.Warn(who, "디지몬이 아닌 카드에 dp 가 있습니다 (" + j.dp + ")");
            if (!egg && j.level != 0) r.Warn(who, "디지몬이 아닌 카드에 level 이 있습니다 (" + j.level + ")");
        }
        if (egg && j.cost != 0) r.Warn(who, "디지타마인데 cost 가 0 이 아닙니다");
        if ((tamer || option || egg) && !string.IsNullOrEmpty(j.keywords) && !Is(j.keywords, "None"))
            r.Warn(who, "디지몬이 아닌 카드에 keywords 가 있습니다 (" + j.keywords + ")");
        if (egg && j.effects != null && j.effects.Length > 0) r.Warn(who, "디지타마에 effects 가 있습니다");
        if (option && (j.effects == null || j.effects.Length == 0)) r.Warn(who, "옵션 카드인데 effects 가 없습니다");

        if (j.evolve != null)
            for (int i = 0; i < j.evolve.Length; i++)
            {
                var e = j.evolve[i];
                string p = "evolve[" + i + "]";
                bool anyColor = !string.IsNullOrEmpty(e.colors) && !Is(e.colors, "None");
                bool specified = anyColor || e.level > 0 || !string.IsNullOrEmpty(e.name) || !string.IsNullOrEmpty(e.nameContains) || !string.IsNullOrEmpty(e.trait) || !string.IsNullOrEmpty(e.traitContains);
                if (!specified) r.Warn(who, p + " 에 조건이 하나도 없습니다 (어떤 카드에서도 진화할 수 없을 수 있습니다)");
                if (e.cost < 0) r.Error(who, p + ".cost 가 음수입니다");
                if (e.level > 0 && digimon && e.level >= j.level) r.Warn(who, p + ".level(" + e.level + ") 이 이 카드의 level(" + j.level + ") 이상입니다. 의도한 값인가요?");
                if (!string.IsNullOrEmpty(e.name) && !names.Contains(e.name)) r.Warn(who, p + ".name '" + e.name + "' 인 카드가 없습니다");
            }

        CheckEffects(j.effects, "effects", option, who, r);
        CheckEffects(j.inherited, "inherited", option, who, r);
    }

    static void CheckEffects(EffectJson[] list, string field, bool optionCard, string who, Report r)
    {
        if (list == null) return;
        for (int i = 0; i < list.Length; i++)
        {
            var e = list[i];
            string p = field + "[" + i + "]";
            bool inherited = field == "inherited";

            if ((Is(e.action, "EndAttack") || Is(e.action, "PlaySelf")) && !Is(e.trigger, "Security"))
                r.Warn(who, p + ": " + e.action + " 은(는) 보통 [시큐리티] 효과(trigger: Security)에 씁니다");
            // Raid 는 amount 를 쓰지 않는다 (엔진이 게임 상태로 선택지를 만든다)
            if ((Is(e.action, "Draw") || Is(e.action, "Recovery") || Is(e.action, "DpBoost") || Is(e.action, "DeleteDp")) && e.amount == 0)
                r.Warn(who, p + ": " + e.action + " 의 amount 가 0 입니다");
            if (e.amount < 0 && (Is(e.action, "Draw") || Is(e.action, "Recovery") || Is(e.action, "DeleteDp")))
                r.Error(who, p + ": " + e.action + " 의 amount 가 음수입니다");
            if (e.memoryCost < 0) r.Error(who, p + ".memoryCost 가 음수입니다");
            if ((e.memoryCost != 0 || e.restCost) && !Is(e.trigger, "Main"))
                r.Warn(who, p + ": memoryCost/restCost 는 trigger 가 Main 일 때만 쓰입니다");
            if (inherited && (Is(e.trigger, "Main") || Is(e.trigger, "Security")))
                r.Warn(who, p + ": 진화원 효과에 " + e.trigger + " 트리거가 쓰였습니다. 동작하지 않을 수 있습니다");
            if (optionCard && Is(e.trigger, "Main"))
                r.Warn(who, p + ": 옵션 카드의 효과는 OnPlay 로 씁니다 (Main 은 필드의 카드용)");
        }
    }

    // ====================== C# ↔ JSON 일치 검증 ======================
    /// <summary>C#로 정의된 카드(CardDatabase.All)와 카드별 JSON 파일을 필드 단위로 비교한다.
    /// 에디터 도메인을 막 다시 불러온 상태(Play 모드나 LoadExternal 호출을 거치지 않은 상태)에서 실행해야 C# 원본과 비교된다.</summary>
    public static Report Verify()
    {
        var r = new Report();
        var entries = Collect(r, false);
        var baseline = new Dictionary<string, string>();
        foreach (var c in CardDatabase.All) baseline[c.Id] = JsonUtility.ToJson(CardCatalogIO.ToJson(c));
        r.Cards = baseline.Count;

        var seen = new HashSet<string>();
        foreach (var e in entries)
        {
            if (e.Json == null || string.IsNullOrEmpty(e.Json.id)) continue;
            string id = e.Json.id;
            string who = e.Label + " (" + id + ")";
            string expected;
            if (!baseline.TryGetValue(id, out expected)) { r.Warn(who, "C# 카탈로그에 없는 카드입니다 (JSON에만 있음)"); continue; }
            seen.Add(id);
            CardData parsed;
            var perrs = new List<string>();
            if (!CardCatalogIO.TryToCard(e.Json, out parsed, perrs)) { r.Error(who, "JSON을 카드로 읽지 못했습니다: " + string.Join(" / ", perrs)); continue; }
            string actual = JsonUtility.ToJson(CardCatalogIO.ToJson(parsed));
            if (actual != expected) r.Error(who, "C# 정의와 다릅니다.\n  C#  : " + expected + "\n  JSON: " + actual);
        }
        foreach (var id in baseline.Keys)
            if (!seen.Contains(id)) r.Error(id, "카드별 JSON 파일이 없습니다");
        return r;
    }
}
