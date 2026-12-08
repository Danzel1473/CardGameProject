using System;
using System.Collections.Generic;

namespace DigiCore
{
    /// <summary>
    /// 디지몬 카드게임 종합룰 Ver.4.4 (2026/11/20) 기준 코어 룰 엔진. UnityEngine 비의존.
    /// 핵심 구조: Apply(입력) → Advance(해결 루프). 루프는 아래 우선순위로 "더 처리할 것이 없을 때까지" 돈다.
    ///   1) 룰체크(17)  2) 유발 효과 해결(15-4)  3) 공격 단계 진행(11)  4) 턴 종료 조건(6-1-4, 6-6)  5) 페이즈 진행(6)
    /// 메모리가 상대 쪽으로 넘어가도 즉시 턴이 끝나지 않고, 1~3이 전부 비었을 때 비로소 4가 판정된다.
    /// </summary>
    public static class GameEngine
    {
        public const int StartingHand = 5, SecurityCount = 5, MemoryMax = 10, PassMemory = 3;

        public static GameState NewGame(int seed, List<CardData> deck0, List<CardData> eggs0,
                                        List<CardData> deck1, List<CardData> eggs1, int firstPlayer = 0)
        {
            var s = new GameState(seed);
            var decks = new[] { deck0, deck1 };
            var eggs = new[] { eggs0, eggs1 };
            for (int p = 0; p < 2; p++)
            {
                var pl = s.Players[p];
                foreach (var c in decks[p]) pl.Deck.Add(s.NewCard(c, p));
                foreach (var c in eggs[p]) pl.EggDeck.Add(s.NewCard(c, p));
                Shuffle(s, pl.Deck); Shuffle(s, pl.EggDeck);
                for (int i = 0; i < StartingHand; i++) pl.Hand.Add(PopTop(pl.Deck));
            }
            s.FirstPlayer = firstPlayer; s.ActivePlayer = firstPlayer; s.Turn = 1; s.Phase = Phase.Mulligan;
            s.Emit(GameEventType.GameStart, firstPlayer);
            Advance(s);
            return s;
        }

        // =============== 공개 API ===============
        public static bool Apply(GameState s, GameAction a)
        {
            if (s.Winner >= 0) return false;
            bool ok;
            if (s.Pending != null) ok = ApplyPending(s, a);
            else if (s.Phase == Phase.Main) ok = ApplyMain(s, a);
            else ok = false;
            if (ok) Advance(s);
            return ok;
        }

        public static List<GameAction> GetLegalActions(GameState s)
        {
            var list = new List<GameAction>();
            if (s.Winner >= 0) return list;
            if (s.Pending != null) { list.AddRange(s.Pending.Options); return list; }
            if (s.Phase != Phase.Main) return list;

            var me = s.Players[s.ActivePlayer];
            var enemy = s.Players[1 - s.ActivePlayer];
            for (int h = 0; h < me.Hand.Count; h++)
            {
                var d = me.Hand[h].Data;
                if (d.Type == CardType.DigiEgg) continue;
                if (d.Type == CardType.Option && !ColorCondition(me, d)) continue;
                if (CanPay(s, d.PlayCost)) list.Add(new GameAction(ActionType.PlayCard, h));
                if (d.Type != CardType.Digimon) continue;
                int c = EvolveCost(me.Breeding, d);
                if (c >= 0 && CanPay(s, c)) list.Add(new GameAction(ActionType.Digivolve, h, -1));
                for (int t = 0; t < me.Battle.Count; t++)
                {
                    c = EvolveCost(me.Battle[t], d);
                    if (c >= 0 && CanPay(s, c)) list.Add(new GameAction(ActionType.Digivolve, h, t));
                }
            }
            for (int i = 0; i < me.Battle.Count; i++)
            {
                if (!CanAttack(s, me.Battle[i])) continue;
                list.Add(new GameAction(ActionType.Attack, i, -1));
                for (int t = 0; t < enemy.Battle.Count; t++)
                    if (enemy.Battle[t].Suspended && enemy.Battle[t].IsDigimon) list.Add(new GameAction(ActionType.Attack, i, t));
            }
            for (int i = 0; i < me.Battle.Count; i++)
            {
                var effs = me.Battle[i].Top.Data.Effects;
                for (int e = 0; e < effs.Count; e++)
                    if (CanUseMain(s, s.ActivePlayer, me.Battle[i], e)) list.Add(new GameAction(ActionType.UseEffect, i, e));
            }
            list.Add(new GameAction(ActionType.Pass));
            return list;
        }

        /// <summary>엔진이 더 처리할 것 없이 메인 페이즈 입력/선택 응답/종료를 기다리는 안정 상태인가 (테스트용)</summary>
        public static bool IsStable(GameState s)
        {
            if (s.Winner >= 0 || s.Pending != null) return true;
            return s.Phase == Phase.Main && s.Attack == null && !s.TurnEnding && s.Batches.Count == 0 && s.NewTriggers.Count == 0;
        }

