using System;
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
///  - 불러오기: Resources/CardData/cards.json 과 {persistentDataPath}/cards.json 을 읽어 카탈로그에 등록 (같은 Id면 교체)
/// 형식은 프로젝트의 CARDS.md 참고.
/// </summary>
public static class CardCatalogIO
{
    public static string ExternalPath { get { return Path.Combine(Application.persistentDataPath, "cards.json"); } }
    public static string SamplePath { get { return Path.Combine(Application.persistentDataPath, "cards.sample.json"); } }

    static T Parse<T>(string s, T def) where T : struct
    {
        if (string.IsNullOrEmpty(s)) return def;
        try { return (T)Enum.Parse(typeof(T), s, true); }
        catch { Debug.LogWarning("카드 JSON: '" + s + "' 은(는) " + typeof(T).Name + " 값이 아닙니다"); return def; }
    }

    static string Nz(string s) { return string.IsNullOrEmpty(s) ? null : s; }

    // ---------- JSON → 카드 ----------
    static Effect ToEffect(EffectJson e)
    {
        return new Effect
        {
            Trigger = Parse(e.trigger, Trigger.OnPlay), Action = Parse(e.action, EffectAction.Draw), Condition = Parse(e.condition, Condition.None), TriggerCondition = Parse(e.triggerCondition, Condition.None),
            Amount = e.amount, MemoryCost = e.memoryCost, RestCost = e.restCost, OncePerTurn = e.oncePerTurn
        };
    }

    public static CardData ToCard(CardJson j)
    {
        var c = new CardData
        {
            Id = j.id, Name = j.name, Type = Parse(j.type, CardType.Digimon), Colors = Parse(j.colors, CardColor.None),
            Level = j.level, PlayCost = j.cost, Dp = j.dp, Keywords = Parse(j.keywords, Keyword.None), SecurityAttack = j.securityAttack,
            Art = Nz(j.art), Fx = Nz(j.fx), InheritedKeywords = Parse(j.inheritedKeywords, Keyword.None), InheritedSecurityAttack = j.inheritedSecurityAttack
        };
        if (j.traits != null) c.Traits.AddRange(j.traits);
        if (j.evolve != null)
            foreach (var r in j.evolve)
                c.EvolveRules.Add(new EvolveRule
                {
                    Colors = Parse(r.colors, CardColor.None), Level = r.level, Cost = r.cost,
                    Name = Nz(r.name), NameContains = Nz(r.nameContains), Trait = Nz(r.trait), TraitContains = Nz(r.traitContains)
                });
        if (j.effects != null) foreach (var e in j.effects) c.Effects.Add(ToEffect(e));
        if (j.inherited != null) foreach (var e in j.inherited) c.Inherited.Add(ToEffect(e));
        return c;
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

    static int Apply(string text, string source)
    {
        int n = 0;
        try
        {
            var f = JsonUtility.FromJson<CardFile>(text);
            if (f == null || f.cards == null) return 0;
            foreach (var j in f.cards)
            {
                if (string.IsNullOrEmpty(j.id) || string.IsNullOrEmpty(j.name)) { Debug.LogWarning("카드 JSON(" + source + "): id/name 이 비어 있는 카드를 건너뜁니다"); continue; }
                CardDatabase.Register(ToCard(j));
                n++;
            }
        }
        catch (Exception ex) { Debug.LogWarning("카드 JSON(" + source + ") 읽기 실패: " + ex.Message); }
        return n;
    }

    /// <summary>Resources/CardData/cards.json → persistentDataPath/cards.json 순서로 읽어 카탈로그에 등록. 등록한 카드 수를 돌려준다.</summary>
    public static int LoadExternal()
    {
        int n = 0;
        var ta = Resources.Load<TextAsset>("CardData/cards");
        if (ta != null) n += Apply(ta.text, "Resources/CardData/cards");
        if (File.Exists(ExternalPath)) n += Apply(File.ReadAllText(ExternalPath), ExternalPath);
        return n;
    }
}
