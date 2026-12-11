using System;
using System.Collections.Generic;
using System.IO;
using DigiCore;
using UnityEngine;

// ---- JSON 형식 (JsonUtility용). 열거형은 이름 문자열로 적어서 사람이 읽고 고칠 수 있게 한다. ----
[Serializable] public class EffectJson { public string trigger, action, condition, triggerCondition; public int amount, memoryCost; public bool restCost, oncePerTurn; }
[Serializable] public class EvolveJson { public string colors, name, nameContains, trait, traitContains; public int level, cost; }
[Serializable]
public class CardJson
{
    public string id, name, type, colors, keywords, art, fx, inheritedKeywords;
    public int level, cost, dp, securityAttack, inheritedSecurityAttack;
    public string[] traits;
    public EvolveJson[] evolve;
    public EffectJson[] effects, inherited;
}
[Serializable] public class CardFile { public CardJson[] cards; }

/// <summary>
/// 카드 데이터 JSON 입출력.
///  - 내보내기: 지금 카탈로그 전체를 {persistentDataPath}/cards.sample.json 으로 저장 (카드 추가/수정용 템플릿)
///  - 불러오기(엄격): 아래 위치의 카드 JSON을 읽어 카탈로그에 등록한다. 같은 카드번호는 나중에 읽은 위치가 덮어쓴다.
///      Resources/CardData/cards.json → Resources/CardData/Cards/**/*.json → {persistentDataPath}/cards.json → {persistentDataPath}/Cards/**/*.json
///    파일 하나에 카드 한 장({ "id": ... }) 또는 여러 장({ "cards": [...] })을 쓸 수 있다.
///
/// 엄격 모드: 문법 오류, 알 수 없는 키(오타), 값 타입 오류, 잘못된 enum 값, 필수 값(id, name, type, 효과의 trigger/action) 누락,
/// 같은 위치 안의 카드번호 중복이 있으면 **그 카드를 오류 로그(파일, 카드번호, 이유)와 함께 건너뛴다.**
/// 잘못된 값을 기본값으로 바꿔 몰래 등록하지 않는다. 같은 파일의 다른 카드는 계속 읽는다.
/// </summary>
public static class CardCatalogIO
{
    public static string ExternalPath { get { return Path.Combine(Application.persistentDataPath, "cards.json"); } }
    public static string SamplePath { get { return Path.Combine(Application.persistentDataPath, "cards.sample.json"); } }

    /// <summary>카드 한 장당 JSON 파일을 두는 외부 폴더 (하위 폴더 포함 *.json 전부 읽는다)</summary>
    public static string ExternalCardsFolder { get { return Path.Combine(Application.persistentDataPath, "Cards"); } }

    /// <summary>마지막 LoadExternal에서 오류로 건너뛴 카드(또는 파일) 수</summary>
    public static int LastSkipped { get; private set; }

    static string Nz(string s) { return string.IsNullOrEmpty(s) ? null : s; }

    // ---------- JSON → 카드 (엄격) ----------
    static bool ParseEnum<T>(string s, T def, bool required, string field, List<string> errs, out T value) where T : struct
    {
        value = def;
        if (string.IsNullOrEmpty(s))
        {
            if (!required) return true;
            errs.Add(field + " 이(가) 비어 있습니다 (필수)");
            return false;
        }
        int num;
        if (int.TryParse(s.Trim(), out num)) { errs.Add(field + " 에 숫자 대신 이름을 쓰세요 ('" + s + "')"); return false; }
        T v;
        if (Enum.TryParse(s, true, out v)) { value = v; return true; }
        errs.Add(field + " '" + s + "' 은(는) " + typeof(T).Name + " 값이 아닙니다 (가능한 값: " + string.Join(", ", Enum.GetNames(typeof(T))) + ")");
        return false;
    }

    static Effect ToEffect(EffectJson e, string field, List<string> errs)
    {
        Trigger trigger; EffectAction action; Condition cond, tcond;
        ParseEnum(e.trigger, Trigger.OnPlay, true, field + ".trigger", errs, out trigger);
        ParseEnum(e.action, EffectAction.Draw, true, field + ".action", errs, out action);
        ParseEnum(e.condition, Condition.None, false, field + ".condition", errs, out cond);
        ParseEnum(e.triggerCondition, Condition.None, false, field + ".triggerCondition", errs, out tcond);
        return new Effect
        {
            Trigger = trigger, Action = action, Condition = cond, TriggerCondition = tcond,
            Amount = e.amount, MemoryCost = e.memoryCost, RestCost = e.restCost, OncePerTurn = e.oncePerTurn
        };
    }