        // =============== 해결 루프 ===============
        static void Advance(GameState s)
        {
            int guard = 0;
            while (s.Winner < 0 && s.Pending == null)
            {
                if (++guard > 100000) throw new Exception("Advance did not settle");
                if (s.Phase != Phase.Mulligan && RuleCheck(s)) continue;
                FlushNewTriggers(s);
                if (ResolveNextTrigger(s)) continue;
                if (s.Attack != null) { StepAttack(s); continue; }

                if (s.Phase != Phase.Mulligan)
                {
                    if (s.TurnEnding)
                    {
                        if (s.Memory >= 0) s.TurnEnding = false;   // 6-6-4: 메모리가 0 이상으로 돌아오면 턴 계속
                        else { ChangeTurn(s); continue; }          // 6-6-3: 처리할 것이 없으면 턴 교대
                    }
                    else if (s.Memory < 0)
                    {
                        s.TurnEnding = true;                       // 6-1-4: 턴 종료 조건 → "턴 종료 시" 타이밍
                        s.Emit(GameEventType.TurnEndTiming, s.ActivePlayer, 0, 0, s.Memory);
                        QueueTurnEndTriggers(s);
                        continue;
                    }
                }
                if (!StepPhase(s)) break;
            }
        }

        static bool StepPhase(GameState s)
        {
            var me = s.Players[s.ActivePlayer];
            switch (s.Phase)
            {
                case Phase.Mulligan:
                    if (s.MulliganIdx >= 2)
                    {
                        for (int p = 0; p < 2; p++)
                            for (int i = 0; i < SecurityCount; i++) s.Players[p].Security.Add(PopTop(s.Players[p].Deck)); // 5-2-1-6
                        s.Memory = 0;
                        SetPhase(s, Phase.Active);
                        return true;
                    }
                    var who = s.MulliganIdx == 0 ? s.FirstPlayer : 1 - s.FirstPlayer;
                    s.Pending = new PendingChoice { Kind = PendingKind.Mulligan, Player = who };
                    s.Pending.Options.Add(new GameAction(ActionType.Mulligan, 1));
                    s.Pending.Options.Add(new GameAction(ActionType.Mulligan, 0));
                    return true;

                case Phase.Active:
                    if (!s.PhaseEntered)
                    {   // 턴 시작 시 효과는 액티브 처리보다 먼저 (6-2-1-1, 15-16-11)
                        s.PhaseEntered = true;
                        s.Emit(GameEventType.TurnStart, s.ActivePlayer, 0, 0, s.Turn);
                        QueuePlayerTriggers(s, s.ActivePlayer, Trigger.StartOfYourTurn);           // 15-16-11-1
                        QueuePlayerTriggers(s, 1 - s.ActivePlayer, Trigger.StartOfOpponentsTurn);  // 15-16-11-2: 상대 카드의 [상대의 턴 시작 시]
                        return true;
                    }
                    foreach (var p in me.Battle) p.Suspended = false;
                    if (me.Breeding != null) me.Breeding.Suspended = false;
                    foreach (var p in s.Players[1 - s.ActivePlayer].Battle)
                        if (HasKw(p, Keyword.Reboot)) p.Suspended = false;   // ≪재기동≫ 16-11
                    SetPhase(s, Phase.Draw);
                    return true;

                case Phase.Draw:
                    if (s.Turn > 1)                                                  // 6-3-1-1: 선공 첫 턴은 드로우 없음
                    {
                        if (me.Deck.Count == 0) { Win(s, 1 - s.ActivePlayer); return true; } // 1-2-3-2: 드로우 페이즈 덱 아웃 패배
                        DrawCards(s, s.ActivePlayer, 1);
                    }
                    SetPhase(s, Phase.Breeding);
                    return true;

                case Phase.Breeding:
                    if (!s.PhaseEntered)
                    {
                        s.PhaseEntered = true;
                        var ch = new PendingChoice { Kind = PendingKind.Breeding, Player = s.ActivePlayer };
                        if (me.Breeding == null && me.EggDeck.Count > 0) ch.Options.Add(new GameAction(ActionType.Hatch));
                        if (me.Breeding != null && me.Breeding.Top.Data.Type == CardType.Digimon) ch.Options.Add(new GameAction(ActionType.MoveBreeding));
                        if (ch.Options.Count == 0) { SetPhase(s, Phase.Main); return true; }  // 할 수 있는 게 없으면 자동 생략
                        ch.Options.Add(new GameAction(ActionType.SkipBreeding));
                        s.Pending = ch;
                        return true;
                    }
                    SetPhase(s, Phase.Main);
                    return true;

                default: return false; // Main: 플레이어 입력 대기
            }
        }

        static void SetPhase(GameState s, Phase p)
        {
            s.Phase = p; s.PhaseEntered = false;
            s.Emit(GameEventType.PhaseChanged, s.ActivePlayer, 0, 0, (int)p);
            if (p == Phase.Main)                                                         // 15-16-13: 메인 페이즈로 진행한 시점에 유발
            {
                QueuePlayerTriggers(s, s.ActivePlayer, Trigger.StartOfYourMainPhase);
                QueuePlayerTriggers(s, 1 - s.ActivePlayer, Trigger.StartOfOpponentsMainPhase);
            }
        }

        static void ChangeTurn(GameState s)
        {
            foreach (var pl in s.Players)
            {
                foreach (var p in pl.Battle) p.DpBonus = 0;      // "이 턴 종료까지" 효과 종료
                if (pl.Breeding != null) pl.Breeding.DpBonus = 0;
            }
            s.UsedOnce.Clear();                                    // [턴에 1회] 리셋 15-14-1-5
            s.Emit(GameEventType.TurnEnd, s.ActivePlayer);
            s.Memory = -s.Memory;                                  // 시점이 바뀌므로 부호 반전: 상대 쪽 N → 새 턴 플레이어 쪽 N
            s.ActivePlayer = 1 - s.ActivePlayer;
            s.Turn++;
            s.TurnEnding = false;
            s.Emit(GameEventType.MemoryChanged, s.ActivePlayer, 0, 0, s.Memory);
            SetPhase(s, Phase.Active);
        }

