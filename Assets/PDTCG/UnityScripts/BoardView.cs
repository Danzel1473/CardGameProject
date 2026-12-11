using System.Collections;
using System.Collections.Generic;
using DigiCore;
using UnityEngine;

public class PermView
{
    public List<CardView> Cards = new List<CardView>();   // 0 = 맨 아래 진화원, 마지막 = 맨 위
    public bool Rested, IsBreeding;
    public Permanent Ref;                                  // 엔진의 대응 객체 (Sync 때 연결, DP 표시용)
    public CardView Top { get { return Cards[Cards.Count - 1]; } }
}

public class SideView
{
    public bool Mine;
    public List<CardView> Hand = new List<CardView>(), Security = new List<CardView>(), Deck = new List<CardView>(),
                          EggDeck = new List<CardView>(), Trash = new List<CardView>();
    public List<PermView> Battle = new List<PermView>();
    public PermView Breeding;
}

/// <summary>
/// 카드 뷰들의 소속(손패/필드/덱 …)과 배치를 관리한다.
/// - 연출 중에는 이벤트 핸들러(BoardPresenter)가 목록을 한 단계씩 갱신
/// - 연출이 끝나면 Sync()로 엔진 상태와 강제로 일치시킨다 (핸들러가 놓친 것도 여기서 복구)
/// </summary>
public class BoardView : MonoBehaviour
{
    public BoardLayout layout;
    public GameObject cardPrefab;   // 카드 프리팹 (비워 두면 코드로 생성)
    public SideView[] Sides = new SideView[2];
    public int HoverUid = -1;

    readonly Dictionary<int, CardView> views = new Dictionary<int, CardView>();
    readonly List<CardView> highlighted = new List<CardView>();
    // 필드 줄(0=디지몬, 1=테이머/옵션)의 페이지 상태
    readonly List<PermView>[,] rows = new List<PermView>[2, 2];
    readonly int[,] page = new int[2, 2];
    GameState state;
    GameObject playerMarker;

    // ---------- 초기화 ----------
public void Build(GameState s, int human)
    {
        state = s;
        for (int p = 0; p < 2; p++)
        {
            Sides[p] = new SideView { Mine = p == human };
            var pl = s.Players[p];
            foreach (var z in new[] { pl.Deck, pl.EggDeck, pl.Hand, pl.Security, pl.Trash })
                foreach (var c in z) Make(c);
            foreach (var perm in pl.Battle) foreach (var c in perm.Cards) Make(c);
            if (pl.Breeding != null) foreach (var c in pl.Breeding.Cards) Make(c);
        }
        // 씬에 구워 둔 테이블/존이 있으면 그대로 쓰고, 없으면 기존처럼 코드로 생성한다.
        if (transform.Find("Table") == null) BuildTable();
        // 공격 대상(상대 플레이어) 표시용 마커
        var baked = transform.Find("PlayerTargetMarker");
        playerMarker = baked != null
            ? baked.gameObject
            : Prim.MakeFlat(transform, "PlayerTargetMarker", Prim.Transparent(new Color(1f, 0.3f, 0.2f, 0.35f)),
                            layout.PlayerZoneCenter(false) + new Vector3(0f, 0.006f, 0f), layout.playerZoneSize);
        playerMarker.SetActive(false);
    }

    // 플레이매트 + 존 표시 (에셋 없이 코드로 생성). 아트가 생기면 이 부분을 텍스처 쿼드로 교체.
    void BuildTable()
    {
        Prim.MakeFlat(transform, "Table", Prim.Opaque(new Color(0.09f, 0.16f, 0.15f)), new Vector3(0f, -0.01f, 0f),
                      layout.tableHalfSize * 2f + new Vector2(3f, 3f));
        var zone = Prim.Transparent(new Color(1f, 1f, 1f, 0.07f));
        var cardZone = new Vector2(CardView.W * 0.85f, CardView.H * 0.85f);
        for (int s = 0; s < 2; s++)
        {
            bool mine = s == 0;
            Prim.MakeFlat(transform, "BattleZone" + s, zone, layout.BattleZoneCenter(mine) + new Vector3(0f, 0.002f, 0f), layout.battleZoneSize);
            Vector3[] slots = { layout.PlayerZoneCenter(mine), layout.DeckCenter(mine) };
            foreach (var sp in slots) Prim.MakeFlat(transform, "Slot" + s, zone, sp + new Vector3(0f, 0.002f, 0f), cardZone);
            Prim.MakeFlat(transform, "TrashSlot" + s, zone, Mirror(layout.trashPos, mine), cardZone);
            Prim.MakeFlat(transform, "EggSlot" + s, zone, Mirror(layout.eggDeckPos, mine), cardZone);
            Prim.MakeFlat(transform, "BreedSlot" + s, zone, Mirror(layout.breedingPos, mine), cardZone);
        }
    }

