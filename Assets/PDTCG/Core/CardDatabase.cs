using System.Collections.Generic;

namespace DigiCore
{
    /// <summary>
    /// 샘플 카드 카탈로그 (오리지널 placeholder, 빨강/파랑). 실제로는 JSON/ScriptableObject에서 로드.
    /// 덱 빌더의 카드 풀이자 샘플 덱의 재료다. 같은 카드번호는 덱에 4장까지 (1-4-1-2-2).
    /// </summary>
    public static class CardDatabase
    {
        const CardColor R = CardColor.Red, B = CardColor.Blue;

        // ---------- 빌더 ----------
        public static Effect Fx(Trigger t, EffectAction a, int n, Condition c = Condition.None, bool once = false)
        {
            return new Effect { Trigger = t, Action = a, Amount = n, Condition = c, OncePerTurn = once };
        }

        static Effect Sec(EffectAction a, int n = 0) { return Fx(Trigger.Security, a, n); }

        static EvolveRule Evo(CardColor colors, int level, int cost, string name = null, string trait = null, string traitContains = null, string nameContains = null)
        {
            return new EvolveRule { Colors = colors, Level = level, Cost = cost, Name = name, Trait = trait, TraitContains = traitContains, NameContains = nameContains };
        }

        static CardData Mk(string id, string name, CardType type, CardColor color, int lv, int cost, int dp, Keyword kw, string traits, EvolveRule[] rules, Effect[] fx)
        {
            var c = new CardData { Id = id, Name = name, Type = type, Colors = color, Level = lv, PlayCost = cost, Dp = dp, Keywords = kw };
            if (!string.IsNullOrEmpty(traits)) c.Traits.AddRange(traits.Split('|'));
            if (rules != null) c.EvolveRules.AddRange(rules);
            if (fx != null) c.Effects.AddRange(fx);
            return c;
        }

        static CardData Dg(string id, string name, CardColor col, int lv, int cost, int dp, Keyword kw, string traits, EvolveRule[] rules, params Effect[] fx)
        { return Mk(id, name, CardType.Digimon, col, lv, cost, dp, kw, traits, rules, fx); }

        static CardData Eg(string id, string name, CardColor col) { return Mk(id, name, CardType.DigiEgg, col, 2, 0, 0, Keyword.None, "", null, null); }

        // 테스트/호환용 공개 헬퍼 (빨강, 레벨만 보는 단일 진화 조건)
        /// <summary>카탈로그에 카드를 등록/교체 (외부 JSON 로더가 사용)</summary>
        public static void Register(CardData c)
        {
            int i = All.FindIndex(x => x.Id == c.Id);
            if (i >= 0) All[i] = c; else All.Add(c);
            byId[c.Id] = c;
        }

        public static CardData Digimon(string id, string name, int lv, int cost, int dp, Keyword kw, int evoFrom, int evoCost, params Effect[] fx)
        {
            var rules = evoFrom > 0 ? new[] { Evo(R, evoFrom, evoCost) } : null;
            return Mk(id, name, CardType.Digimon, R, lv, cost, dp, kw, "", rules, fx);
        }

        public static CardData TamerCard(string id, string name, int cost, params Effect[] fx)
        { return Mk(id, name, CardType.Tamer, R, 0, cost, 0, Keyword.None, "테이머", null, fx); }

        public static CardData OptionCard(string id, string name, int cost, params Effect[] fx)
        { return Mk(id, name, CardType.Option, R, 0, cost, 0, Keyword.None, "", null, fx); }

        // 테스트용: 색을 지정한 옵션
        public static CardData Op2(string id, string name, CardColor color, int cost, params Effect[] fx)
        { return Mk(id, name, CardType.Option, color, 0, cost, 0, Keyword.None, "", null, fx); }

        static CardData Tm(string id, string name, CardColor col, int cost, params Effect[] fx)
        { return Mk(id, name, CardType.Tamer, col, 0, cost, 0, Keyword.None, "테이머", null, fx); }

        static CardData Op(string id, string name, CardColor col, int cost, params Effect[] fx)
        { return Mk(id, name, CardType.Option, col, 0, cost, 0, Keyword.None, "", null, fx); }