        // =============== 메인 페이즈 입력 ===============
        static bool ApplyMain(GameState s, GameAction a)
        {
            switch (a.Type)
            {
                case ActionType.PlayCard: return DoPlay(s, a.Index);
                case ActionType.Digivolve: return DoDigivolve(s, a.Index, a.Target);
                case ActionType.Attack: return DoAttack(s, a.Index, a.Target);
                case ActionType.UseEffect: return DoUseEffect(s, a.Index, a.Target);
                case ActionType.Pass:
                    s.Emit(GameEventType.MemoryChanged, s.ActivePlayer, 0, 0, -PassMemory);
                    s.Memory = -PassMemory;                        // 6-5-1-7-1: 즉시 상대 쪽 3. 이후 턴 종료 타이밍을 거친다.
                    return true;
                default: return false;
            }
        }

        static bool DoPlay(GameState s, int h)
        {
            var me = s.Players[s.ActivePlayer];
            if (h < 0 || h >= me.Hand.Count) return false;
            var card = me.Hand[h]; var d = card.Data;
            if (d.Type == CardType.DigiEgg || !CanPay(s, d.PlayCost)) return false;
            if (d.Type == CardType.Option && !ColorCondition(me, d)) return false;

            me.Hand.RemoveAt(h);
            Pay(s, d.PlayCost);
            s.Emit(GameEventType.CardPlayed, s.ActivePlayer, card.Uid);

            if (d.Type == CardType.Option)
            {   // 9-1-2: 사용과 [메인] 효과 발휘 사이에 다른 처리가 끼어들지 않는다. 해결 후 폐기(9-1-5).
                for (int i = 0; i < d.Effects.Count; i++)
                    if (d.Effects[i].Trigger == Trigger.OnPlay)
                        ExecuteEffect(s, new PendingTrigger { Player = s.ActivePlayer, Card = card, Effect = d.Effects[i], Index = i });
                me.Trash.Add(card);
            }
            else
            {
                var perm = new Permanent { SummonedTurn = s.Turn };   // 7-1-2-1: 등장한 턴에는 공격 불가
                perm.Cards.Add(card);
                me.Battle.Add(perm);
                QueueTriggers(s, s.ActivePlayer, perm, Trigger.OnPlay);
            }
            return true;
        }

        static bool DoDigivolve(GameState s, int h, int target)
        {
            var me = s.Players[s.ActivePlayer];
            if (h < 0 || h >= me.Hand.Count) return false;
            var card = me.Hand[h];
            if (card.Data.Type != CardType.Digimon) return false;
            Permanent perm = target < 0 ? me.Breeding : (target < me.Battle.Count ? me.Battle[target] : null);
            int cost = EvolveCost(perm, card.Data);
            if (cost < 0 || !CanPay(s, cost)) return false;

            me.Hand.RemoveAt(h);
            Pay(s, cost);
            int old = perm.Top.Uid;
            perm.Cards.Add(card);                                   // 레스트 상태 등은 그대로 계승 (8-1-2-3)
            s.Emit(GameEventType.Digivolved, s.ActivePlayer, card.Uid, old);
            DrawCards(s, s.ActivePlayer, 1);                        // 8-1-3-3: 진화 드로우 (못 뽑아도 진화는 성립, 패배 없음)
            if (target >= 0) QueueTriggers(s, s.ActivePlayer, perm, Trigger.OnDigivolve); // 3-4-7-4: 양육 에리어에선 [진화 시] 미유발
            return true;
        }

        // [메인] 효과: 메인 페이즈에 직접 발동. 비용(메모리/레스트)을 내고 즉시 해결한다.
        public static bool CanUseMain(GameState s, int owner, Permanent perm, int ei)
        {
            if (s.Attack != null || perm.Cards.Count == 0) return false;
            var card = perm.Top;
            if (ei < 0 || ei >= card.Data.Effects.Count) return false;
            var e = card.Data.Effects[ei];
            if (e.Trigger != Trigger.Main || card.Data.Type == CardType.Option) return false;
            if (e.OncePerTurn && s.UsedOnce.Contains(card.Uid + ":" + ei)) return false;
            if (e.RestCost && perm.Suspended) return false;
            if (e.MemoryCost > 0 && !CanPay(s, e.MemoryCost)) return false;
            return CondOk(s, owner, e.Condition);
        }

        static bool DoUseEffect(GameState s, int permIdx, int ei)
        {
            var me = s.Players[s.ActivePlayer];
            if (permIdx < 0 || permIdx >= me.Battle.Count) return false;
            var perm = me.Battle[permIdx];
            if (!CanUseMain(s, s.ActivePlayer, perm, ei)) return false;
            var e = perm.Top.Data.Effects[ei];
            if (e.RestCost) { perm.Suspended = true; s.Emit(GameEventType.Rested, s.ActivePlayer, perm.Top.Uid); }
            if (e.MemoryCost > 0) Pay(s, e.MemoryCost);
            ExecuteEffect(s, new PendingTrigger { Player = s.ActivePlayer, Card = perm.Top, Perm = perm, Effect = e, Index = ei });
            return true;
        }

