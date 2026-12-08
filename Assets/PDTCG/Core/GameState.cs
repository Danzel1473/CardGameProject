using System;
using System.Collections.Generic;

namespace DigiCore
{
    public class CardInstance { public int Uid, Owner; public CardData Data; }

    // 필드 위 한 덩어리 (맨 위 카드 + 진화원). 종합룰 4-7, 3-4-4
    public class Permanent
    {
        public List<CardInstance> Cards = new List<CardInstance>(); // 마지막이 맨 위
        public bool Suspended;       // 레스트 상태
        public int SummonedTurn = -1;
        public int DpBonus;          // "이 턴 종료까지" 수정치

        public CardInstance Top { get { return Cards[Cards.Count - 1]; } }
        public int Dp { get { return Top.Data.Dp + DpBonus; } }
        public bool IsDigimon { get { var t = Top.Data.Type; return t == CardType.Digimon || t == CardType.DigiEgg; } }
    }

    public class Player
    {
        public List<CardInstance> Deck = new List<CardInstance>();     // 마지막이 맨 위
        public List<CardInstance> EggDeck = new List<CardInstance>();
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> Security = new List<CardInstance>(); // 마지막이 맨 위
        public List<CardInstance> Trash = new List<CardInstance>();
        public List<Permanent> Battle = new List<Permanent>();
        public Permanent Breeding;
    }

    // 보류 처리(18-1): 효과가 "이 턴 종료 시 ~한다"를 예약해 둔 것. 턴 종료 시가 되면 유발된 효과와 같은 방식으로 처리된다.
    public class DelayedEffect
    {
        public int Player, Amount;
        public CardInstance Source;
        public EffectAction Action;
    }

    public enum Phase { Mulligan, Active, Draw, Breeding, Main }

    public enum ActionType
    {
        // 메인 페이즈
        PlayCard, Digivolve, Attack, Pass,
        UseEffect,   // [메인] 효과 발동: Index = 배틀 에리어 인덱스, Target = 그 카드의 효과 인덱스
        // 선택 요청에 대한 응답
        Mulligan, Hatch, MoveBreeding, SkipBreeding, ChooseTrigger, Block, DeclineBlock, RaidAttack, DeclineRaid,
        ChooseTarget   // 효과의 대상 선택: Index = 상대 배틀 에리어 인덱스
    }

    public struct GameAction : IEquatable<GameAction>
    {
        public ActionType Type;
        public int Index, Target;
        public GameAction(ActionType t, int index = 0, int target = -1) { Type = t; Index = index; Target = target; }
        public bool Equals(GameAction o) { return Type == o.Type && Index == o.Index && Target == o.Target; }
        public override bool Equals(object o) { return o is GameAction && Equals((GameAction)o); }
        public override int GetHashCode() { return ((int)Type * 31 + Index) * 31 + Target; }
        public override string ToString() { return Type + "(" + Index + "," + Target + ")"; }
    }

    // ---- 선택 요청 시스템: 엔진이 멈추고 플레이어의 응답을 기다린다 ----
    public enum PendingKind { Mulligan, Breeding, ChooseTrigger, Block, Raid, ChooseTarget }

    public class PendingChoice
    {
        public PendingKind Kind;
        public int Player;                                   // 응답해야 하는 플레이어
        public List<GameAction> Options = new List<GameAction>();
        public Permanent Subject;                            // Raid: 공격할 디지몬
        public List<PendingTrigger> Candidates;              // ChooseTrigger
    }

    // 유발되어 발휘 대기 중인 효과 (15-4-4)
    public class PendingTrigger
    {
        public int Player, Index;
        public CardInstance Card;
        public Permanent Perm;      // null이면 필드 상태 확인 불필요 (소멸시/옵션 등)
        public Effect Effect;
        public bool Inherited;      // 진화원 효과인가 (Card = 효과를 가진 진화원 카드)
        public bool Delayed;        // 보류 처리(18-1)로 생성된 효과인가
    }

    public enum AttackStep { Declared, Counter, Block, Confirm, SecurityCheck, SecurityBattle, End }

    // 공격의 흐름 (11-1-3): 선언 → 카운터 → 블록 → 성립 확인 → 종료
    public class AttackContext
    {
        public Permanent Attacker, Target;   // Target == null → 플레이어
        public bool TargetIsDigimon;
        public int AttackerOwner, ChecksLeft;
        public CardInstance Revealed;        // 체크로 공개되어 어느 영역에도 속하지 않은 카드 (13-1-6)
        public bool RevealedHeld;            // true면 아직 어디에도 놓이지 않음 → 처리 후 트래시로
        public AttackStep Step;
        public List<List<PendingTrigger>> Saved; // 공격 시작 전에 대기 중이던 효과들
    }

    public class GameState
    {
        public Player[] Players = { new Player(), new Player() };
        public int FirstPlayer, ActivePlayer, Turn, Memory, Winner = -1; // Memory > 0 : 턴 플레이어 쪽
        public Phase Phase;
        public bool PhaseEntered, TurnEnding;
        public int MulliganIdx;
        public PendingChoice Pending;
        public AttackContext Attack;
        public List<List<PendingTrigger>> Batches = new List<List<PendingTrigger>>(); // 스택: 마지막이 최우선(파생 유발)
        public List<PendingTrigger> NewTriggers = new List<PendingTrigger>();
        public HashSet<string> UsedOnce = new HashSet<string>();
        public List<DelayedEffect> Delayed = new List<DelayedEffect>();
        public Random Rng;
        public List<GameEvent> Events = new List<GameEvent>();
        int nextUid = 1;

        public GameState(int seed) { Rng = new Random(seed); }

        public int Decider { get { return Pending != null ? Pending.Player : ActivePlayer; } }
        public CardInstance NewCard(CardData d, int owner) { return new CardInstance { Uid = nextUid++, Data = d, Owner = owner }; }

        public void Emit(GameEventType t, int player, int card = 0, int target = 0, int value = 0)
        {
            Events.Add(new GameEvent { Type = t, Player = player, CardUid = card, TargetUid = target, Value = value });
        }
        public List<GameEvent> DrainEvents() { var e = Events; Events = new List<GameEvent>(); return e; }

        public int OwnerOf(Permanent p)
        {
            for (int i = 0; i < 2; i++) if (Players[i].Battle.Contains(p) || Players[i].Breeding == p) return i;
            return -1;
        }
    }

    public enum GameEventType
    {
        GameStart, MulliganDecided, TurnStart, PhaseChanged, TurnEndTiming, TurnEnd, Draw, MemoryChanged,
        Hatched, MovedToBattle, CardPlayed, Digivolved, EffectTriggered, DpBoosted, SecurityRecovered,
        AttackDeclared, BlockDeclared, SecurityRevealed, BattleResolved, Destroyed, AttackEnded, GameOver, Rested, SecurityDone
    }

    // 룰 엔진 → 연출 레이어. 리플레이/관전의 기반. (온라인에서는 상대 손패 uid 등 숨김 정보 필터링 필요)
    public class GameEvent
    {
        public GameEventType Type;
        public int Player, CardUid, TargetUid, Value;
        public override string ToString() { return Type + " p" + Player + " card=" + CardUid + " target=" + TargetUid + " v=" + Value; }
    }
}
