using UnityEngine;

public enum RowOverflow { Pages, Compress }

public struct Slot
{
    public Vector3 Pos;
    public Quaternion Rot;
    public float Scale;
    public bool Visible;
}

/// <summary>
/// 2.5D 보드 좌표 계산 전용. 테이블은 XZ 평면(y=0), 내 쪽은 z 음수(카메라 쪽), 상대 쪽은 점대칭.
/// 필드는 두 줄: 앞줄(중앙 쪽)=디지몬, 뒷줄(자기 쪽)=테이머/옵션. 카드가 늘면 축소 → 겹침 순으로 압축한다.
/// </summary>
public class BoardLayout : MonoBehaviour
{
    [Header("Camera")]
    public Vector3 cameraPos = new Vector3(0f, 12f, -6.5f);
    public Vector3 cameraLookAt = new Vector3(0f, 0f, -0.2f);
    public Vector2 tableHalfSize = new Vector2(8.2f, 4.7f);

    [Header("Hand (mine = near camera, enemy = far side, face-down)")]
    public Vector3 handPos = new Vector3(0f, 1.3f, -4.5f);
    public float enemyHandY = 0.8f;
    public float handHalfWidth = 4.2f, handStep = 1.05f, handRollDeg = 7f, handSag = 0.2f;
    public float handPitch = 70f;
    public float handScale = 1f, hoverScale = 1.4f, hoverLift = 0.7f, hoverToward = 0.9f, hoverPush = 0.9f, enemyHandScale = 0.6f;

    [Header("Field rows (plane coords: x, z)")]
    public float battleCenterX = 0.5f;
    public float digimonRowZ = -0.95f, tamerRowZ = -2.55f;       // 앞줄(디지몬) / 뒷줄(테이머·옵션)
    public float battleHalfWidth = 4.6f, rowGap = 0.12f;
    public float digimonScale = 0.85f, tamerScale = 0.7f;
    public float minDigimonScale = 0.6f, minTamerScale = 0.5f;   // 1단계 압축: 여기까지 카드를 줄인다
    public float minStepRatio = 0.28f;                           // 2단계 압축: 그래도 넘치면 겹친다 (카드 폭의 28%까지)
    [Tooltip("Pages: 카드 크기를 유지하고 넘치면 페이지 탭으로 나눔 / Compress: 축소 후 겹침")]
    public RowOverflow overflow = RowOverflow.Pages;
    public float sourcePeek = 0.22f;

    [Header("Other zones")]
    public Vector2 breedingPos = new Vector2(-6.2f, -1.45f);
    public Vector2 securityPos = new Vector2(6.5f, -1.45f);
    public Vector2 deckPos = new Vector2(6.9f, -3.3f), eggDeckPos = new Vector2(-6.9f, -3.3f), trashPos = new Vector2(5.3f, -3.3f);
    public float pileScale = 0.7f;

    [Header("Showcase / Drag")]
    public Vector3 showcasePos = new Vector3(0f, 2.2f, -0.3f);
    public float dragHeight = 1.6f;

    [Header("Hit zones")]
    public Vector2 battleZoneSize = new Vector2(11f, 3.9f);
    public Vector2 playerZoneSize = new Vector2(2.0f, 3.0f);

    public float CameraPitch
    {
        get { Vector3 d = cameraLookAt - cameraPos; return Mathf.Atan2(-d.y, d.z) * Mathf.Rad2Deg; }
    }

    static Vector3 Tab(Vector2 v, float y, bool mine) { return mine ? new Vector3(v.x, y, v.y) : new Vector3(-v.x, y, -v.y); }
    static Quaternion Flat(float rot, bool mine) { return Quaternion.Euler(90f, -rot + (mine ? 0f : 180f), 0f); }