        // ---------- 빨강 ----------
        public static readonly CardData Egg = Eg("E-01", "Spark Egg", R);
        public static readonly CardData Flamekit = Dg("R-01", "Flamekit", R, 3, 3, 3000, Keyword.None, "용형|화염", new[] { Evo(R, 2, 0) });
        public static readonly CardData Sparkbit = Dg("R-02", "Sparkbit", R, 3, 2, 2000, Keyword.Blocker, "전기형", new[] { Evo(R, 2, 0) });
        public static readonly CardData Quickspark = Dg("R-03", "Quickspark", R, 3, 3, 2000, Keyword.Rush, "전기형", new[] { Evo(R, 2, 0) });
        public static readonly CardData Blazehound = Dg("R-04", "Blazehound", R, 4, 5, 5000, Keyword.None, "용형|화염",
            new[] { Evo(R, 3, 3), Evo(CardColor.None, 0, 1, name: "Flamekit") },                         // 이름 조건: Flamekit에서는 비용 1
            Fx(Trigger.OnAttack, EffectAction.DpBoost, 2000));
        public static readonly CardData Shieldling = Dg("R-05", "Shieldling", R, 4, 4, 4000, Keyword.Blocker | Keyword.Jamming, "수호형",
            new[] { Evo(R | B, 3, 2) },                                                                  // 여러 색 조건: 빨강 또는 파랑 Lv.3에서
            new Effect { Trigger = Trigger.Main, Action = EffectAction.DpBoost, Amount = 2000, MemoryCost = 1, OncePerTurn = true });
        public static readonly CardData Infernodrake = Dg("R-06", "Infernodrake", R, 5, 7, 7000, Keyword.Piercing, "용형|화염",
            new[] { Evo(R, 4, 3), Evo(CardColor.None, 0, 5, traitContains: "화염") },                    // 특징 조건: 특징에 "화염"을 포함하는 디지몬에서는 비용 5
            Fx(Trigger.OnDigivolve, EffectAction.Raid, 0));
        public static readonly CardData Tamer = Tm("R-07", "Rookie Tamer", R, 2,
            Fx(Trigger.OnPlay, EffectAction.Memory, 1),
            Fx(Trigger.EndOfYourTurn, EffectAction.Memory, 1, Condition.None, true),   // 턴 종료 시는 메모리가 상대 쪽일 때만 오므로 별도 조건이 필요 없다
            new Effect { Trigger = Trigger.Main, Action = EffectAction.Draw, Amount = 1, MemoryCost = 1, OncePerTurn = true });
        public static readonly CardData Rally = Op("R-08", "Rally", R, 1, Fx(Trigger.OnPlay, EffectAction.Draw, 2));
        public static readonly CardData GuardTamer = Tm("R-09", "Guard Tamer", R, 3, Fx(Trigger.OnPlay, EffectAction.Draw, 1), Sec(EffectAction.PlaySelf));
        public static readonly CardData FlameBurst = Op("R-10", "Flame Burst", R, 2, Fx(Trigger.OnPlay, EffectAction.Draw, 1), Sec(EffectAction.DeleteDp, 4000));
        public static readonly CardData BarrierMon = Dg("R-11", "Barrier Mon", R, 3, 2, 3000, Keyword.None, "수호형", new[] { Evo(R, 2, 0) }, Sec(EffectAction.EndAttack));
        public static readonly CardData Emberling = Dg("R-12", "Emberling", R, 3, 3, 3000, Keyword.None, "화염", new[] { Evo(R, 2, 0) });
        public static readonly CardData SurgeDrive = Op("R-14", "Surge Drive", R, 1, Fx(Trigger.OnPlay, EffectAction.Memory, 3), Fx(Trigger.OnPlay, EffectAction.DelayedMemory, -3));   // 보류 처리 예: 메모리 +3, 이 턴 종료 시 -3
        public static readonly CardData Scorchfang = Dg("R-13", "Scorchfang", R, 4, 5, 5000, Keyword.None, "화염", new[] { Evo(R, 3, 3) });

