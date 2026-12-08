using System.Collections.Generic;
using DigiCore;
using UnityEngine;

/// <summary>
/// 보드 위 조작 (마우스/터치 공통).
///  - 손패 카드: 필드에 드롭 = 등장/사용, 내 디지몬/양육 위에 드롭 = 진화 (드래그 또는 탭→탭)
///  - 내 디지몬: 드래그/탭 → 대상(상대 레스트 디지몬 / 상대 플레이어 영역)을 지정해 공격.
///    [메인] 효과가 있는 카드는 탭하면 정보창(공격하기 + 메인 효과 사용 버튼)이 열린다.
///  - 카드 우클릭 / 길게 누르기: 카드 정보창 (공개된 카드 모두)
///  - 마우스를 올리면 카드가 떠올라 확대 (터치: 쓸 수 없는 카드를 탭하면 고정 확대)
/// 선택 가능한 대상은 엔진의 합법 액션에서만 계산한다.
/// </summary>
public class InputController : MonoBehaviour
{
    public GameController game;
    public BoardView board;
    public GameHud hud;
    public Camera cam;

    enum Mode { Idle, HandDrag, HandSelected, AttackDrag, AttackSelected }
    Mode mode;

    const float LongPressSec = 0.45f, MoveThreshold = 0.25f;

    CardView held, pressCard; int handIndex;
    PermView attacker; int attackerIndex;
    List<GameAction> legal;
    Vector2 downPos; bool moved, longHandled, pinned, ignoreUntilUp;
    float downTime;
    LineRenderer aim;
    Ray ray;
    static readonly Plane table = new Plane(Vector3.up, Vector3.zero);

    void Awake()
    {
        var g = new GameObject("AimLine");
        g.transform.SetParent(transform, false);
        aim = g.AddComponent<LineRenderer>();
        aim.material = new Material(Shader.Find("Sprites/Default"));
        aim.startColor = aim.endColor = new Color(1f, 0.85f, 0.2f);
        aim.startWidth = aim.endWidth = 0.08f;
        aim.positionCount = 2;
        aim.enabled = false;
    }

    SideView Mine { get { return board.Sides[game.Human]; } }

    // 화면 포인터 → 광선 → 테이블 평면(y=0) 좌표 (x, z)
    Vector2 Pointer()
    {
        ray = cam.ScreenPointToRay(PointerInput.Position);
        float e;
        if (table.Raycast(ray, out e)) { var p = ray.GetPoint(e); return new Vector2(p.x, p.z); }
        return new Vector2(9999f, 9999f);
    }

    Vector3 PointAtHeight(float h)
    {
        float e;
        var pl = new Plane(Vector3.up, new Vector3(0f, h, 0f));
        return pl.Raycast(ray, out e) ? ray.GetPoint(e) : new Vector3(0f, h, 0f);
    }

    CardView InfoCardAt()
    {
        var cv = board.PickCard(ray);
        return cv != null && cv.FaceUp ? cv : null;     // 공개된 카드만 (상대 손패/덱/시큐리티는 제외)
    }

    // ================= 프레임 루프 =================
    void Update()
    {
        Vector2 w = Pointer();
        bool blocked = hud.BlocksPointer(PointerInput.Position) || hud.SettingsOpen || hud.ConfirmOpen;
        if (!game.CanHumanAct && mode != Mode.Idle) Cancel();

        if (PointerInput.SecondaryDown && !blocked)
        {   // 우클릭: 정보창 (언제든)
            var cv = InfoCardAt();
            if (cv != null) game.OpenInfo(cv);
        }

        if (PointerInput.Down)
        {
            if (blocked) ignoreUntilUp = true;                                  // UI에서 시작한 입력은 보드로 넘기지 않음
            else if (hud.InfoOpen) { hud.CloseInfo(); ignoreUntilUp = true; }   // 정보창 바깥 클릭 = 닫기
            else
            {
                ignoreUntilUp = false; downPos = w; moved = false; longHandled = false;
                downTime = Time.time; pressCard = InfoCardAt();
                if (game.CanHumanAct) OnDown(w);
            }
        }

        if (PointerInput.Held && !PointerInput.Down && !ignoreUntilUp)
        {
            if ((w - downPos).magnitude > MoveThreshold) moved = true;
            if (!longHandled && !moved && pressCard != null && Time.time - downTime >= LongPressSec)
            {   // 길게 누르기: 정보창 (진행 중이던 드래그는 취소)
                longHandled = true;
                Cancel();
                game.OpenInfo(pressCard);
            }
            else if (!longHandled && game.CanHumanAct) OnHeld(w);
        }

        if (PointerInput.Up)
        {
            if (!ignoreUntilUp && !longHandled && game.CanHumanAct) OnUp(w);
            ignoreUntilUp = false;
        }

        if (!PointerInput.Held && !PointerInput.Down && !PointerInput.Up) UpdateHover();
    }