    /// <summary>
    /// 카드 JSON을 카드로 바꾼다. 문제가 하나라도 있으면 false를 돌려주고 이유를 errors에 추가한다 (이때 card는 null).
    /// 잘못된 값을 기본값으로 대체하지 않는다.
    /// </summary>
    public static bool TryToCard(CardJson j, out CardData card, List<string> errors)
    {
        card = null;
        int start = errors.Count;
        if (string.IsNullOrEmpty(j.id)) errors.Add("id 가 비어 있습니다");
        if (string.IsNullOrEmpty(j.name)) errors.Add("name 이 비어 있습니다");

        CardType type; CardColor colors; Keyword kw, ikw;
        ParseEnum(j.type, CardType.Digimon, true, "type", errors, out type);
        ParseEnum(j.colors, CardColor.None, false, "colors", errors, out colors);
        ParseEnum(j.keywords, Keyword.None, false, "keywords", errors, out kw);
        ParseEnum(j.inheritedKeywords, Keyword.None, false, "inheritedKeywords", errors, out ikw);

        var c = new CardData
        {
            Id = j.id, Name = j.name, Type = type, Colors = colors,
            Level = j.level, PlayCost = j.cost, Dp = j.dp, Keywords = kw, SecurityAttack = j.securityAttack,
            Art = Nz(j.art), Fx = Nz(j.fx), InheritedKeywords = ikw, InheritedSecurityAttack = j.inheritedSecurityAttack
        };
        if (j.traits != null)
            for (int i = 0; i < j.traits.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(j.traits[i])) errors.Add("traits[" + i + "] 가 비어 있습니다");
                else c.Traits.Add(j.traits[i]);
            }
        if (j.evolve != null)
            for (int i = 0; i < j.evolve.Length; i++)
            {
                var r = j.evolve[i];
                CardColor rc;
                ParseEnum(r.colors, CardColor.None, false, "evolve[" + i + "].colors", errors, out rc);
                c.EvolveRules.Add(new EvolveRule
                {
                    Colors = rc, Level = r.level, Cost = r.cost,
                    Name = Nz(r.name), NameContains = Nz(r.nameContains), Trait = Nz(r.trait), TraitContains = Nz(r.traitContains)
                });
            }
        if (j.effects != null) for (int i = 0; i < j.effects.Length; i++) c.Effects.Add(ToEffect(j.effects[i], "effects[" + i + "]", errors));
        if (j.inherited != null) for (int i = 0; i < j.inherited.Length; i++) c.Inherited.Add(ToEffect(j.inherited[i], "inherited[" + i + "]", errors));

