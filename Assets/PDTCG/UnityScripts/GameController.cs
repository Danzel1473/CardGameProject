using System;
using System.Collections;
using System.Collections.Generic;
using DigiCore;
using UnityEngine;

/// <summary>룰 엔진 ↔ 보드/UI 브리지 (싱글 프로토타입). 온라인에서는 Apply를 서버 전송으로, 이벤트 수신을 Enqueue로 바꾸면 된다.</summary>
public class GameController : MonoBehaviour
{
    public PresentationQueue Presentation;
    public BoardView Board;
    public BoardPresenter Presenter;
    public GameHud Hud;
    public int Human = 0;
    public DeckList PlayerDeck, OpponentDeck;       // 지정하지 않으면 샘플 덱
    public Action OnExit;                           // 나가기 확정 시 (메인 화면으로)
    public GameState State { get; private set; }

    readonly System.Random botRng = new System.Random();

    void Start()
    {
        var pd = PlayerDeck ?? CardDatabase.SampleRed();
        var od = OpponentDeck ?? CardDatabase.SampleBlue();
        State = GameEngine.NewGame(UnityEngine.Random.Range(1, int.MaxValue),
            pd.ToCards(false), pd.ToCards(true), od.ToCards(false), od.ToCards(true), UnityEngine.Random.Range(0, 2));
        Board.Build(State, Human);
        Board.Sync(State, true);
        Presenter.Register(Presentation);
        Presentation.OnIdle += OnIdle;
        Presentation.Enqueue(State.DrainEvents());
    }

    // ---------- 입력 게이트 ----------
    public bool IsHumanDecision { get { return State != null && !Presentation.IsPlaying && State.Winner < 0 && State.Decider == Human; } }
    public bool CanHumanAct { get { return IsHumanDecision && State.Pending == null && State.Phase == Phase.Main; } }
    public List<GameAction> LegalActions() { return GameEngine.GetLegalActions(State); }

    public bool SubmitAction(GameAction a)
    {
        if (!IsHumanDecision || !GameEngine.Apply(State, a)) return false;
        Presentation.Enqueue(State.DrainEvents());
        return true;
    }

    // ---------- 연출이 끝나면: 상태 일치 → 승패 표시 → 상대(봇) 차례 ----------
    void OnIdle()
    {
        Board.Sync(State);
        if (State.Winner >= 0) { Hud.Flash(State.Winner == Human ? "승리!" : "패배..."); return; }
        if (State.Decider != Human) StartCoroutine(BotMove());
    }

    IEnumerator BotMove()
    {
        yield return new WaitForSeconds(0.4f);
        if (State.Winner >= 0 || State.Decider == Human) yield break;
        GameEngine.Apply(State, SimpleBot.Pick(State, botRng));
        Presentation.Enqueue(State.DrainEvents());
    }

    // ---------- 선택 요청 UI 문구 ----------
    public string TitleOf(PendingChoice p)
    {
        switch (p.Kind)
        {
            case PendingKind.Mulligan: return "첫 손패를 교체할까요? (1회)";
            case PendingKind.Breeding: return "육성 페이즈";
            case PendingKind.ChooseTrigger: return "먼저 처리할 효과를 선택";
            case PendingKind.Block: return "블록하시겠습니까?";
            case PendingKind.Raid: return "[진격] 공격하시겠습니까?";
            case PendingKind.ChooseTarget: return "소멸시킬 상대 디지몬을 선택";
        }
        return "";
    }