        static bool DoAttack(GameState s, int idx, int target)
        {
            var me = s.Players[s.ActivePlayer]; var enemy = s.Players[1 - s.ActivePlayer];
            if (idx < 0 || idx >= me.Battle.Count || !CanAttack(s, me.Battle[idx])) return false;
            Permanent tgt = null;
            if (target >= 0)
            {
                if (target >= enemy.Battle.Count) return false;
                tgt = enemy.Battle[target];
                if (!tgt.Suspended || !tgt.IsDigimon) return false; // 11-2-7-1: 대상은 플레이어 or 레스트 상태 디지몬
            }
            StartAttack(s, me.Battle[idx], tgt);
            return true;
        }

        // =============== 선택 요청 응답 ===============
        static bool ApplyPending(GameState s, GameAction a)
        {
            var p = s.Pending;
            if (!p.Options.Contains(a)) return false;
            s.Pending = null;
            var me = s.Players[p.Player];
            switch (p.Kind)
            {
                case PendingKind.Mulligan:   // 5-2-1-4: 패 전체를 덱에 돌려 섞고 5장을 다시 뽑는다 (1회)
                    s.Emit(GameEventType.MulliganDecided, p.Player, 0, 0, a.Index);
                    if (a.Index == 1)
                    {
                        me.Deck.AddRange(me.Hand); me.Hand.Clear();
                        Shuffle(s, me.Deck);
                        DrawCards(s, p.Player, StartingHand);     // Draw 이벤트로 연출 가능
                    }
                    s.MulliganIdx++;
                    break;

                case PendingKind.Breeding:   // 6-4-1: 부화 / 이동 / 아무것도 안 함 중 하나
                    if (a.Type == ActionType.Hatch)
                    {
                        var egg = PopTop(me.EggDeck);
                        me.Breeding = new Permanent { SummonedTurn = s.Turn };
                        me.Breeding.Cards.Add(egg);
                        s.Emit(GameEventType.Hatched, p.Player, egg.Uid);
                    }
                    else if (a.Type == ActionType.MoveBreeding)
                    {
                        me.Battle.Add(me.Breeding);                  // 4-17-3: 표시 형식 유지
                        s.Emit(GameEventType.MovedToBattle, p.Player, me.Breeding.Top.Uid);
                        me.Breeding = null;
                    }
                    SetPhase(s, Phase.Main);
                    break;

                case PendingKind.ChooseTrigger:
                    var t = p.Candidates[a.Index];
                    for (int i = s.Batches.Count - 1; i >= 0; i--) if (s.Batches[i].Remove(t)) break;
                    ExecuteEffect(s, t);
                    break;

                case PendingKind.Block:
                    var att = s.Attack;
                    if (a.Type == ActionType.Block)
                    {
                        var blocker = me.Battle[a.Index];
                        blocker.Suspended = true;                    // 12-1-7-1
                        att.Target = blocker; att.TargetIsDigimon = true; // 12-1-1: 공격 대상을 블로커로 변경
                        s.Emit(GameEventType.BlockDeclared, p.Player, blocker.Top.Uid, att.Attacker.Top.Uid);
                    }
                    break;

                case PendingKind.ChooseTarget:
                    Destroy(s, s.Players[1 - p.Player].Battle[a.Index]);
                    break;

                case PendingKind.Raid:
                    if (a.Type == ActionType.RaidAttack)
                    {
                        var enemy = s.Players[1 - p.Player];
                        StartAttack(s, p.Subject, a.Target >= 0 ? enemy.Battle[a.Target] : null);
                    }
                    break;
            }
            return true;
        }

        // =============== 공격 (11~14) ===============
        static void StartAttack(GameState s, Permanent att, Permanent tgt)
        {
            FlushNewTriggers(s);
            var ctx = new AttackContext
            {
                Attacker = att, Target = tgt, TargetIsDigimon = tgt != null,
                AttackerOwner = s.OwnerOf(att), Step = AttackStep.Declared,
                Saved = s.Batches
            };
            s.Batches = new List<List<PendingTrigger>>();   // 공격 중 유발된 효과가 먼저 처리되도록 기존 대기분은 보관
            s.Attack = ctx;
            att.Suspended = true;
            s.Emit(GameEventType.AttackDeclared, ctx.AttackerOwner, att.Top.Uid, tgt != null ? tgt.Top.Uid : 0);
            QueueTriggers(s, ctx.AttackerOwner, att, Trigger.OnAttack);
            ctx.Step = AttackStep.Counter;
        }

