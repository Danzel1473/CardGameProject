using System.Collections;
using DigiCore;
using UnityEngine;

/// <summary>엔진 이벤트 → 카드 이동/연출. 연출 큐(PresentationQueue)에 핸들러로 등록된다.</summary>
public class BoardPresenter : MonoBehaviour
{
    public BoardView board;
    public GameHud hud;
    public FxPlayer fx;
    public Transform cameraRoot;
    public int human;

    public void Register(PresentationQueue q)
    {
        q.Register(GameEventType.MulliganDecided, OnMulligan);
        q.Register(GameEventType.Draw, OnDraw);
        q.Register(GameEventType.Hatched, OnHatched);
        q.Register(GameEventType.MovedToBattle, OnMoved);
        q.Register(GameEventType.CardPlayed, OnPlayed);
        q.Register(GameEventType.Digivolved, OnDigivolved);
        q.Register(GameEventType.EffectTriggered, OnEffect);
        q.Register(GameEventType.Rested, OnRested);
        q.Register(GameEventType.AttackDeclared, OnAttack);
        q.Register(GameEventType.BlockDeclared, OnBlock);
        q.Register(GameEventType.SecurityRevealed, OnSecurityRevealed);
        q.Register(GameEventType.SecurityDone, OnSecurityDone);
        q.Register(GameEventType.BattleResolved, OnBattle);
        q.Register(GameEventType.Destroyed, OnDestroyed);
        q.Register(GameEventType.SecurityRecovered, OnRecovered);
        q.Register(GameEventType.TurnStart, OnTurnStart);
        q.Register(GameEventType.MemoryChanged, OnMemory);
        q.Register(GameEventType.TurnEndTiming, OnTurnEndTiming);
    }

    string Who(int player) { return player == human ? "" : "상대 "; }

    // 멀리건: 패 전체가 덱으로 돌아가 섞이고, 이어지는 Draw 이벤트로 5장을 다시 뽑는다
    IEnumerator OnMulligan(GameEvent e)
    {
        var sv = board.Side(e.Player);
        if (e.Value != 1) { if (!GameSettings.SkipToast) hud.Toast(Who(e.Player) + "패 유지"); yield break; }
        foreach (var c in sv.Hand.ToArray()) { board.Detach(c); sv.Deck.Add(c); }
        board.Relayout();
        if (GameSettings.SkipMulliganFx) yield break;               // 연출 생략: 카드는 이미 덱으로 보내 두고 바로 다시 뽑는다
        hud.Toast(Who(e.Player) + "멀리건: 패 전체를 덱에 섞고 다시 뽑습니다");
        yield return board.Settle(0.6f);
        board.ShuffleFx(e.Player);
        yield return Anim.Wait(0.4f);
    }

    IEnumerator OnDraw(GameEvent e)
    {
        var v = board.View(e.CardUid);
        board.Detach(v);
        board.Side(e.Player).Hand.Add(v);
        board.Relayout();
        yield return board.Settle(0.25f);
    }

    IEnumerator OnHatched(GameEvent e)
    {
        var v = board.View(e.CardUid);
        board.Detach(v);
        board.Side(e.Player).Breeding = new PermView { Cards = { v }, IsBreeding = true };
        board.Relayout();
        yield return board.Settle(0.4f);
    }

    IEnumerator OnMoved(GameEvent e)
    {
        var sv = board.Side(e.Player);
        if (sv.Breeding != null) { var pv = sv.Breeding; pv.IsBreeding = false; sv.Breeding = null; sv.Battle.Add(pv); board.Focus(pv); }
        board.Relayout();
        yield return board.Settle(0.4f);
    }

    IEnumerator OnPlayed(GameEvent e)
    {
        var v = board.View(e.CardUid);
        var sv = board.Side(e.Player);
        board.Detach(v);
        if (v.Card.Data.Type == CardType.Option)
        {   // 옵션은 중앙에 잠깐 공개 후 트래시로
            board.ShowAtCenter(v);
            board.Relayout();
            yield return board.Settle(0.4f);
            yield return Anim.Wait(0.4f);
            sv.Trash.Add(v);
            board.Relayout();
            yield return board.Settle(0.3f);
            yield break;
        }
        var perm = new PermView { Cards = { v } };
        sv.Battle.Add(perm);
        board.Focus(perm);
        board.Relayout();
        yield return board.Settle(0.4f);
        if (fx.IsSpecial(v.Card.Data)) yield return fx.Play(perm, v.Card.Data, false);   // 특수 연출은 끝까지 재생
        else fx.PlayAsync(perm, v.Card.Data, false);                                      // 일반 연출은 기다리지 않음
    }

    IEnumerator OnDigivolved(GameEvent e)
    {
        var v = board.View(e.CardUid);
        var pv = board.PermByCard(e.TargetUid);
        board.Detach(v);
        if (pv != null) { pv.Cards.Add(v); board.Focus(pv); }
        board.Relayout();
        yield return board.Settle(0.4f);
        board.Relayout();                       // 새 카드가 도착했으니 진화원(직전 카드)은 숨기고 ×N 배지만 남긴다
        if (pv == null) yield break;
        // 일반 진화: 연출을 띄워 놓고 바로 다음 이벤트(진화 드로우)로 넘어간다
        if (fx.IsSpecial(v.Card.Data)) yield return fx.Play(pv, v.Card.Data, true);
        else fx.PlayAsync(pv, v.Card.Data, true);
    }