    // PC 호버:
    //  - 내 손패 카드: 떠올라 확대 + 왼쪽에 정보창
    //  - 필드 카드(양쪽): 확대 없이 정보창만 (효과 + 진화원 목록). 포인터가 화면 왼쪽이면 정보창은 오른쪽에 뜬다
    // 손패는 현재 호버 카드를 계속 맞추고 있으면 유지한다 (떠오른 카드와 아래 카드 사이 깜빡임 방지).
    void UpdateHover()
    {
        if (pinned) return;
        bool allowed = mode == Mode.Idle && !game.Presentation.IsPlaying && !hud.InfoOpen && !hud.SettingsOpen
                       && !hud.BlocksPointer(PointerInput.Position);
        CardView cand = null; bool isHand = false;
        if (allowed)
        {
            var cur = board.HoverUid >= 0 ? board.View(board.HoverUid) : null;
            cand = (cur != null && board.Hits(ray, cur)) ? cur : board.PickCard(ray);
            if (cand != null && !cand.FaceUp) cand = null;                       // 비공개 카드는 제외
            if (cand != null)
            {
                isHand = Mine.Hand.Contains(cand);
                if (!isHand) { var pv = board.PermOf(cand); if (pv == null || pv.Top != cand) cand = null; }   // 필드는 맨 위 카드만
            }
        }
        board.SetHover(cand != null && isHand ? cand.Uid : -1);
        if (cand == null) hud.HideHoverInfo();
        else if (isHand) hud.ShowHoverInfo(cand.Card.Data);
        else hud.ShowHoverInfo(cand.Card.Data, game.SourcesText(cand), PointerInput.Position.x < Screen.width * 0.5f);
    }

    void Pin(CardView cv)      // 손패 카드 전용
    {
        pinned = true;
        board.SetHover(cv.Uid);
        hud.ShowHoverInfo(cv.Card.Data);
    }

    void Unpin()
    {
        if (!pinned) return;
        pinned = false;
        board.SetHover(-1);
        hud.HideHoverInfo();
    }

    // ================= 누름 =================
    void OnDown(Vector2 w)
    {
        Unpin();
        if (mode == Mode.HandSelected) { if (!TryResolveHand(w)) Cancel(); return; }
        if (mode == Mode.AttackSelected) { if (!TryResolveAttack(w)) Cancel(); return; }

        var cv = board.PickCard(ray);
        if (cv == null || !cv.FaceUp) return;
        int hi = Mine.Hand.IndexOf(cv);
        if (hi >= 0) { BeginHand(cv, hi); return; }
        var pv = board.PermOf(cv);
        int bi = pv == null ? -1 : Mine.Battle.IndexOf(pv);
        if (bi >= 0 && pv.Top == cv) BeginAttack(pv, bi);
        else game.OpenInfo(cv);                               // 상대 카드 등: 탭하면 정보창
    }

    void BeginHand(CardView cv, int hi)
    {
        legal = game.LegalActions();
        var targets = new List<CardView>();
        bool canPlay = legal.Contains(new GameAction(ActionType.PlayCard, hi));
        foreach (var a in legal)
        {
            if (a.Type != ActionType.Digivolve || a.Index != hi) continue;
            var pv = a.Target < 0 ? Mine.Breeding : (a.Target < Mine.Battle.Count ? Mine.Battle[a.Target] : null);
            if (pv != null) targets.Add(pv.Top);
        }
        if (!canPlay && targets.Count == 0) { cv.Punch(new Vector3(0.15f, 0f, 0f)); Pin(cv); return; }   // 낼 수 없는 카드: 확대해서 읽을 수 있게
        mode = Mode.HandDrag; held = cv; handIndex = hi;
        board.SetHighlights(targets);
    }