        if (errors.Count > start) return false;
        card = c;
        return true;
    }

    // ---------- 카드 → JSON ----------
    static EffectJson ToJson(Effect e)
    {
        return new EffectJson
        {
            trigger = e.Trigger.ToString(), action = e.Action.ToString(), condition = e.Condition.ToString(), triggerCondition = e.TriggerCondition.ToString(),
            amount = e.Amount, memoryCost = e.MemoryCost, restCost = e.RestCost, oncePerTurn = e.OncePerTurn
        };
    }

    public static CardJson ToJson(CardData c)
    {
        var j = new CardJson
        {
            id = c.Id, name = c.Name, type = c.Type.ToString(), colors = c.Colors.ToString(), keywords = c.Keywords.ToString(),
            level = c.Level, cost = c.PlayCost, dp = c.Dp, securityAttack = c.SecurityAttack, art = c.Art ?? "", fx = c.Fx ?? "",
            inheritedKeywords = c.InheritedKeywords.ToString(), inheritedSecurityAttack = c.InheritedSecurityAttack,
            traits = c.Traits.ToArray()
        };
        j.evolve = new EvolveJson[c.EvolveRules.Count];
        for (int i = 0; i < j.evolve.Length; i++)
        {
            var r = c.EvolveRules[i];
            j.evolve[i] = new EvolveJson { colors = r.Colors.ToString(), level = r.Level, cost = r.Cost, name = r.Name ?? "", nameContains = r.NameContains ?? "", trait = r.Trait ?? "", traitContains = r.TraitContains ?? "" };
        }
        j.effects = new EffectJson[c.Effects.Count];
        for (int i = 0; i < j.effects.Length; i++) j.effects[i] = ToJson(c.Effects[i]);
        j.inherited = new EffectJson[c.Inherited.Count];
        for (int i = 0; i < j.inherited.Length; i++) j.inherited[i] = ToJson(c.Inherited[i]);
        return j;
    }

    // ---------- 입출력 ----------
    /// <summary>템플릿 JSON 저장 + 이미지 폴더 생성. 저장된 경로를 돌려준다.</summary>
    public static string ExportSample()
    {
        var file = new CardFile { cards = new CardJson[CardDatabase.All.Count] };
        for (int i = 0; i < file.cards.Length; i++) file.cards[i] = ToJson(CardDatabase.All[i]);
        Directory.CreateDirectory(Application.persistentDataPath);
        Directory.CreateDirectory(CardArt.ExternalFolder);
        File.WriteAllText(SamplePath, JsonUtility.ToJson(file, true));
        return SamplePath;
    }

    static void Reject(string source, string id, IEnumerable<string> errs)
    {
        LastSkipped++;
        Debug.LogError("카드 JSON(" + source + ")" + (string.IsNullOrEmpty(id) ? "" : " [" + id + "]") + " 건너뜀: " + string.Join(" / ", errs));
    }

    /// <summary>
    /// 읽을 수 있는 모든 카드 JSON을 카탈로그에 등록한다. 등록한 카드 수를 돌려주고, 오류로 건너뛴 수는 LastSkipped에 남는다.
    /// 나중에 읽은 쪽이 같은 카드번호를 덮어쓴다 (C# 기본 카탈로그 &lt; Resources 묶음 &lt; Resources 카드별 &lt; 외부 묶음 &lt; 외부 카드별).
    /// </summary>
    public static int LoadExternal()
    {
        LastSkipped = 0;
        int n = 0;
        var ta = Resources.Load<TextAsset>("CardData/cards");
        if (ta != null) n += ApplyText(ta.text, "Resources/CardData/cards", null);
        n += LoadResourceCardFiles(new HashSet<string>());
        if (File.Exists(ExternalPath)) n += ApplyText(File.ReadAllText(ExternalPath), ExternalPath, null);
        n += LoadExternalCardFiles(new HashSet<string>());
        if (LastSkipped > 0)
            Debug.LogError("카드 JSON 오류로 " + LastSkipped + "건을 불러오지 못했습니다. 위의 오류 로그를 확인하세요. (에디터 메뉴: PDTCG/카드/카드 데이터 검사)");
        return n;
    }

    /// <summary>한 파일의 텍스트를 읽는다. { "cards": [...] } 묶음이면 카드마다, 아니면 카드 한 장으로 처리한다.</summary>
    static int ApplyText(string text, string source, HashSet<string> seen)
    {
        object raw;
        try { raw = CardJsonSchema.ParseRaw(text); }
        catch (Exception ex) { LastSkipped++; Debug.LogError("카드 JSON(" + source + ") 문법 오류로 파일 전체를 건너뜁니다: " + ex.Message); return 0; }
        var obj = raw as Dictionary<string, object>;
        if (obj == null) { LastSkipped++; Debug.LogError("카드 JSON(" + source + ") 최상위가 객체({})가 아니라서 건너뜁니다"); return 0; }

        if (obj.ContainsKey("cards"))
        {
            var arr = obj["cards"] as List<object>;
            CardFile cf = null;
            string readErr = null;
            try { cf = JsonUtility.FromJson<CardFile>(text); } catch (Exception ex) { readErr = ex.Message; }
            if (arr == null || cf == null || cf.cards == null)
            {
                LastSkipped++;
                Debug.LogError("카드 JSON(" + source + ") 'cards' 를 배열([])로 읽지 못해 건너뜁니다" + (readErr != null ? ": " + readErr : ""));
                return 0;
            }
            int n = 0, count = Math.Min(arr.Count, cf.cards.Length);
            for (int i = 0; i < count; i++) if (ApplyOne(arr[i], cf.cards[i], source + "[" + i + "]", seen)) n++;
            return n;
        }

        CardJson single = null;
        string err = null;
        try { single = JsonUtility.FromJson<CardJson>(text); } catch (Exception ex) { err = ex.Message; }
        if (single == null)
        {
            var errs = CardJsonSchema.CheckKeys(obj);
            errs.Add("JsonUtility 로 읽지 못했습니다" + (err != null ? ": " + err : ""));
            Reject(source, null, errs);
            return 0;
        }
        return ApplyOne(obj, single, source, seen) ? 1 : 0;
    }

    static bool ApplyOne(object rawNode, CardJson j, string source, HashSet<string> seen)
    {
        var errs = CardJsonSchema.CheckKeys(rawNode);   // 알 수 없는 키(오타), 값 타입 오류
        CardData card = null;
        if (j == null) errs.Add("카드를 읽지 못했습니다");
        else if (TryToCard(j, out card, errs) && errs.Count == 0)
        {
            if (seen != null && !seen.Add(j.id)) errs.Add("카드번호 '" + j.id + "' 가 같은 위치의 다른 파일과 중복됩니다 (먼저 읽은 쪽을 유지)");
            else { CardDatabase.Register(card); return true; }
        }
        Reject(source, j != null ? j.id : null, errs);
        return false;
    }

    static int LoadResourceCardFiles(HashSet<string> seen)
    {
        int n = 0;
        var all = Resources.LoadAll<TextAsset>("CardData/Cards");   // 하위 폴더 포함
        Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));   // 읽는 순서를 고정해 중복 처리 결과가 매번 같게
        foreach (var t in all) n += ApplyText(t.text, "Resources/CardData/Cards/" + t.name, seen);
        return n;
    }

    static int LoadExternalCardFiles(HashSet<string> seen)
    {
        var dir = ExternalCardsFolder;
        if (!Directory.Exists(dir)) return 0;
        int n = 0;
        var files = Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);
        foreach (var f in files) n += ApplyText(File.ReadAllText(f), f, seen);
        return n;
    }
}