    // 효과 발동 표시: 카드가 튀어오르고 효과 문구가 잠깐 뜬다
    IEnumerator OnEffect(GameEvent e)
    {
        var src = board.View(e.CardUid);                        // 효과를 가진 카드 (진화원 효과면 진화원 카드)
        var pv = board.PermByCard(e.CardUid);
        board.FocusCard(e.CardUid);
        if (GameSettings.SkipToast) yield break;
        var d = src.Card.Data;
        if (e.TargetUid == -9999)                                  // 보류 처리(18-1): 턴 종료 시에 예약된 효과를 처리
        {
            hud.Toast(Who(e.Player) + d.Name + "  [보류 처리] 이 턴 종료 시의 예약 효과를 처리합니다");
            yield return Anim.Wait(0.3f);
            yield break;
        }
        bool inherited = e.TargetUid < 0;
        int idx = inherited ? -e.TargetUid - 1 : e.TargetUid;
        var list = inherited ? d.Inherited : d.Effects;
        if (idx >= 0 && idx < list.Count)
        {
            (pv != null ? pv.Top : src).Pop(0.18f);
            string line = inherited ? CardText.InheritedEffectLine(d, list[idx]) : CardText.EffectLine(d, list[idx]);
            string who = pv != null ? pv.Top.Card.Data.Name : d.Name;
            hud.Toast(Who(e.Player) + who + "  " + (inherited ? "(" + d.Name + ") " : "") + line);
        }
        yield return Anim.Wait(0.25f);
    }

    IEnumerator OnRested(GameEvent e)
    {
        var pv = board.PermByCard(e.CardUid);
        if (pv != null) { pv.Rested = true; board.Focus(pv); }
        board.Relayout();
        yield return Anim.Wait(0.15f);
    }

    IEnumerator OnAttack(GameEvent e)
    {
        var pv = board.PermByCard(e.CardUid);
        if (pv == null) yield break;
        pv.Rested = true;
        var tpv = e.TargetUid != 0 ? board.PermByCard(e.TargetUid) : null;
        board.Focus(pv); board.Focus(tpv);
        board.Relayout();
        Vector3 from = pv.Top.TargetPos, to;
        var side = board.SideOf(pv);
        to = tpv != null ? tpv.Top.TargetPos : board.layout.PlayerZoneCenter(side != null && !side.Mine);
        pv.Top.Punch((to - from).normalized * 0.9f);
        yield return Anim.Wait(0.2f);
    }

    IEnumerator OnBlock(GameEvent e)
    {
        var pv = board.PermByCard(e.CardUid);
        if (pv != null) { pv.Rested = true; board.Focus(pv); }
        board.Relayout();
        yield return Anim.Wait(0.25f);
    }

    // 체크된 카드는 시큐리티를 떠나 어느 영역에도 속하지 않는다 (13-1-6). 효과/배틀이 끝나면 SecurityDone으로 트래시로 간다.
    // 시큐리티 효과로 등장하는 경우(CardPlayed)는 이 자리(중앙)에서 필드로 간다.
    IEnumerator OnSecurityRevealed(GameEvent e)
    {
        var v = board.View(e.CardUid);
        board.Detach(v);
        board.Relayout();
        if (GameSettings.SkipSecurityFx) yield break;               // 연출 생략: 제자리에 둔 채 다음 이벤트로
        board.ShowAtCenter(v, 1.5f);
        yield return board.Settle(0.4f);
        yield return Anim.Wait(e.Value == 1 ? 0.8f : 0.5f);        // 시큐리티 효과가 있는 카드는 조금 더 길게 보여준다
    }

    IEnumerator OnSecurityDone(GameEvent e)
    {
        if (e.Value != 1) yield break;                              // 0 = 이미 필드 등으로 이동함
        var v = board.View(e.CardUid);
        board.Detach(v);
        board.Side(e.Player).Trash.Add(v);
        board.Relayout();
        yield return board.Settle(0.3f);
    }

    IEnumerator OnBattle(GameEvent e)
    {
        if (GameSettings.SkipBattleFx) yield break;
        yield return Anim.HitStop(0.05f);
        if (cameraRoot != null) yield return Anim.Shake(cameraRoot);
    }

    IEnumerator OnDestroyed(GameEvent e)
    {
        var pv = board.PermByCard(e.CardUid);
        if (pv == null) yield break;
        var sv = board.SideOf(pv);
        board.Focus(pv);
        yield return Anim.Wait(0.2f);
        foreach (var c in pv.Cards.ToArray()) { board.Detach(c); sv.Trash.Add(c); }
        board.Relayout();
        yield return board.Settle(0.4f);
    }

    IEnumerator OnRecovered(GameEvent e)
    {
        var sv = board.Side(e.Player);
        if (sv.Deck.Count > 0) { var v = sv.Deck[sv.Deck.Count - 1]; board.Detach(v); sv.Security.Add(v); }
        board.Relayout();
        yield return board.Settle(0.3f);
    }

    IEnumerator OnTurnStart(GameEvent e)
    {
        var sv = board.Side(e.Player);
        foreach (var pv in sv.Battle) pv.Rested = false;
        if (sv.Breeding != null) sv.Breeding.Rested = false;
        board.Relayout();
        if (hud != null) hud.SetTurn(e.Player == human, e.Value);
        yield return Anim.Wait(0.3f);
    }

    IEnumerator OnMemory(GameEvent e)
    {
        if (hud != null) hud.SetMemory(e.Player == human ? e.Value : -e.Value);
        yield return null;
    }

    IEnumerator OnTurnEndTiming(GameEvent e)
    {
        if (hud != null) hud.Flash("턴 종료 시");
        yield return Anim.Wait(0.35f);
    }
}
