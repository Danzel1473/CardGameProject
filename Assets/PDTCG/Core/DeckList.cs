using System;
using System.Collections.Generic;
using System.Text;

namespace DigiCore
{
    /// <summary>
    /// 플레이어가 구축한 덱 (카드번호별 장수). 덱 빌더/저장/대전 시작에 쓰이는 순수 데이터.
    /// 덱(50장)과 디지타마 덱(5장 이하)을 따로 센다 (1-4-1).
    /// </summary>
    public class DeckList
    {
        public string Name = "새 덱";
        public Dictionary<string, int> Cards = new Dictionary<string, int>();   // 디지타마 외
        public Dictionary<string, int> Eggs = new Dictionary<string, int>();    // 디지타마

        public int DeckCount { get { return Sum(Cards); } }
        public int EggCount { get { return Sum(Eggs); } }

        static int Sum(Dictionary<string, int> d) { int n = 0; foreach (var v in d.Values) n += v; return n; }

        public int CountOf(string id)
        {
            int n;
            if (Cards.TryGetValue(id, out n)) return n;
            return Eggs.TryGetValue(id, out n) ? n : 0;
        }

        /// <summary>카드 1장 추가. 같은 번호 4장 / 덱 50장 / 디지타마 덱 5장 제한을 넘으면 false.</summary>
        public bool Add(CardData c, int ownedLimit = 4)
        {
            var map = c.Type == CardType.DigiEgg ? Eggs : Cards;
            int cur = CountOf(c.Id);
            int cap = c.Type == CardType.DigiEgg ? 5 : 50;
            if (cur >= 4 || cur >= ownedLimit) return false;
            if ((c.Type == CardType.DigiEgg ? EggCount : DeckCount) >= cap) return false;
            map[c.Id] = cur + 1;
            return true;
        }

        public bool Remove(CardData c)
        {
            var map = c.Type == CardType.DigiEgg ? Eggs : Cards;
            int cur;
            if (!map.TryGetValue(c.Id, out cur) || cur <= 0) return false;
            if (cur == 1) map.Remove(c.Id); else map[c.Id] = cur - 1;
            return true;
        }

        public List<CardData> ToCards(bool eggs)
        {
            var list = new List<CardData>();
            foreach (var kv in eggs ? Eggs : Cards)
            {
                var c = CardDatabase.ById(kv.Key);
                if (c == null) continue;
                for (int i = 0; i < kv.Value; i++) list.Add(c);
            }
            return list;
        }

        /// <summary>구축 규칙 위반 목록 (비어 있으면 대전에 쓸 수 있는 덱)</summary>
        public List<string> Validate() { return DeckValidator.Validate(ToCards(false), ToCards(true)); }
        public bool IsValid { get { return Validate().Count == 0; } }

        public DeckList Clone()
        {
            var d = new DeckList { Name = Name };
            foreach (var kv in Cards) d.Cards[kv.Key] = kv.Value;
            foreach (var kv in Eggs) d.Eggs[kv.Key] = kv.Value;
            return d;
        }

        // ---- 저장 형식: "이름|id*장수,id*장수|id*장수"  (여러 덱은 줄바꿈으로 구분) ----
        public string Serialize()
        {
            return Name.Replace("|", " ").Replace("\n", " ") + "|" + Join(Cards) + "|" + Join(Eggs);
        }

        static string Join(Dictionary<string, int> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) { if (sb.Length > 0) sb.Append(','); sb.Append(kv.Key).Append('*').Append(kv.Value); }
            return sb.ToString();
        }

        public static DeckList Parse(string line)
        {
            var parts = line.Split('|');
            var d = new DeckList { Name = parts.Length > 0 && parts[0].Length > 0 ? parts[0] : "새 덱" };
            if (parts.Length > 1) Fill(d.Cards, parts[1]);
            if (parts.Length > 2) Fill(d.Eggs, parts[2]);
            return d;
        }

        static void Fill(Dictionary<string, int> map, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            foreach (var kv in s.Split(','))
            {
                var p = kv.Split('*');
                int n;
                if (p.Length == 2 && int.TryParse(p[1], out n) && n > 0 && CardDatabase.ById(p[0]) != null) map[p[0]] = Math.Min(n, 4);
            }
        }

        public static string SerializeAll(IList<DeckList> decks)
        {
            var sb = new StringBuilder();
            foreach (var d in decks) { if (sb.Length > 0) sb.Append('\n'); sb.Append(d.Serialize()); }
            return sb.ToString();
        }

        public static List<DeckList> ParseAll(string text)
        {
            var list = new List<DeckList>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (var line in text.Split('\n')) if (line.Trim().Length > 0) list.Add(Parse(line));
            return list;
        }
    }
}
