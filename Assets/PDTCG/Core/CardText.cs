using System.Text;

namespace DigiCore
{
    /// <summary>카드 정보창용 설명문 자동 생성. 효과 데이터(Trigger/Action/비용)에서 문장을 만든다. 현지화 시 이 파일만 교체.</summary>
    public static class CardText
    {
        public static string TypeName(CardType t)
        {
            switch (t) { case CardType.DigiEgg: return "디지타마"; case CardType.Digimon: return "디지몬"; case CardType.Tamer: return "테이머"; default: return "옵션"; }
        }

        public static string ColorName(CardColor c)
        {
            var parts = new System.Collections.Generic.List<string>();
            if ((c & CardColor.Red) != 0) parts.Add("빨강");
            if ((c & CardColor.Blue) != 0) parts.Add("파랑");
            if ((c & CardColor.Yellow) != 0) parts.Add("노랑");
            if ((c & CardColor.Green) != 0) parts.Add("초록");
            if ((c & CardColor.Black) != 0) parts.Add("검정");
            if ((c & CardColor.Purple) != 0) parts.Add("보라");
            if ((c & CardColor.White) != 0) parts.Add("하양");
            return parts.Count == 0 ? "무색" : string.Join("/", parts.ToArray());
        }

        public static string TriggerName(CardData card, Trigger t)
        {
            switch (t)
            {
                case Trigger.OnPlay: return card.Type == CardType.Option ? "[메인]" : "[등장 시]";
                case Trigger.OnDigivolve: return "[진화 시]";
                case Trigger.OnAttack: return "[어택 시]";
                case Trigger.OnDeletion: return "[소멸 시]";
                case Trigger.StartOfYourTurn: return "[자신의 턴 시작 시]";
                case Trigger.EndOfYourTurn: return "[자신의 턴 종료 시]";
                case Trigger.Security: return "[시큐리티]";
                case Trigger.StartOfOpponentsTurn: return "[상대의 턴 시작 시]";
                case Trigger.EndOfOpponentsTurn: return "[상대의 턴 종료 시]";
                case Trigger.EndOfEitherTurn: return "[서로의 턴 종료 시]";
                case Trigger.StartOfYourMainPhase: return "[자신의 메인 페이즈 시작 시]";
                case Trigger.StartOfOpponentsMainPhase: return "[상대의 메인 페이즈 시작 시]";
                default: return "[메인]";
            }
        }

        public static string ActionText(Effect e)
        {
            switch (e.Action)
            {
                case EffectAction.Draw: return "카드 " + e.Amount + "장을 드로우한다.";
                case EffectAction.Memory: return e.Amount >= 0 ? "메모리 +" + e.Amount + "." : "메모리 " + e.Amount + ".";
                case EffectAction.DpBoost: return "이 카드의 DP를 +" + e.Amount + " (이 턴 동안).";
                case EffectAction.Recovery: return "[리커버리 +" + e.Amount + "] 덱 위 " + e.Amount + "장을 시큐리티 위에 둔다.";
                case EffectAction.Raid: return "[진격] 메모리가 상대 쪽이면 이 디지몬으로 공격할 수 있다.";
                case EffectAction.PlaySelf: return "이 카드를 코스트를 지불하지 않고 등장시킨다.";
                case EffectAction.DeleteDp: return "DP " + e.Amount + " 이하의 상대 디지몬 1체를 소멸시킨다.";
                case EffectAction.EndAttack: return "이 어택을 종료한다.";
                case EffectAction.DelayedMemory: return "이 턴 종료 시, 메모리 " + (e.Amount >= 0 ? "+" : "") + e.Amount + ".";
            }
            return "";
        }

        public static string EffectLine(CardData card, Effect e)
        {
            var sb = new StringBuilder();
            sb.Append(TriggerName(card, e.Trigger));
            if (e.OncePerTurn) sb.Append("[턴에 1회]");
            sb.Append(' ');
            if (e.TriggerCondition == Condition.MemoryOnOpponentSide) sb.Append("메모리가 상대 쪽 1 이상일 때, ");   // 유발 조건
            if (e.Condition == Condition.MemoryOnOpponentSide) sb.Append("메모리가 상대 쪽 1 이상이면: ");              // 처리 조건
            if (e.RestCost) sb.Append("이 카드를 레스트: ");
            if (e.MemoryCost > 0) sb.Append("메모리 " + e.MemoryCost + " 지불: ");
            sb.Append(ActionText(e));
            return sb.ToString();
        }

        // 진화원 효과 한 줄 (이 카드가 진화원일 때 위 디지몬이 얻는 것)
        public static string InheritedEffectLine(CardData card, Effect e) { return "[진화원 효과] " + EffectLine(card, e); }