    static Vector3 Mirror(Vector2 v, bool mine) { return mine ? new Vector3(v.x, 0.002f, v.y) : new Vector3(-v.x, 0.002f, -v.y); }

void Make(CardInstance c) { views[c.Uid] = CardView.Create(transform, c, cardPrefab); }

    public CardView View(int uid) { return views[uid]; }
    public SideView Side(int player) { return Sides[player]; }

    // ---------- 엔진 상태와 동기화 ----------
    public void Sync(GameState s, bool instant = false)
    {
        state = s;
        for (int p = 0; p < 2; p++)
        {
            var pl = s.Players[p]; var sv = Sides[p];
            sv.Hand = Map(pl.Hand); sv.Security = Map(pl.Security); sv.Deck = Map(pl.Deck);
            sv.EggDeck = Map(pl.EggDeck); sv.Trash = Map(pl.Trash);
            sv.Battle = new List<PermView>();
            foreach (var perm in pl.Battle) sv.Battle.Add(ToPerm(perm, false));
            sv.Breeding = pl.Breeding != null ? ToPerm(pl.Breeding, true) : null;
        }
        Relayout(instant);
    }

    List<CardView> Map(List<CardInstance> zone)
    {
        var list = new List<CardView>(zone.Count);
        foreach (var c in zone) list.Add(views[c.Uid]);
        return list;
    }

    PermView ToPerm(Permanent perm, bool breeding)
    {
        var pv = new PermView { Rested = perm.Suspended, IsBreeding = breeding, Ref = perm };
        foreach (var c in perm.Cards) pv.Cards.Add(views[c.Uid]);
        return pv;
    }

    // ---------- 배치 ----------
    public void SetHover(int uid) { if (uid != HoverUid) { HoverUid = uid; Relayout(); } }

    // ---------- 필드 줄 / 페이지 ----------
    // sv.Battle의 순서(=엔진 인덱스)는 그대로 두고, 타입별로 줄을 나눠 본다
    void RebuildRows()
    {
        for (int p = 0; p < 2; p++)
        {
            rows[p, 0] = new List<PermView>(); rows[p, 1] = new List<PermView>();
            if (Sides[p] == null) continue;
            foreach (var pv in Sides[p].Battle) rows[p, pv.Top.Card.Data.Type == CardType.Digimon ? 0 : 1].Add(pv);
        }
    }

    bool Paged { get { return layout.overflow == RowOverflow.Pages; } }

    public int PageCount(int side, int row)
    {
        var l = rows[side, row];
        if (l == null || !Paged) return 1;
        return Mathf.Max(1, Mathf.CeilToInt(l.Count / (float)layout.PageCapacity(row)));
    }

    public int Page(int side, int row) { return page[side, row]; }

    public void SetPage(int side, int row, int p)
    {
        RebuildRows();
        p = Mathf.Clamp(p, 0, PageCount(side, row) - 1);
        if (page[side, row] == p) return;
        page[side, row] = p;
        Relayout();
    }

    // 이 카드가 있는 페이지로 이동 (새 카드 등장, 공격/효과 발동 시 화면에 보이게)
    public void Focus(PermView pv)
    {
        if (pv == null || !Paged) return;
        var sv = SideOf(pv);
        if (sv == null || sv.Breeding == pv) return;
        int side = sv == Sides[0] ? 0 : 1;
        RebuildRows();
        int row = pv.Top.Card.Data.Type == CardType.Digimon ? 0 : 1;
        int idx = rows[side, row].IndexOf(pv);
        if (idx >= 0) SetPage(side, row, idx / layout.PageCapacity(row));
    }

    public void FocusCard(int uid) { Focus(PermByCard(uid)); }

    // 이 페이지에 강조 중인 카드(공격/진화 대상 등)가 있는가 → 탭을 노란색으로
    public bool PageHasHighlight(int side, int row, int pg)
    {
        var l = rows[side, row];
        if (l == null || highlighted.Count == 0) return false;
        int cap = layout.PageCapacity(row);
        for (int i = 0; i < l.Count; i++)
            if (i / cap == pg && IsHighlighted(l[i])) return true;
        return false;
    }