    // ---- 손패 ----
    public Slot Hand(int i, int n, bool mine, int hover)
    {
        float t = i - (n - 1) * 0.5f;
        float step = n > 1 ? Mathf.Min(handStep, handHalfWidth * 2f / (n - 1)) : 0f;
        float norm = n > 1 ? t / ((n - 1) * 0.5f) : 0f;
        float x = t * step, y = -handSag * norm * norm, roll = -norm * handRollDeg;
        float pitch = handPitch, scale = mine ? handScale : enemyHandScale, up = 0f, toward = 0f;
        float depth = i * 0.014f;
        if (mine && hover >= 0)
        {
            if (i == hover) { up = hoverLift; toward = hoverToward; pitch = CameraPitch; roll = 0f; scale = hoverScale; depth = 0.4f; }
            else x += Mathf.Sign(i - hover) * hoverPush / (1f + Mathf.Abs(i - hover) * 0.5f);
        }
        float rad = pitch * Mathf.Deg2Rad;
        Vector3 normal = new Vector3(0f, Mathf.Sin(rad), -Mathf.Cos(rad));
        Vector3 pos = mine
            ? new Vector3(handPos.x + x, handPos.y + y + up, handPos.z + toward)
            : new Vector3(handPos.x + x, enemyHandY + y, -handPos.z + 0.4f);
        return new Slot { Pos = pos + normal * depth, Rot = Quaternion.Euler(pitch, 0f, roll), Scale = scale, Visible = true };
    }

    // ---- 필드 한 줄 (row 0 = 디지몬, row 1 = 테이머/옵션) ----
    // 압축 규칙: ① 기본 크기로 들어가면 그대로 ② 넘치면 카드를 최소 크기까지 축소 ③ 그래도 넘치면 겹치기(오른쪽 카드가 위)
    public Slot BattleRow(int row, int i, int n, bool mine)
    {
        float baseScale = row == 0 ? digimonScale : tamerScale;
        float minScale = row == 0 ? minDigimonScale : minTamerScale;
        float avail = 2f * battleHalfWidth;
        float scale = baseScale;
        float step = CardView.W * scale + rowGap;
        if (n * step > avail)
        {
            scale = Mathf.Clamp((avail / n - rowGap) / CardView.W, minScale, baseScale);
            step = CardView.W * scale + rowGap;
            if (n * step > avail)
                step = Mathf.Max((avail - CardView.W * scale) / Mathf.Max(1, n - 1), CardView.W * scale * minStepRatio);
        }
        float x = battleCenterX + (i - (n - 1) * 0.5f) * step;
        float z = row == 0 ? digimonRowZ : tamerRowZ;
        return new Slot { Pos = Tab(new Vector2(x, z), 0.04f + i * 0.004f, mine), Rot = Flat(0f, mine), Scale = scale, Visible = true };
    }

    // ---- 페이지 방식: 한 페이지에 들어가는 장수 (카드 크기는 항상 기본값 유지) ----
    public int PageCapacity(int row)
    {
        float scale = row == 0 ? digimonScale : tamerScale;
        float step = CardView.W * scale + rowGap;
        return Mathf.Max(1, Mathf.FloorToInt((2f * battleHalfWidth + rowGap) / step));
    }

    // 한 줄의 i번째 카드. 현재 페이지가 아닌 카드는 옆으로 밀려나며 숨겨진다.
    public Slot BattleRowPaged(int row, int i, int n, int page, bool mine)
    {
        float scale = row == 0 ? digimonScale : tamerScale;
        float step = CardView.W * scale + rowGap;
        int cap = PageCapacity(row);
        int pages = Mathf.Max(1, Mathf.CeilToInt(n / (float)cap));
        int pageOf = i / cap, slotInPage = i % cap;
        float slots = pages == 1 ? n : cap;                          // 한 페이지뿐이면 가운데 정렬, 여러 페이지면 격자 정렬(페이지마다 위치 고정)
        float x = battleCenterX + (slotInPage - (slots - 1) * 0.5f) * step + (pageOf - page) * (2f * battleHalfWidth + 3f);
        float z = row == 0 ? digimonRowZ : tamerRowZ;
        return new Slot { Pos = Tab(new Vector2(x, z), 0.04f, mine), Rot = Flat(0f, mine), Scale = scale, Visible = pageOf == page };
    }

    // 페이지 탭 UI의 기준 위치: 줄의 바깥쪽 끝 (상대 쪽은 점대칭)
    public Vector3 RowTabAnchor(int row, bool mine)
    {
        float z = row == 0 ? digimonRowZ : tamerRowZ;
        return Tab(new Vector2(battleCenterX - battleHalfWidth - 0.05f, z), 0.05f, mine);
    }

