using System;
using System.Collections.Generic;

namespace DigiCore
{
    public enum CardType { DigiEgg, Digimon, Tamer, Option }

    [Flags] public enum CardColor { None = 0, Red = 1, Blue = 2, Yellow = 4, Green = 8, Black = 16, Purple = 32, White = 64 }

    [Flags] public enum Keyword { None = 0, Blocker = 1, Rush = 2, Piercing = 4, Jamming = 8, Reboot = 16 }

    // 효과 타이밍 (종합룰 15-16). OnPlay는 옵션 카드에서는 [메인] 효과로 취급.
    public enum Trigger { OnPlay, OnDigivolve, OnAttack, OnDeletion, StartOfYourTurn, EndOfYourTurn, Main, Security,
        StartOfOpponentsTurn, EndOfOpponentsTurn, EndOfEitherTurn, StartOfYourMainPhase, StartOfOpponentsMainPhase }   // Main = 메인 페이즈에 직접 발동, Security = 시큐리티 체크로 공개되었을 때. 나머지는 턴 진행 타이밍 (15-16-11~13)

    public enum EffectAction
    {
        Draw, Memory, DpBoost, Recovery, Raid,
        PlaySelf,     // [시큐리티] 이 카드를 코스트 없이 등장 (디지몬/테이머)
        DeleteDp,     // Amount 이하 DP의 상대 디지몬 1체를 소멸 (여러 체면 선택)
        EndAttack,    // 이 어택을 즉시 종료 (15-15-1)
        DelayedMemory // 보류 처리 (18-1): 이 턴 종료 시 메모리 N (Amount는 음수 가능). 턴 종료 시 타이밍에 다른 효과와 같이 처리
    }

    public enum Condition { None, MemoryOnOpponentSide }

    // 데이터 드리븐 효과: JSON/ScriptableObject로 그대로 직렬화 가능
    public class Effect
    {
        public Trigger Trigger;
        public EffectAction Action;
        public int Amount;
        public Condition TriggerCondition; // 유발 조건 (15-5): 타이밍이 되어 유발될 때 판정. 유발된 뒤에는 상황이 바뀌어도 유발된 채로 남는다 (15-8-3-6)
        public Condition Condition;      // 처리 조건 (15-6, 15-8-3-9): 효과를 발휘하는 시점에 판정. 만족하지 못하면 발휘되지 않는다
        public bool OncePerTurn;         // [턴에 1회] (15-14-1)
        public int MemoryCost;           // [메인] 발동 비용: 메모리 지불
        public bool RestCost;            // [메인] 발동 비용: 이 카드를 레스트
    }

    /// <summary>
    /// 진화 조건 (2-3-5). 지정한 항목은 모두 만족해야 한다 (AND). 지정하지 않은 항목은 무시.
    /// 색은 여러 개를 지정하면 "AA/BB" = 하나만 만족해도 된다 (4-24).
    /// </summary>
    public class EvolveRule
    {
        public CardColor Colors;         // None = 색 무관. 여러 색 = 그중 하나
        public int Level;                // 0 = Lv. 무관
        public string Name;              // 이름이 정확히 일치 (「X」)
        public string NameContains;      // 이름에 포함 (이름에 「X」를 포함)
        public string Trait;             // 특징이 정확히 일치 (특징에 「X」를 가짐)
        public string TraitContains;     // 특징에 포함 (특징에 「X」를 포함)
        public int Cost;

        public bool IsSpecified
        {
            get { return Colors != CardColor.None || Level > 0 || Name != null || NameContains != null || Trait != null || TraitContains != null; }
        }

        /// <summary>진화 대상(맨 위 카드)이 이 조건을 만족하는가. 다색 카드는 가진 모든 색으로 취급 (2-4-3-1).</summary>
        public bool Accepts(CardData top)
        {
            if (!IsSpecified) return false;
            if (Level > 0 && top.Level != Level) return false;
            if (Colors != CardColor.None && (Colors & top.Colors) == 0) return false;
            if (Name != null && top.Name != Name) return false;
            if (NameContains != null && top.Name.IndexOf(NameContains, StringComparison.Ordinal) < 0) return false;
            if (Trait != null && !top.Traits.Contains(Trait)) return false;
            if (TraitContains != null && !top.Traits.Exists(x => x.IndexOf(TraitContains, StringComparison.Ordinal) >= 0)) return false;
            return true;
        }
    }

    public class CardData
    {
        public string Id, Name;
        public CardType Type;
        public CardColor Colors;
        public int Level, PlayCost, Dp;
        public Keyword Keywords;
        public List<string> Traits = new List<string>();   // 특징 (형태/속성/타입 등)
        public int SecurityAttack;       // ≪S 어택±N≫
        public string Fx;                // 특수 연출 ID (비어 있으면 일반 연출)
        public string Art;               // 카드 이미지 파일 이름 (비어 있으면 카드번호 Id를 사용)

        // 진화원 효과: 이 카드가 '진화원'으로 깔려 있을 때, 그 위 디지몬이 얻는 효과 (맨 위 카드의 진화원 효과는 적용되지 않음)
        public List<Effect> Inherited = new List<Effect>();
        public Keyword InheritedKeywords;
        public int InheritedSecurityAttack;
        public List<EvolveRule> EvolveRules = new List<EvolveRule>();
        public List<Effect> Effects = new List<Effect>();

        public bool Has(Keyword k) { return (Keywords & k) != 0; }
        public CardData Clone() { return (CardData)MemberwiseClone(); }
    }
}