    public string Describe(GameAction a, PendingChoice p)
    {
        var me = State.Players[Human]; var enemy = State.Players[1 - Human];
        switch (a.Type)
        {
            case ActionType.Mulligan: return a.Index == 1 ? "교체한다 (패 전체를 섞고 5장 다시)" : "그대로 시작";
            case ActionType.Hatch: return "부화";
            case ActionType.MoveBreeding: return "배틀 에리어로 이동";
            case ActionType.SkipBreeding: return "아무것도 하지 않음";
            case ActionType.ChooseTrigger:
                var t = p.Candidates[a.Index];
                return t.Card.Data.Name + " : " + t.Effect.Trigger + " / " + t.Effect.Action + (t.Effect.Amount != 0 ? " " + t.Effect.Amount : "");
            case ActionType.Block: return "블록: " + me.Battle[a.Index].Top.Data.Name;
            case ActionType.DeclineBlock: return "블록하지 않음";
            case ActionType.RaidAttack: return a.Target < 0 ? "플레이어를 공격" : enemy.Battle[a.Target].Top.Data.Name + " 을(를) 공격";
            case ActionType.DeclineRaid: return "공격하지 않음";
            case ActionType.ChooseTarget: { var tg = enemy.Battle[a.Index]; return "소멸: " + tg.Top.Data.Name + " (DP " + tg.Dp + ")"; }
        }
        return a.ToString();
    }

    /// <summary>나가기 버튼: 확인 후 메인 화면으로</summary>
    public void RequestExit()
    {
        Hud.ShowConfirm("대전을 그만두고 메인 화면으로 나갈까요?", () => { if (OnExit != null) OnExit(); });
    }

    // ---------- 카드 정보창 / [메인] 효과 ----------
    public List<GameAction> MainEffectActions(int permIndex)
    {
        var list = new List<GameAction>();
        if (!CanHumanAct) return list;
        foreach (var a in LegalActions()) if (a.Type == ActionType.UseEffect && a.Index == permIndex) list.Add(a);
        return list;
    }

    /// <summary>필드 디지몬의 진화원 목록과 각 진화원이 부여하는 효과 (진화원이 없으면 null)</summary>
    public string SourcesText(CardView cv)
    {
        var pv = Board.PermOf(cv);
        if (pv == null || pv.Top != cv || pv.Cards.Count <= 1) return null;
        var srcs = new List<CardData>();
        for (int i = pv.Cards.Count - 2; i >= 0; i--) srcs.Add(pv.Cards[i].Card.Data);
        return CardText.SourcesText(srcs);
    }

    /// <summary>카드 정보창을 연다. 내 필드 카드면 지금 쓸 수 있는 [메인] 효과 버튼이 함께 뜬다.</summary>
    public void OpenInfo(CardView cv, string extraLabel = null, Action extra = null)
    {
        var d = cv.Card.Data;
        var buttons = new List<InfoButton>();
        var pv = Board.PermOf(cv);
        int pi = pv != null ? Board.Sides[Human].Battle.IndexOf(pv) : -1;
        if (extra != null) buttons.Add(new InfoButton { Label = extraLabel, OnClick = extra });
        if (pi >= 0 && pv.Top == cv)
            foreach (var a in MainEffectActions(pi))
            {
                var act = a;
                buttons.Add(new InfoButton { Label = "메인 효과 사용: " + CardText.EffectLine(d, d.Effects[a.Target]), OnClick = () => SubmitAction(act) });
            }
        string sourcesText = SourcesText(cv);
        Hud.ShowInfo(d, buttons, sourcesText);
    }

    // 선택 요청과 관련된 보드 위 카드 강조 (블록 후보, 진격 공격자)
    public IEnumerable<CardView> HighlightsFor(PendingChoice p)
    {
        var list = new List<CardView>();
        var mine = Board.Sides[Human];
        if (p.Kind == PendingKind.Block)
            foreach (var a in p.Options) if (a.Type == ActionType.Block && a.Index < mine.Battle.Count) list.Add(mine.Battle[a.Index].Top);
        if (p.Kind == PendingKind.ChooseTarget)
        {
            var foe = Board.Sides[1 - Human];
            foreach (var a in p.Options) if (a.Index < foe.Battle.Count) list.Add(foe.Battle[a.Index].Top);
        }
        if (p.Kind == PendingKind.Raid && p.Subject != null)
        {
            int i = State.Players[Human].Battle.IndexOf(p.Subject);
            if (i >= 0 && i < mine.Battle.Count) list.Add(mine.Battle[i].Top);
        }
        return list;
    }
}