    // ---- 진화원: 화면에는 그리지 않는다 (카드의 "×N" 배지로 표시). 진화 직후 새 카드가 도착하기 전까지만
    //      직전 카드(depth 1)를 보여줘서 카드가 먼저 사라져 보이지 않게 한다 ----
    public Slot Source(Slot top, int depth, bool mine, bool show)
    {
        top.Pos += new Vector3(0f, -0.007f * depth, 0f);
        top.Visible = top.Visible && show && depth <= 1;
        return top;
    }

    public Slot Breeding(bool mine)
    {
        return new Slot { Pos = Tab(breedingPos, 0.04f, mine), Rot = Flat(0f, mine), Scale = digimonScale, Visible = true };
    }

    public Slot Security(int i, int n, bool mine)
    {
        float step = Mathf.Min(0.3f, 1.8f / Mathf.Max(1, n));
        float z = (i - (n - 1) * 0.5f) * step;
        return new Slot { Pos = Tab(securityPos + new Vector2(0f, z), 0.02f + i * 0.012f, mine), Rot = Flat(90f, mine), Scale = 0.62f, Visible = true };
    }

    public Slot Pile(Vector2 basePos, int i, int n, bool mine)
    {
        int fromTop = n - 1 - i;
        return new Slot { Pos = Tab(basePos, 0.02f + i * 0.012f, mine), Rot = Flat(0f, mine), Scale = pileScale, Visible = fromTop < 3 };
    }
    public Slot Deck(int i, int n, bool mine) { return Pile(deckPos, i, n, mine); }
    public Slot EggDeck(int i, int n, bool mine) { return Pile(eggDeckPos, i, n, mine); }
    public Slot Trash(int i, int n, bool mine) { return Pile(trashPos, i, n, mine); }

    public Slot Showcase(float scale)
    {
        return new Slot { Pos = showcasePos, Rot = Quaternion.Euler(CameraPitch, 0f, 0f), Scale = scale, Visible = true };
    }

    public Slot Drag(Vector3 p)
    {
        return new Slot { Pos = p, Rot = Quaternion.Euler(CameraPitch, 0f, 0f), Scale = 1.1f, Visible = true };
    }

    // ---- 입력 판정 / 위치 조회 ----
    public bool InBattleZone(Vector2 w, bool mine) { return InRect(w, BattleZoneCenter(mine), battleZoneSize); }
    public bool InPlayerZone(Vector2 w, bool mine) { return InRect(w, Tab(securityPos, 0f, mine), playerZoneSize); }
    public Vector3 PlayerZoneCenter(bool mine) { return Tab(securityPos, 0f, mine); }
    public Vector3 BattleZoneCenter(bool mine) { return Tab(new Vector2(battleCenterX, (digimonRowZ + tamerRowZ) * 0.5f), 0f, mine); }
    public Vector3 DeckCenter(bool mine) { return Tab(deckPos, 0f, mine); }
    public Vector3 TrashCenter(bool mine) { return Tab(trashPos, 0f, mine); }
    public Vector3 EggDeckCenter(bool mine) { return Tab(eggDeckPos, 0f, mine); }

    static bool InRect(Vector2 w, Vector3 c, Vector2 size)
    {
        return Mathf.Abs(w.x - c.x) <= size.x * 0.5f && Mathf.Abs(w.y - c.z) <= size.y * 0.5f;
    }

    public Vector3[] FitPoints()
    {
        float hx = handHalfWidth + 0.75f;
        return new[]
        {
            new Vector3(-tableHalfSize.x, 0f, -tableHalfSize.y), new Vector3(tableHalfSize.x, 0f, -tableHalfSize.y),
            new Vector3(-tableHalfSize.x, 0f, tableHalfSize.y),  new Vector3(tableHalfSize.x, 0f, tableHalfSize.y),
            new Vector3(-hx, handPos.y, handPos.z), new Vector3(hx, handPos.y, handPos.z)
        };
    }
}