        static void StepAttack(GameState s)
        {
            var ctx = s.Attack;
            var att = ctx.Attacker;
            bool attackerAlive = att.Cards.Count > 0;      // 11-1-5: 공격 중 디지몬이 사라져도 이후 타이밍은 진행
            var def = s.Players[1 - ctx.AttackerOwner];
            switch (ctx.Step)
            {
                case AttackStep.Counter:   // [카운터] 효과 타이밍 (미구현 훅)
                    ctx.Step = AttackStep.Block;
                    break;

                case AttackStep.Block:
                    ctx.Step = AttackStep.Confirm;
                    if (!attackerAlive) break;                 // 12-1-6
                    var ch = new PendingChoice { Kind = PendingKind.Block, Player = 1 - ctx.AttackerOwner };
                    for (int i = 0; i < def.Battle.Count; i++)
                        if (CanBlock(def.Battle[i]) && def.Battle[i] != ctx.Target) ch.Options.Add(new GameAction(ActionType.Block, i)); // 12-1-5
                    if (ch.Options.Count > 0) { ch.Options.Add(new GameAction(ActionType.DeclineBlock)); s.Pending = ch; }
                    break;

                case AttackStep.Confirm:   // 11-5 성립 확인
                    ctx.Step = AttackStep.End;
                    if (!attackerAlive) break;                 // 11-2-7-4: 어디에도 성립하지 않음
                    int checks = Math.Max(0, 1 + SecAtk(att));   // 16-4-4
                    if (ctx.TargetIsDigimon)
                    {
                        if (ctx.Target.Cards.Count == 0) break;                  // 11-2-6: 대상 소멸 → 성립 안 함
                        Permanent tgt = ctx.Target;
                        int ap = att.Dp, dp = tgt.Dp;
                        s.Emit(GameEventType.BattleResolved, ctx.AttackerOwner, att.Top.Uid, tgt.Top.Uid, ap.CompareTo(dp));
                        bool pierce = HasKw(att, Keyword.Piercing) && ap >= dp;
                        if (ap >= dp) Destroy(s, tgt);         // 14-2: DP 높은 쪽 승, 동점이면 양쪽 패배
                        if (ap <= dp) Destroy(s, att);
                        if (pierce && att.Cards.Count > 0) { ctx.ChecksLeft = checks; ctx.Step = AttackStep.SecurityCheck; } // ≪관통≫ 16-7
                    }
                    else if (def.Security.Count == 0)
                    {
                        if (checks >= 1) Win(s, ctx.AttackerOwner);                // 11-5-1-2: 체크를 1장도 못 하면 승리 불가
                    }
                    else { ctx.ChecksLeft = checks; ctx.Step = AttackStep.SecurityCheck; }
                    break;

                case AttackStep.SecurityCheck:   // 13-1-8-1: 체크 = 맨 위 카드를 공개 (카드는 시큐리티를 떠나 어느 영역에도 속하지 않는다)
                    if (ctx.ChecksLeft <= 0 || !attackerAlive || def.Security.Count == 0) { ctx.Step = AttackStep.End; break; }
                    ctx.ChecksLeft--;
                    var c = PopTop(def.Security);
                    ctx.Revealed = c; ctx.RevealedHeld = true;
                    int defIdx = 1 - ctx.AttackerOwner;
                    s.Emit(GameEventType.SecurityRevealed, defIdx, c.Uid, att.Top.Uid, c.Data.Effects.Exists(e => e.Trigger == Trigger.Security) ? 1 : 0);
                    for (int i = 0; i < c.Data.Effects.Count; i++)      // 13-1-8-2 / 15-16-10: [시큐리티] 효과는 체크 즉시 유발 (파생 유발로 최우선 해결)
                        if (c.Data.Effects[i].Trigger == Trigger.Security)
                            s.NewTriggers.Add(new PendingTrigger { Player = defIdx, Card = c, Effect = c.Data.Effects[i], Index = i });
                    ctx.Step = AttackStep.SecurityBattle;
                    break;

                case AttackStep.SecurityBattle:  // 13-1-8-3: 효과 해결 뒤, 아직 어디에도 놓이지 않은 디지몬 카드면 배틀 (14-2-3: 지면 소멸 없음)
                    var rc = ctx.Revealed;
                    if (rc != null && ctx.RevealedHeld && rc.Data.Type == CardType.Digimon && attackerAlive)
                    {
                        int adp = att.Dp;
                        s.Emit(GameEventType.BattleResolved, ctx.AttackerOwner, att.Top.Uid, rc.Uid, adp.CompareTo(rc.Data.Dp));
                        if (adp <= rc.Data.Dp && !HasKw(att, Keyword.Jamming)) Destroy(s, att);
                    }
                    FinishRevealed(s, ctx);       // 13-1-8-4: 어디에도 속하지 않았으면 트래시
                    ctx.Step = AttackStep.SecurityCheck;   // 13-1-8-5: 더 체크할 수 있으면 반복
                    break;

                case AttackStep.End:
                    FinishRevealed(s, ctx);
                    s.Emit(GameEventType.AttackEnded, ctx.AttackerOwner);
                    s.Batches = ctx.Saved;                 // 보관했던 효과 복귀
                    s.Attack = null;
                    break;
            }
        }

        static void FinishRevealed(GameState s, AttackContext ctx)
        {
            var rc = ctx.Revealed;
            if (rc == null) return;
            int defIdx = 1 - ctx.AttackerOwner;
            if (ctx.RevealedHeld) s.Players[defIdx].Trash.Add(rc);
            s.Emit(GameEventType.SecurityDone, defIdx, rc.Uid, 0, ctx.RevealedHeld ? 1 : 0);   // 1 = 트래시로, 0 = 이미 다른 곳에 놓임
            ctx.Revealed = null; ctx.RevealedHeld = false;
        }

        static void Destroy(GameState s, Permanent perm)
        {
            int o = s.OwnerOf(perm);
            if (o < 0 || perm.Cards.Count == 0) return;
            var pl = s.Players[o];
            var top = perm.Top;
            var all = perm.Cards.ToArray();
            s.Emit(GameEventType.Destroyed, o, top.Uid, 0, perm.Cards.Count);
            pl.Trash.AddRange(perm.Cards);                 // 4-7-8: 진화원 포함 동시 폐기
            perm.Cards.Clear();
            if (!pl.Battle.Remove(perm) && pl.Breeding == perm) pl.Breeding = null;
            for (int i = 0; i < top.Data.Effects.Count; i++)   // [소멸 시]는 원래 맨 위였던 카드가 유발 (15-8-3-5)
                if (top.Data.Effects[i].Trigger == Trigger.OnDeletion)
                    s.NewTriggers.Add(new PendingTrigger { Player = o, Card = top, Effect = top.Data.Effects[i], Index = i });
            foreach (var src in all)                            // 진화원 효과의 [소멸 시]
            {
                if (src == top) continue;
                for (int i = 0; i < src.Data.Inherited.Count; i++)
                    if (src.Data.Inherited[i].Trigger == Trigger.OnDeletion)
                        s.NewTriggers.Add(new PendingTrigger { Player = o, Card = src, Effect = src.Data.Inherited[i], Index = i, Inherited = true });
            }
        }