        // ---------- 파랑 ----------
        public static readonly CardData BlueEgg = Eg("E-02", "Drop Egg", B);
        public static readonly CardData Aquapup = Dg("B-01", "Aquapup", B, 3, 3, 3000, Keyword.None, "수생형", new[] { Evo(B, 2, 0) });
        public static readonly CardData Tidekit = Dg("B-02", "Tidekit", B, 3, 2, 2000, Keyword.Blocker, "수생형", new[] { Evo(B, 2, 0) });
        public static readonly CardData Bubblet = Dg("B-03", "Bubblet", B, 3, 3, 2000, Keyword.Rush, "수생형", new[] { Evo(B, 2, 0) });
        public static readonly CardData Wavehound = Dg("B-04", "Wavehound", B, 4, 5, 5000, Keyword.None, "수생형",
            new[] { Evo(B, 3, 3), Evo(CardColor.None, 0, 1, name: "Aquapup") });
        public static readonly CardData Frostling = Dg("B-05", "Frostling", B, 4, 4, 4000, Keyword.None, "수생형|빙결",
            new[] { Evo(B | R, 3, 2) });                                                                 // 파랑 또는 빨강 Lv.3에서
        public static readonly CardData Icefang = Dg("B-06", "Icefang", B, 4, 5, 5000, Keyword.Blocker, "빙결", new[] { Evo(B, 3, 3) });
        public static readonly CardData Tsunamidrake = Dg("B-07", "Tsunamidrake", B, 5, 7, 7000, Keyword.Piercing, "용형|수생형",
            new[] { Evo(B, 4, 3), Evo(CardColor.None, 0, 5, traitContains: "수생") });
        public static readonly CardData TideTamer = Tm("B-08", "Tide Tamer", B, 2, Fx(Trigger.OnPlay, EffectAction.Memory, 1));
        public static readonly CardData CoolOption = Op("B-09", "Cool Wave", B, 1, Fx(Trigger.OnPlay, EffectAction.Draw, 2));
        public static readonly CardData TideSurge = Op("B-10", "Tide Surge", B, 2, Fx(Trigger.OnPlay, EffectAction.Draw, 1), Sec(EffectAction.DeleteDp, 5000));
        public static readonly CardData SplashGuard = Dg("B-11", "Splash Guard", B, 3, 2, 3000, Keyword.None, "수호형", new[] { Evo(B, 2, 0) }, Sec(EffectAction.EndAttack));
        public static readonly CardData Mistling = Dg("B-12", "Mistling", B, 3, 3, 3000, Keyword.None, "빙결", new[] { Evo(B, 2, 0) });
        public static readonly CardData Rimeclaw = Dg("B-13", "Rimeclaw", B, 4, 5, 5000, Keyword.None, "빙결", new[] { Evo(B, 3, 3) });

        static CardDatabase()
        {
            // 진화원 효과 샘플: 위 디지몬이 얻는 효과
            Flamekit.Inherited.Add(Fx(Trigger.OnAttack, EffectAction.DpBoost, 1000));      // [진화원] 어택 시 DP +1000
            Sparkbit.InheritedKeywords = Keyword.Blocker;                                    // [진화원] 블로커
            Quickspark.InheritedSecurityAttack = 1;                                          // [진화원] S어택 +1
            Infernodrake.SecurityAttack = 1;                                                 // S어택 +1
            Infernodrake.Fx = "mega";                                                        // 특수 연출
            Tsunamidrake.SecurityAttack = 1;
            Tsunamidrake.Fx = "mega";
            Aquapup.Inherited.Add(Fx(Trigger.OnAttack, EffectAction.DpBoost, 1000));
        }

        /// <summary>전체 카드 (디지타마 포함). 덱 빌더의 카드 풀.</summary>
        public static readonly List<CardData> All = new List<CardData>
        {
            Egg, Flamekit, Sparkbit, Quickspark, BarrierMon, Emberling, Blazehound, Shieldling, Scorchfang, Infernodrake, Tamer, GuardTamer, Rally, SurgeDrive, FlameBurst,
            BlueEgg, Aquapup, Tidekit, Bubblet, SplashGuard, Mistling, Wavehound, Frostling, Icefang, Rimeclaw, Tsunamidrake, TideTamer, CoolOption, TideSurge
        };

        static readonly Dictionary<string, CardData> byId = BuildIndex();
        static Dictionary<string, CardData> BuildIndex() { var d = new Dictionary<string, CardData>(); foreach (var c in All) d[c.Id] = c; return d; }

        public static CardData ById(string id) { CardData c; return byId.TryGetValue(id, out c) ? c : null; }

        // ---------- 샘플 덱 ----------
        static DeckList Make(string name, string deck, string eggs)
        {
            var d = new DeckList { Name = name };
            foreach (var kv in deck.Split(',')) { var p = kv.Split('*'); d.Cards[p[0]] = int.Parse(p[1]); }
            foreach (var kv in eggs.Split(',')) { var p = kv.Split('*'); d.Eggs[p[0]] = int.Parse(p[1]); }
            return d;
        }

        public static DeckList SampleRed()
        {
            return Make("샘플 덱 (빨강)", "R-01*4,R-02*4,R-03*4,R-11*4,R-12*4,R-04*4,R-05*4,R-13*4,R-06*3,R-07*4,R-09*3,R-08*2,R-14*2,R-10*4", "E-01*4");
        }

        public static DeckList SampleBlue()
        {
            return Make("샘플 덱 (파랑)", "B-01*4,B-02*4,B-03*4,B-11*4,B-12*4,B-04*4,B-05*4,B-06*4,B-13*3,B-07*3,B-08*4,B-09*4,B-10*4", "E-02*4");
        }

        public static List<CardData> BuildDeck() { return SampleRed().ToCards(false); }
        public static List<CardData> BuildEggDeck() { return SampleRed().ToCards(true); }
    }
}
