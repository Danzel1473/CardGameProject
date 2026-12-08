using System.Collections.Generic;

namespace DigiCore
{
    /// <summary>덱 구축 규칙 (종합룰 1-4-1): 덱 정확히 50장, 디지타마 덱 5장 이하, 같은 카드번호 4장까지</summary>
    public static class DeckValidator
    {
        public static List<string> Validate(List<CardData> deck, List<CardData> eggs)
        {
            var errors = new List<string>();
            if (deck.Count != 50) errors.Add("덱은 정확히 50장이어야 합니다 (현재 " + deck.Count + ")");
            if (eggs.Count > 5) errors.Add("디지타마 덱은 5장 이하여야 합니다 (현재 " + eggs.Count + ")");
            Count(deck, "덱", errors); Count(eggs, "디지타마 덱", errors);
            foreach (var c in deck) if (c.Type == CardType.DigiEgg) errors.Add("덱에 디지타마 카드 불가: " + c.Id);
            foreach (var c in eggs) if (c.Type != CardType.DigiEgg) errors.Add("디지타마 덱에 디지타마 외 카드 불가: " + c.Id);
            return errors;
        }

        static void Count(List<CardData> list, string zone, List<string> errors)
        {
            var n = new Dictionary<string, int>();
            foreach (var c in list) { int v; n.TryGetValue(c.Id, out v); n[c.Id] = v + 1; }
            foreach (var kv in n) if (kv.Value > 4) errors.Add(zone + ": " + kv.Key + " " + kv.Value + "장 (최대 4장)");
        }
    }
}