        public static System.Collections.Generic.List<string> InheritedLines(CardData d)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (d.InheritedKeywords != Keyword.None)
            {
                var tmp = new CardData { Keywords = d.InheritedKeywords };
                lines.Add("[진화원 효과] " + KeywordLine(tmp));
            }
            if (d.InheritedSecurityAttack != 0)
                lines.Add("[진화원 효과] [S어택 " + (d.InheritedSecurityAttack > 0 ? "+" : "") + d.InheritedSecurityAttack + "]");
            foreach (var e in d.Inherited) lines.Add(InheritedEffectLine(d, e));
            return lines;
        }

        /// <summary>진화원 목록 설명 (맨 위 진화원부터). 각 진화원 카드가 위 디지몬에게 주는 효과를 보여준다.</summary>
        public static string SourcesText(System.Collections.Generic.IList<CardData> sourcesTopFirst)
        {
            var sb = new StringBuilder();
            sb.Append("진화원 ").Append(sourcesTopFirst.Count).Append("장\n");
            foreach (var d in sourcesTopFirst)
            {
                sb.Append("• ").Append(d.Name);
                if (d.Type == CardType.Digimon || d.Type == CardType.DigiEgg) sb.Append(" (Lv.").Append(d.Level).Append(")");
                sb.Append('\n');
                var lines = InheritedLines(d);
                if (lines.Count == 0) sb.Append("   진화원 효과 없음\n");
                foreach (var l in lines) sb.Append("   ").Append(l).Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>진화 조건 한 줄: "빨강/파랑 Lv.3, 이름 [X], 특징 [Y] 포함 → 비용 2"</summary>
        public static string EvolveRuleText(EvolveRule r)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (r.Colors != CardColor.None || r.Level > 0)
                parts.Add((r.Colors != CardColor.None ? ColorName(r.Colors) + " " : "") + (r.Level > 0 ? "Lv." + r.Level : ""));
            if (r.Name != null) parts.Add("이름 [" + r.Name + "]");
            if (r.NameContains != null) parts.Add("이름에 [" + r.NameContains + "] 포함");
            if (r.Trait != null) parts.Add("특징 [" + r.Trait + "]");
            if (r.TraitContains != null) parts.Add("특징에 [" + r.TraitContains + "] 포함");
            return string.Join(", ", parts.ToArray()).Trim() + " → 비용 " + r.Cost;
        }

        /// <summary>카드 얼굴에 표시할 진화 비용 (예: "진화 2/3"). 진화 조건이 없으면 빈 문자열.</summary>
        public static string EvolveCostLabel(CardData d)
        {
            if (d.Type != CardType.Digimon || d.EvolveRules.Count == 0) return "";
            var costs = new System.Collections.Generic.List<int>();
            foreach (var r in d.EvolveRules) if (!costs.Contains(r.Cost)) costs.Add(r.Cost);
            costs.Sort();
            var s = new System.Collections.Generic.List<string>();
            foreach (var c in costs) s.Add(c.ToString());
            return "진화 " + string.Join("/", s.ToArray());
        }

        public static string KeywordLine(CardData d)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (d.Has(Keyword.Blocker)) parts.Add("[블로커]");
            if (d.Has(Keyword.Rush)) parts.Add("[속공]");
            if (d.Has(Keyword.Piercing)) parts.Add("[관통]");
            if (d.Has(Keyword.Jamming)) parts.Add("[재밍]");
            if (d.Has(Keyword.Reboot)) parts.Add("[재기동]");
            if (d.SecurityAttack != 0) parts.Add("[S어택 " + (d.SecurityAttack > 0 ? "+" : "") + d.SecurityAttack + "]");
            return string.Join(" ", parts.ToArray());
        }

        /// <summary>정보창 본문 (여러 줄)</summary>
        public static string Body(CardData d)
        {
            var sb = new StringBuilder();
            sb.Append(TypeName(d.Type)).Append(" / ").Append(ColorName(d.Colors));
            if (d.Type == CardType.Digimon || d.Type == CardType.DigiEgg) sb.Append(" / Lv.").Append(d.Level);
            sb.Append('\n');
            if (d.Type != CardType.DigiEgg) sb.Append("등장(사용) 코스트 ").Append(d.PlayCost);
            if (d.Type == CardType.Digimon) sb.Append("   DP ").Append(d.Dp);
            sb.Append('\n');
            string kw = KeywordLine(d);
            if (kw.Length > 0) sb.Append(kw).Append('\n');
            if (d.Traits.Count > 0) sb.Append("특징: ").Append(string.Join(" / ", d.Traits.ToArray())).Append('\n');
            foreach (var r in d.EvolveRules) sb.Append("진화: ").Append(EvolveRuleText(r)).Append('\n');
            sb.Append('\n');
            if (d.Effects.Count == 0) sb.Append("(효과 없음)");
            foreach (var e in d.Effects) sb.Append(EffectLine(d, e)).Append("\n\n");
            foreach (var l in InheritedLines(d)) sb.Append(l).Append("\n\n");
            return sb.ToString().TrimEnd();
        }
    }
}