    bool IsHighlighted(PermView pv) { foreach (var c in pv.Cards) if (highlighted.Contains(c)) return true; return false; }

    // 강조된 카드가 현재 페이지에 없으면 그 카드가 있는 페이지로 자동 이동
    void RevealHighlighted()
    {
        if (!Paged) return;
        RebuildRows();
        for (int s = 0; s < 2; s++)
            for (int r = 0; r < 2; r++)
            {
                var l = rows[s, r];
                if (l == null || l.Count == 0) continue;
                int cap = layout.PageCapacity(r), first = -1; bool onCurrent = false;
                for (int i = 0; i < l.Count; i++)
                {
                    if (!IsHighlighted(l[i])) continue;
                    int pg = i / cap;
                    if (pg == page[s, r]) onCurrent = true; else if (first < 0) first = pg;
                }
                if (!onCurrent && first >= 0) page[s, r] = first;
            }
        Relayout();
    }

    void PlaceRow(int p, int row, bool mine, bool instant)
    {
        var list = rows[p, row];
        int n = list.Count;
        page[p, row] = Mathf.Clamp(page[p, row], 0, PageCount(p, row) - 1);
        for (int i = 0; i < n; i++)
        {
            var slot = Paged ? layout.BattleRowPaged(row, i, n, page[p, row], mine) : layout.BattleRow(row, i, n, mine);
            PlacePerm(list[i], slot, mine, instant);
        }
    }

    public void Relayout(bool instant = false)
    {
        RebuildRows();
        for (int p = 0; p < 2; p++)
        {
            var sv = Sides[p]; bool mine = sv.Mine;
            int n = sv.Hand.Count;
            int hover = mine ? sv.Hand.FindIndex(v => v.Uid == HoverUid) : -1;
            for (int i = 0; i < n; i++) Place(sv.Hand[i], layout.Hand(i, n, mine, hover), mine, instant);   // 상대 손패는 뒷면
            n = sv.Security.Count;  for (int i = 0; i < n; i++) Place(sv.Security[i], layout.Security(i, n, mine), false, instant);
            n = sv.Deck.Count;      for (int i = 0; i < n; i++) Place(sv.Deck[i], layout.Deck(i, n, mine), false, instant);
            n = sv.EggDeck.Count;   for (int i = 0; i < n; i++) Place(sv.EggDeck[i], layout.EggDeck(i, n, mine), false, instant);
            n = sv.Trash.Count;     for (int i = 0; i < n; i++) Place(sv.Trash[i], layout.Trash(i, n, mine), true, instant);
            PlaceRow(p, 0, mine, instant);
            PlaceRow(p, 1, mine, instant);
            if (sv.Breeding != null) PlacePerm(sv.Breeding, layout.Breeding(mine), mine, instant);
        }
    }

    void Place(CardView v, Slot s, bool faceUp, bool instant)
    {
        v.WantVisible = s.Visible;
        v.SetStack(0);
        if (s.Visible) v.gameObject.SetActive(true);
        v.SetFaceUp(faceUp);
        v.SetTarget(s.Pos, s.Rot, s.Scale, instant);
        if (!s.Visible && v.Arrived) v.gameObject.SetActive(false);
    }

    void PlacePerm(PermView pv, Slot top, bool mine, bool instant)
    {
        int n = pv.Cards.Count;
        if (pv.Rested) top.Rot = Quaternion.Euler(0f, -90f, 0f) * top.Rot;           // 레스트 = 테이블 위에서 90도 회전
        Place(pv.Top, top, true, instant);
        // 진화원은 그리지 않는다. 새 카드가 아직 날아오는 중일 때만 직전 카드를 남겨 둔다.
        bool showSources = !pv.Top.Arrived;
        for (int j = n - 2; j >= 0; j--)
        {
            var s = layout.Source(top, n - 1 - j, mine, showSources);
            Place(pv.Cards[j], s, true, instant);
        }
        for (int j = 0; j < n - 1; j++) pv.Cards[j].SetStack(0);
        pv.Top.SetStack(n - 1);
        // 엔진은 연출보다 앞서 진행하므로, 이 디지몬이 이미 삭제되어 엔진 쪽 Cards가 비어 있을 수 있다 (예: 블록했다가 진 경우의 BlockDeclared 연출).
        // 그때는 Ref.Dp(= Top 접근)가 예외를 던지므로 카드 원본 DP로 표시한다.
        bool refAlive = pv.Ref != null && pv.Ref.Cards.Count > 0;
        pv.Top.SetDp(refAlive ? pv.Ref.Dp : pv.Top.Card.Data.Dp);
    }