        // 룰체크 17-1: DP 0 이하 디지몬 소멸 (효과/룰 처리 중에는 실행되지 않음 = 루프 맨 앞에서만)
        static bool RuleCheck(GameState s)
        {
            var dead = new List<Permanent>();
            foreach (var pl in s.Players)
                foreach (var p in pl.Battle)
                    if (p.Top.Data.Type == CardType.Digimon && p.Dp <= 0) dead.Add(p);
            foreach (var p in dead) Destroy(s, p);
            return dead.Count > 0;
        }

        // =============== 효과 (15) ===============
        static void QueueTriggers(GameState s, int owner, Permanent perm, Trigger trig)
        {
            var d = perm.Top.Data;
            for (int i = 0; i < d.Effects.Count; i++)
            {
                var e = d.Effects[i];
                if (e.Trigger != trig) continue;
                if (e.OncePerTurn && s.UsedOnce.Contains(perm.Top.Uid + ":" + i)) continue;  // 15-14-1-2
                if (!CondOk(s, owner, e.TriggerCondition)) continue;                          // 유발 조건: 타이밍이 된 이 시점에 판정
                s.NewTriggers.Add(new PendingTrigger { Player = owner, Card = perm.Top, Perm = perm, Effect = e, Index = i });
            }
            // 진화원 카드가 부여하는 효과 (맨 위 카드는 제외)
            for (int c = 0; c < perm.Cards.Count - 1; c++)
            {
                var src = perm.Cards[c];
                for (int i = 0; i < src.Data.Inherited.Count; i++)
                {
                    var e = src.Data.Inherited[i];
                    if (e.Trigger != trig) continue;
                    if (e.OncePerTurn && s.UsedOnce.Contains(src.Uid + ":i" + i)) continue;
                    if (!CondOk(s, owner, e.TriggerCondition)) continue;
                    s.NewTriggers.Add(new PendingTrigger { Player = owner, Card = src, Perm = perm, Effect = e, Index = i, Inherited = true });
                }
            }
        }

        /// <summary>
        /// 턴 종료 시(6-6, 15-16-12): 이 타이밍에 유발되는 효과를 전부 한 번에 유발시킨다.
        /// 턴 플레이어의 [자신의 턴 종료 시], 비턴 플레이어의 [상대의 턴 종료 시], 양쪽의 [서로의 턴 종료 시], 그리고 보류 처리(18-1).
        /// 한 번 유발된 효과는 이후 메모리가 변해도 유발된 채로 남는다(15-8-3-6). 모두 처리된 뒤에 호출 측이 메모리를 보고 턴 교대/계속을 정한다.
        /// </summary>
        static void QueueTurnEndTriggers(GameState s)
        {
            int me = s.ActivePlayer, foe = 1 - me;
            QueuePlayerTriggers(s, me, Trigger.EndOfYourTurn);
            QueuePlayerTriggers(s, foe, Trigger.EndOfOpponentsTurn);
            QueuePlayerTriggers(s, me, Trigger.EndOfEitherTurn);
            QueuePlayerTriggers(s, foe, Trigger.EndOfEitherTurn);
            foreach (var d in s.Delayed)
                s.NewTriggers.Add(new PendingTrigger
                {
                    Player = d.Player, Card = d.Source, Perm = null, Delayed = true,
                    Effect = new Effect { Trigger = Trigger.EndOfYourTurn, Action = d.Action, Amount = d.Amount }
                });
            s.Delayed.Clear();
        }

        static void QueuePlayerTriggers(GameState s, int owner, Trigger trig)
        {
            var pl = s.Players[owner];
            foreach (var p in pl.Battle.ToArray()) QueueTriggers(s, owner, p, trig);
        }

        // 새로 유발된 효과들은 "동시 유발" 묶음이 되어 스택 맨 위로 (파생 유발 우선, 15-4-5-2)
        static void FlushNewTriggers(GameState s)
        {
            if (s.NewTriggers.Count == 0) return;
            s.Batches.Add(new List<PendingTrigger>(s.NewTriggers));
            s.NewTriggers.Clear();
        }

        static bool TriggerValid(PendingTrigger t)
        {
            if (t.Perm == null) return true;
            if (t.Perm.Cards.Count == 0) return false;
            if (t.Inherited) return t.Perm.Top != t.Card && t.Perm.Cards.IndexOf(t.Card) >= 0;   // 진화원으로 남아 있는 동안만
            return t.Perm.Top == t.Card;                                                         // 15-4-4-3: 새 카드가 되면 발휘 불가
        }