    void BeginAttack(PermView pv, int bi)
    {
        legal = game.LegalActions();
        bool canAttack = legal.Contains(new GameAction(ActionType.Attack, bi, -1));
        bool hasMain = game.MainEffectActions(bi).Count > 0;
        if (!canAttack && !hasMain) { pv.Top.Punch(new Vector3(0.15f, 0f, 0f)); game.OpenInfo(pv.Top); return; }
        attacker = pv; attackerIndex = bi;
        mode = Mode.AttackDrag;
        if (!canAttack) return;                                // 공격은 못 하지만 [메인] 효과는 있음 → 탭하면 정보창
        var enemy = board.Sides[1 - game.Human];
        var targets = new List<CardView> { pv.Top };
        for (int t = 0; t < enemy.Battle.Count; t++)
            if (legal.Contains(new GameAction(ActionType.Attack, bi, t))) targets.Add(enemy.Battle[t].Top);
        board.SetHighlights(targets);
        board.ShowPlayerTarget(true);
    }

    // ================= 드래그 중 =================
    void OnHeld(Vector2 w)
    {
        if (mode == Mode.HandDrag && moved)
            board.DragTo(held, PointAtHeight(board.layout.dragHeight));
        else if (mode == Mode.AttackDrag && moved && legal.Contains(new GameAction(ActionType.Attack, attackerIndex, -1)))
        {
            aim.enabled = true;
            aim.SetPosition(0, attacker.Top.transform.position);
            aim.SetPosition(1, new Vector3(w.x, 0.3f, w.y));
        }
    }

    // ================= 뗌 =================
    void OnUp(Vector2 w)
    {
        if (mode == Mode.HandDrag)
        {
            if (moved) { if (!TryResolveHand(w)) Cancel(); }
            else { mode = Mode.HandSelected; board.Relayout(); }       // 탭: 선택 상태로 대기 (다음 탭으로 대상 지정)
        }
        else if (mode == Mode.AttackDrag)
        {
            aim.enabled = false;
            if (moved && legal.Contains(new GameAction(ActionType.Attack, attackerIndex, -1))) { if (!TryResolveAttack(w)) Cancel(); return; }
            // 탭: [메인] 효과가 있으면 정보창(공격하기 + 효과 버튼), 없으면 바로 대상 선택
            var pv = attacker; int bi = attackerIndex;
            bool canAttack = legal.Contains(new GameAction(ActionType.Attack, bi, -1));
            if (game.MainEffectActions(bi).Count > 0)
            {
                ClearUi();
                game.OpenInfo(pv.Top, canAttack ? "공격하기 (대상 선택)" : null, canAttack ? (System.Action)(() => { BeginAttack(pv, bi); if (mode == Mode.AttackDrag) mode = Mode.AttackSelected; }) : null);
            }
            else mode = Mode.AttackSelected;
        }
    }

    // ================= 해석: 포인터 위치 → 액션 =================
    bool TryResolveHand(Vector2 w)
    {
        var cv = board.PickCard(ray, held);            // 드래그 중인 카드는 무시하고 그 아래 대상을 찾는다
        if (cv != null)
        {
            var pv = board.PermOf(cv);
            if (pv != null && (pv == Mine.Breeding || Mine.Battle.Contains(pv)))
            {
                int t = pv.IsBreeding ? -1 : Mine.Battle.IndexOf(pv);
                var evo = new GameAction(ActionType.Digivolve, handIndex, t);
                if (legal.Contains(evo)) { Submit(evo); return true; }
            }
        }
        var play = new GameAction(ActionType.PlayCard, handIndex);
        if (legal.Contains(play) && board.layout.InBattleZone(w, true)) { Submit(play); return true; }
        return false;
    }

    bool TryResolveAttack(Vector2 w)
    {
        var cv = board.PickCard(ray);
        var enemy = board.Sides[1 - game.Human];
        if (cv != null)
        {
            var pv = board.PermOf(cv);
            int t = pv == null ? -1 : enemy.Battle.IndexOf(pv);
            if (t >= 0)
            {
                var a = new GameAction(ActionType.Attack, attackerIndex, t);
                if (legal.Contains(a)) { Submit(a); return true; }
            }
        }
        var atkPlayer = new GameAction(ActionType.Attack, attackerIndex, -1);
        if (board.layout.InPlayerZone(w, false) && legal.Contains(atkPlayer)) { Submit(atkPlayer); return true; }
        return false;
    }

    void Submit(GameAction a)
    {
        ClearUi();
        game.SubmitAction(a);
    }

    void Cancel() { ClearUi(); board.Relayout(); }

    void ClearUi()
    {
        mode = Mode.Idle; held = null; attacker = null;
        aim.enabled = false;
        board.SetHighlights(null);
        board.ShowPlayerTarget(false);
    }
}