    // ---------- 연출 핸들러용 헬퍼 ----------
    public void Detach(CardView v)
    {
        foreach (var sv in Sides)
        {
            sv.Hand.Remove(v); sv.Security.Remove(v); sv.Deck.Remove(v); sv.EggDeck.Remove(v); sv.Trash.Remove(v);
            foreach (var pv in sv.Battle.ToArray()) { pv.Cards.Remove(v); if (pv.Cards.Count == 0) sv.Battle.Remove(pv); }
            if (sv.Breeding != null) { sv.Breeding.Cards.Remove(v); if (sv.Breeding.Cards.Count == 0) sv.Breeding = null; }
        }
    }

    public PermView PermByCard(int uid)
    {
        foreach (var sv in Sides)
        {
            foreach (var pv in sv.Battle) foreach (var c in pv.Cards) if (c.Uid == uid) return pv;
            if (sv.Breeding != null) foreach (var c in sv.Breeding.Cards) if (c.Uid == uid) return sv.Breeding;
        }
        return null;
    }

    public SideView SideOf(PermView pv)
    {
        foreach (var sv in Sides) if (sv.Battle.Contains(pv) || sv.Breeding == pv) return sv;
        return null;
    }

    public void ShowAtCenter(CardView v, float scale = 1.6f)
    {
        v.gameObject.SetActive(true);
        v.SetFaceUp(true);
        var s = layout.Showcase(scale);
        v.SetTarget(s.Pos, s.Rot, s.Scale);
    }

    // 드래그 중: 포인터 아래 공중에 카메라를 보는 자세로 든다
    public void DragTo(CardView v, Vector3 worldPoint)
    {
        var s = layout.Drag(worldPoint);
        v.SetTarget(s.Pos, s.Rot, s.Scale);
    }

    /// <summary>움직이는 카드가 모두 도착할 때까지 대기 (스킵 중이면 즉시 스냅)</summary>
    public IEnumerator Settle(float timeout = 0.8f)
    {
        float t = 0f;
        while (!Anim.Skip && t < timeout && AnyMoving()) { t += Time.deltaTime; yield return null; }
        if (Anim.Skip) foreach (var v in views.Values) v.Snap();
    }

    bool AnyMoving() { foreach (var v in views.Values) if (v.gameObject.activeSelf && !v.Arrived) return true; return false; }

    // ---------- 입력 보조 ----------
    // 카메라에서 가장 가까운 카드를 고른다 (ignore: 드래그 중인 카드처럼 가리는 카드는 제외)
    public CardView PickCard(Ray ray, CardView ignore = null)
    {
        Physics.SyncTransforms();
        CardView best = null; float bestDist = float.MaxValue;
        foreach (var h in Physics.RaycastAll(ray, 200f))
        {
            var cv = h.collider.GetComponent<CardView>();
            if (cv == null || cv == ignore || !cv.gameObject.activeInHierarchy) continue;
            if (h.distance < bestDist) { bestDist = h.distance; best = cv; }
        }
        return best;
    }

    // 현재 광선이 이 카드를 맞추는가 (호버 깜빡임 방지용 히스테리시스)
    public bool Hits(Ray ray, CardView cv)
    {
        if (cv == null || !cv.gameObject.activeInHierarchy) return false;
        Physics.SyncTransforms();
        RaycastHit h;
        var c = cv.GetComponent<Collider>();
        return c != null && c.Raycast(ray, out h, 200f);
    }

    // 셔플 연출: 덱 위쪽 카드들이 들썩인다
    public void ShuffleFx(int player)
    {
        var deck = Sides[player].Deck;
        for (int i = Mathf.Max(0, deck.Count - 3); i < deck.Count; i++)
            deck[i].Punch(new Vector3(Random.Range(-1, 2) * 0.5f, 0.2f, Random.Range(-1, 2) * 0.5f));
    }

    public PermView PermOf(CardView v)
    {
        if (v == null) return null;
        return PermByCard(v.Uid);
    }

    public void SetHighlights(IEnumerable<CardView> cards)
    {
        foreach (var c in highlighted) c.SetHighlight(false);
        highlighted.Clear();
        if (cards == null) return;
        foreach (var c in cards) { c.SetHighlight(true); highlighted.Add(c); }
        if (highlighted.Count > 0) RevealHighlighted();
    }

    public void ShowPlayerTarget(bool on) { playerMarker.SetActive(on); }
}
