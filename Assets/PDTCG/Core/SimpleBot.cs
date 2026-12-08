using System;
using System.Collections.Generic;

namespace DigiCore
{
    /// <summary>가중치 랜덤 봇 (프로토타입/테스트용). 합법 액션 중에서만 고른다.</summary>
    public static class SimpleBot
    {
        static int Weight(ActionType t)
        {
            switch (t)
            {
                case ActionType.Hatch: case ActionType.MoveBreeding: return 6;
                case ActionType.Attack: case ActionType.RaidAttack: return 5;
                case ActionType.Digivolve: return 4;
                case ActionType.PlayCard: case ActionType.Block: return 3;
                case ActionType.Pass: return 1;
                default: return 2;
            }
        }

        public static GameAction Pick(GameState s, Random r)
        {
            var acts = GameEngine.GetLegalActions(s);
            int total = 0; foreach (var a in acts) total += Weight(a.Type);
            int x = r.Next(total);
            foreach (var a in acts) { x -= Weight(a.Type); if (x < 0) return a; }
            return acts[acts.Count - 1];
        }
    }
}