        static bool ResolveNextTrigger(GameState s)
        {
            while (s.Batches.Count > 0)
            {
                var batch = s.Batches[s.Batches.Count - 1];
                batch.RemoveAll(x => !TriggerValid(x));
                if (batch.Count == 0) { s.Batches.RemoveAt(s.Batches.Count - 1); continue; }

                // 15-4-3-5: 턴 플레이어가 자신의 효과 중 하나를 먼저 고른다. 다 끝나면 비턴 플레이어.
                int chooser = batch.Exists(x => x.Player == s.ActivePlayer) ? s.ActivePlayer : 1 - s.ActivePlayer;
                var cand = batch.FindAll(x => x.Player == chooser);
                if (cand.Count == 1) { batch.Remove(cand[0]); ExecuteEffect(s, cand[0]); return true; }

                var ch = new PendingChoice { Kind = PendingKind.ChooseTrigger, Player = chooser, Candidates = cand };
                for (int i = 0; i < cand.Count; i++) ch.Options.Add(new GameAction(ActionType.ChooseTrigger, i));
                s.Pending = ch;
                return true;
            }
            return false;
        }

        static bool CondOk(GameState s, int owner, Condition c)
        {
            if (c == Condition.MemoryOnOpponentSide) return owner == s.ActivePlayer ? s.Memory < 0 : s.Memory > 0;
            return true;
        }

        static bool IsTurnEndTrigger(Trigger t)
        {
            return t == Trigger.EndOfYourTurn || t == Trigger.EndOfOpponentsTurn || t == Trigger.EndOfEitherTurn;
        }

        static bool ConditionMet(GameState s, PendingTrigger t)
        {
            // 턴 종료 시는 "메모리가 상대 쪽 1 이상"이 곧 타이밍이 성립하는 조건이다 (6-1-4-1).
            // 턴 종료 시에 한 번 유발된 효과는 이후 메모리가 내 쪽으로 돌아와도 유발된 채로 남아 전부 처리되어야 하므로 (15-8-3-6, 15-4-4),
            // 이 메모리 조건은 해결 시점에 다시 보지 않는다. (카드 데이터에 이 조건이 붙어 있어도 효과가 버려지지 않는다)
            if (t.Effect.Condition == Condition.MemoryOnOpponentSide && IsTurnEndTrigger(t.Effect.Trigger)) return true;
            return CondOk(s, t.Player, t.Effect.Condition);
        }

        static void ExecuteEffect(GameState s, PendingTrigger t)
        {
            if (!TriggerValid(t) || s.Winner >= 0) return;
            if (!ConditionMet(s, t)) return;                              // 15-8-3-9: 처리 조건은 발휘 시점에 확인
            string key = t.Card.Uid + (t.Inherited ? ":i" : ":") + t.Index;
            if (t.Effect.OncePerTurn) { if (s.UsedOnce.Contains(key)) return; s.UsedOnce.Add(key); }
            s.Emit(GameEventType.EffectTriggered, t.Player, t.Card.Uid, t.Delayed ? -9999 : (t.Inherited ? -(t.Index + 1) : t.Index), (int)t.Effect.Action);   // 진화원 효과는 음수 인덱스, 보류 처리는 -9999

            switch (t.Effect.Action)
            {
                case EffectAction.Draw: DrawCards(s, t.Player, t.Effect.Amount); break;
                case EffectAction.Memory: ChangeMemory(s, t.Player == s.ActivePlayer ? t.Effect.Amount : -t.Effect.Amount); break;
                case EffectAction.DpBoost:
                    if (t.Perm != null) { t.Perm.DpBonus += t.Effect.Amount; s.Emit(GameEventType.DpBoosted, t.Player, t.Card.Uid, 0, t.Effect.Amount); }
                    break;
                case EffectAction.Recovery:                                // ≪리커버리≫ 16-6
                    var pl = s.Players[t.Player];
                    for (int i = 0; i < t.Effect.Amount && pl.Deck.Count > 0; i++)
                    { pl.Security.Add(PopTop(pl.Deck)); s.Emit(GameEventType.SecurityRecovered, t.Player); }
                    break;
                case EffectAction.DelayedMemory:                           // 보류 처리: 턴 종료 시에 메모리를 움직이도록 예약 (18-1)
                    s.Delayed.Add(new DelayedEffect { Player = t.Player, Source = t.Card, Action = EffectAction.Memory, Amount = t.Effect.Amount });
                    break;
                case EffectAction.PlaySelf:                                // [시큐리티] 이 카드를 코스트 없이 등장
                    if (s.Attack == null || s.Attack.Revealed != t.Card || !s.Attack.RevealedHeld) break;
                    if (t.Card.Data.Type != CardType.Digimon && t.Card.Data.Type != CardType.Tamer) break;
                    var np = new Permanent { SummonedTurn = s.Turn };
                    np.Cards.Add(t.Card);
                    s.Players[t.Player].Battle.Add(np);
                    s.Attack.RevealedHeld = false;                         // 이제 시큐리티 디지몬이 아니므로 배틀하지 않는다
                    s.Emit(GameEventType.CardPlayed, t.Player, t.Card.Uid);
                    QueueTriggers(s, t.Player, np, Trigger.OnPlay);
                    break;
                case EffectAction.DeleteDp:                                // DP N 이하의 상대 디지몬 1체 소멸 (1-3-6: 후보가 여럿이면 반드시 선택)
                    var foe = s.Players[1 - t.Player];
                    var targets = new List<int>();
                    for (int i = 0; i < foe.Battle.Count; i++)
                        if (foe.Battle[i].Top.Data.Type == CardType.Digimon && foe.Battle[i].Dp <= t.Effect.Amount) targets.Add(i);
                    if (targets.Count == 0) break;
                    if (targets.Count == 1) { Destroy(s, foe.Battle[targets[0]]); break; }
                    var tc = new PendingChoice { Kind = PendingKind.ChooseTarget, Player = t.Player };
                    foreach (int i in targets) tc.Options.Add(new GameAction(ActionType.ChooseTarget, i));
                    s.Pending = tc;
                    break;
                case EffectAction.EndAttack:                               // 15-15-1: 즉시 아택 종료
                    if (s.Attack != null) { s.Attack.ChecksLeft = 0; s.Attack.Step = AttackStep.End; }
                    break;
                case EffectAction.Raid:                                    // ≪진격≫ 16-16: 메모리가 상대 쪽 1 이상이면 공격 가능
                    if (t.Perm == null || t.Player != s.ActivePlayer || s.Memory >= 0 || s.Attack != null) break;
                    if (!s.Players[t.Player].Battle.Contains(t.Perm) || !CanAttack(s, t.Perm)) break;
                    var ch = new PendingChoice { Kind = PendingKind.Raid, Player = t.Player, Subject = t.Perm };
                    ch.Options.Add(new GameAction(ActionType.RaidAttack, 0, -1));
                    var en = s.Players[1 - t.Player];
                    for (int i = 0; i < en.Battle.Count; i++)
                        if (en.Battle[i].Suspended && en.Battle[i].IsDigimon) ch.Options.Add(new GameAction(ActionType.RaidAttack, 0, i));
                    ch.Options.Add(new GameAction(ActionType.DeclineRaid));
                    s.Pending = ch;
                    break;
            }
        }

        // =============== 진화원 효과 (계승) ===============
        // 맨 위 카드 자신의 키워드 + 진화원 카드들이 부여하는 키워드
        public static bool HasKw(Permanent p, Keyword k)
        {
            if (p.Cards.Count == 0) return false;
            if (p.Top.Data.Has(k)) return true;
            for (int i = 0; i < p.Cards.Count - 1; i++) if ((p.Cards[i].Data.InheritedKeywords & k) != 0) return true;
            return false;
        }

        public static int SecAtk(Permanent p)
        {
            int n = p.Top.Data.SecurityAttack;
            for (int i = 0; i < p.Cards.Count - 1; i++) n += p.Cards[i].Data.InheritedSecurityAttack;
            return n;
        }

        // =============== 유틸 ===============
        static bool CanPay(GameState s, int cost) { return s.Memory - cost >= -MemoryMax; }   // 1-3-11-1: 못 내면 선언 불가

        static void Pay(GameState s, int cost) { if (cost > 0) ChangeMemory(s, -cost); }

        static void ChangeMemory(GameState s, int delta)
        {
            s.Memory = Math.Max(-MemoryMax, Math.Min(MemoryMax, s.Memory + delta));
            s.Emit(GameEventType.MemoryChanged, s.ActivePlayer, 0, 0, s.Memory);
        }

        // 진화 조건이 여러 개면 만족하는 것 중 가장 싼 비용을 쓴다 (8-1-2-1: 조건은 고를 수 있으므로 싼 쪽이 항상 이득)
        public static int EvolveCost(Permanent target, CardData card)
        {
            if (target == null || target.Cards.Count == 0 || !target.IsDigimon) return -1;
            int best = -1;
            var top = target.Top.Data;
            foreach (var r in card.EvolveRules)
                if (r.Accepts(top) && (best < 0 || r.Cost < best)) best = r.Cost;
            return best;
        }

        // 4-22: 옵션과 같은 색의 자신의 디지몬/테이머가 에리어에 있어야 사용 가능. 다색은 전 색 필요.
        static bool ColorCondition(Player me, CardData opt)
        {
            foreach (CardColor c in Enum.GetValues(typeof(CardColor)))
            {
                if (c == CardColor.None || (opt.Colors & c) == 0) continue;
                bool ok = false;
                foreach (var p in me.Battle) if ((p.Top.Data.Colors & c) != 0) ok = true;
                if (me.Breeding != null && (me.Breeding.Top.Data.Colors & c) != 0) ok = true;
                if (!ok) return false;
            }
            return true;
        }

        static bool CanAttack(GameState s, Permanent p)
        {
            return s.Attack == null && p.Top.Data.Type == CardType.Digimon && !p.Suspended &&
                   (p.SummonedTurn != s.Turn || HasKw(p, Keyword.Rush));
        }

        static bool CanBlock(Permanent p) { return p.IsDigimon && !p.Suspended && HasKw(p, Keyword.Blocker); }

        // 효과/진화 드로우: 덱이 부족하면 뽑을 수 있는 만큼만 (패배하지 않음). 덱 아웃 패배는 드로우 페이즈에만 (1-2-3-2).
        static void DrawCards(GameState s, int player, int n)
        {
            var pl = s.Players[player];
            for (int i = 0; i < n && pl.Deck.Count > 0; i++)
            {
                var c = PopTop(pl.Deck);
                pl.Hand.Add(c);
                s.Emit(GameEventType.Draw, player, c.Uid);
            }
        }

        static void Win(GameState s, int player) { s.Winner = player; s.Emit(GameEventType.GameOver, player); }

        static CardInstance PopTop(List<CardInstance> z) { var c = z[z.Count - 1]; z.RemoveAt(z.Count - 1); return c; }

        static void Shuffle(GameState s, List<CardInstance> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = s.Rng.Next(i + 1);
                var t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }
    }
}
