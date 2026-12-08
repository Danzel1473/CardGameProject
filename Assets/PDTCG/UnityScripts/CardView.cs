using DigiCore;
using TMPro;
using UnityEngine;

/// <summary>
/// 2.5D 카드 한 장. 앞면/뒷면 쿼드 2장 + 글자 + 하이라이트 + 바닥 그림자.
/// 목표 위치/회전/크기만 지정하면 부드럽게 따라가고, 이동 중에는 살짝 떠올랐다 내려앉으며, 뒤집힘도 회전으로 자연스럽게 보인다.
/// 아트가 없는 프로토타입용으로 코드로 생성한다. 나중에 앞면 머티리얼에 카드 텍스처를 넣으면 된다.
/// </summary>
public class CardView : MonoBehaviour
{
    public const float W = 1.5f, H = 2.1f;
    public const float ArtW = 1.34f, ArtH = 0.96f, ArtAspect = ArtW / ArtH;   // 일러스트 영역 (카드 이미지는 이 비율로 가운데를 잘라 채운다)
    static readonly Quaternion FlipY = Quaternion.Euler(0f, 180f, 0f);

    public int Uid;
    public CardInstance Card;

    [SerializeField] GameObject textsRoot, glow, stackRoot;   // 프리팹에 구워 둔 구조 (프리팹 없이 코드로 만들 때는 Build가 채운다)
    GameObject shadow;                                        // 테이블에 투영되는 독립 오브젝트라 런타임에 만든다
    [SerializeField] MeshRenderer frontRenderer, backRenderer, artRenderer;
    [SerializeField] TextMeshPro nameText, costText, evoText, dpText, stackText;
    Vector3 pos, tPos, punch;
    Quaternion rot = Quaternion.identity, tRot = Quaternion.identity, slotRot = Quaternion.identity;
    float scale = 1f, tScale = 1f;
    bool faceUp, inited, frontShown = true;
    float pop;
    public bool WantVisible = true;       // false면 목표에 도착한 뒤 숨긴다 (덱 아래쪽 카드 등)
    public bool FaceUp { get { return faceUp; } }
    static Camera cam;

public static CardView Create(Transform parent, CardInstance card, GameObject prefab = null)
    {
        if (prefab != null)
        {
            // 프리팹 경로: 구조는 이미 있으니 카드 데이터만 채운다
            var inst = Object.Instantiate(prefab, parent, false);
            inst.name = "Card_" + card.Uid + "_" + card.Data.Name;
            var pv = inst.GetComponent<CardView>();
            pv.Setup(card, parent);
            return pv;
        }
        var go = new GameObject("Card_" + card.Uid + "_" + card.Data.Name);
        go.transform.SetParent(parent, false);
        var v = go.AddComponent<CardView>();
        v.Build(card, parent);
        return v;
    }

    public static Color ColorOf(CardData d)
    {
        if (d.Type == CardType.Option) return new Color(0.25f, 0.55f, 0.35f);
        if (d.Type == CardType.Tamer) return new Color(0.75f, 0.6f, 0.2f);
        if (d.Type == CardType.DigiEgg) return new Color(0.7f, 0.7f, 0.75f);
        if ((d.Colors & CardColor.Red) != 0) return new Color(0.75f, 0.25f, 0.25f);
        if ((d.Colors & CardColor.Blue) != 0) return new Color(0.25f, 0.4f, 0.8f);
        if ((d.Colors & CardColor.Green) != 0) return new Color(0.3f, 0.65f, 0.3f);
        if ((d.Colors & CardColor.Yellow) != 0) return new Color(0.85f, 0.75f, 0.25f);
        if ((d.Colors & CardColor.Black) != 0) return new Color(0.2f, 0.2f, 0.25f);
        if ((d.Colors & CardColor.Purple) != 0) return new Color(0.5f, 0.3f, 0.7f);
        return new Color(0.9f, 0.9f, 0.9f);
    }

    TextMeshPro MakeText(string n, Vector2 p, float size, TextAlignmentOptions align, Transform parent = null, float width = -1f)
    {
        var g = new GameObject(n);
        g.transform.SetParent(parent != null ? parent : textsRoot.transform, false);
        g.transform.localPosition = new Vector3(p.x, p.y, -0.012f);       // 앞면(-Z) 쪽으로 살짝 띄움
        var t = g.AddComponent<TextMeshPro>();
        KoreanFont.Apply(t);
        t.fontSize = size; t.alignment = align; t.color = Color.white;
        t.rectTransform.sizeDelta = new Vector2(width > 0f ? width : W - 0.1f, 0.5f);
        return t;
    }

    void Build(CardInstance card, Transform parent)
    {
        Card = card; Uid = card.Uid;
        var size = new Vector2(W, H);
        // 앞면(-Z를 봄), 뒷면(+Z를 봄, 약간 뒤), 하이라이트(더 큰 쿼드, 가장 뒤)
        Prim.MakeQuad(transform, "Front", Prim.Opaque(ColorOf(card.Data)), Vector3.zero, size, Quaternion.identity);
        var backTex = CardArt.Back();
        Prim.MakeQuad(transform, "Back", backTex != null ? Prim.Textured(backTex, W / H) : Prim.Opaque(new Color(0.12f, 0.14f, 0.3f)), new Vector3(0f, 0f, 0.003f), size, FlipY);
        // 일러스트(카드 이미지 또는 자동 생성 플레이스홀더) + 이름 띠
        Prim.MakeQuad(transform, "Art", Prim.Textured(CardArt.GetOrPlaceholder(card.Data), ArtAspect), new Vector3(0f, 0f, -0.004f), new Vector2(ArtW, ArtH), Quaternion.identity);
        Prim.MakeQuad(transform, "NameStrip", Prim.Transparent(new Color(0f, 0f, 0f, 0.6f)), new Vector3(0f, -0.62f, -0.007f), new Vector2(ArtW, 0.3f), Quaternion.identity);
        glow = Prim.MakeQuad(transform, "Glow", Prim.Transparent(new Color(1f, 0.9f, 0.2f, 0.9f)), new Vector3(0f, 0f, 0.006f), size + new Vector2(0.22f, 0.22f), Quaternion.identity);
        glow.SetActive(false);

        textsRoot = new GameObject("Texts");
        textsRoot.transform.SetParent(transform, false);
        nameText = MakeText("Name", new Vector2(0f, -0.62f), 2.1f, TextAlignmentOptions.Center, null, ArtW - 0.1f);
        // 왼쪽 위: 등장(사용) 코스트 / 진화 코스트. 왼쪽 정렬 글자는 카드 안쪽에서 시작하도록 좁은 영역으로 둔다.
        costText = MakeText("Cost", new Vector2(-0.23f, 0.9f), 2.3f, TextAlignmentOptions.Left, null, 0.9f);
        evoText = MakeText("Evo", new Vector2(-0.23f, 0.66f), 1.9f, TextAlignmentOptions.Left, null, 0.9f);
        evoText.color = new Color(0.65f, 0.88f, 1f);
        dpText = MakeText("DP", new Vector2(0f, -0.91f), 2.5f, TextAlignmentOptions.Center);
        nameText.text = card.Data.Name;
        costText.text = card.Data.Type == CardType.Option ? "사용 " + card.Data.PlayCost
                      : card.Data.Type == CardType.DigiEgg ? "" : "등장 " + card.Data.PlayCost;
        evoText.text = CardText.EvolveCostLabel(card.Data);
        dpText.text = card.Data.Dp > 0 ? card.Data.Dp.ToString() : "";
        BuildStackBadge();
        nameText.text = card.Data.Name;
        costText.text = card.Data.Type == CardType.DigiEgg ? "" : card.Data.PlayCost.ToString();
        dpText.text = card.Data.Dp > 0 ? card.Data.Dp.ToString() : "";
        stackText.text = "";

        var col = gameObject.AddComponent<BoxCollider>();
        col.size = new Vector3(W, H, 0.05f);

        // 바닥 그림자: 카드의 자식이 아니라 독립 오브젝트로 테이블 위에 투영된 위치에 놓는다
        shadow = Prim.MakeFlat(parent, "Shadow_" + card.Uid, Prim.Transparent(new Color(0f, 0f, 0f, 0.3f)), Vector3.zero, size);
    }

// 프리팹으로 만든 카드에 이 카드의 데이터를 입힌다 (Build의 '데이터' 부분과 같은 결과)
    void Setup(CardInstance card, Transform parent)
    {
        Card = card; Uid = card.Uid;
        frontRenderer.sharedMaterial = Prim.Opaque(ColorOf(card.Data));
        var backTex = CardArt.Back();
        if (backTex != null) backRenderer.sharedMaterial = Prim.Textured(backTex, W / H);
        artRenderer.sharedMaterial = Prim.Textured(CardArt.GetOrPlaceholder(card.Data), ArtAspect);

        foreach (var t in new[] { nameText, costText, evoText, dpText, stackText }) KoreanFont.Apply(t);
        nameText.text = card.Data.Name;
        costText.text = card.Data.Type == CardType.DigiEgg ? "" : card.Data.PlayCost.ToString();
        evoText.text = CardText.EvolveCostLabel(card.Data);
        dpText.text = card.Data.Dp > 0 ? card.Data.Dp.ToString() : "";
        stackText.text = "";
        stackRoot.SetActive(false);
        glow.SetActive(false);

        shadow = Prim.MakeFlat(parent, "Shadow_" + card.Uid, Prim.Transparent(new Color(0f, 0f, 0f, 0.3f)), Vector3.zero, new Vector2(W, H));
    }


    // 진화원이 몇 장 쌓였는지: 카드 왼쪽 아래에 겹친 카드 아이콘 + "×N" (진화원 카드 자체는 화면에 그리지 않는다)
    void BuildStackBadge()
    {
        stackRoot = new GameObject("StackBadge");
        stackRoot.transform.SetParent(textsRoot.transform, false);
        stackRoot.transform.localPosition = new Vector3(-0.47f, -0.3f, 0f);   // 일러스트 왼쪽 아래 (이름 띠 위)
        var r = stackRoot.transform;
        Prim.MakeQuad(r, "Bg", Prim.Opaque(new Color(0.07f, 0.09f, 0.17f)), new Vector3(0.1f, 0f, -0.006f), new Vector2(0.84f, 0.38f), Quaternion.identity);
        Prim.MakeQuad(r, "I0", Prim.Opaque(new Color(0.45f, 0.52f, 0.72f)), new Vector3(-0.2f, 0.05f, -0.008f), new Vector2(0.15f, 0.22f), Quaternion.identity);
        Prim.MakeQuad(r, "I1", Prim.Opaque(new Color(0.7f, 0.77f, 0.92f)), new Vector3(-0.16f, 0f, -0.009f), new Vector2(0.15f, 0.22f), Quaternion.identity);
        Prim.MakeQuad(r, "I2", Prim.Opaque(new Color(0.96f, 0.98f, 1f)), new Vector3(-0.12f, -0.05f, -0.010f), new Vector2(0.15f, 0.22f), Quaternion.identity);
        stackText = MakeText("Count", new Vector2(0.2f, 0f), 3f, TextAlignmentOptions.Left, r);
        stackText.rectTransform.sizeDelta = new Vector2(0.5f, 0.34f);
        stackText.transform.localPosition = new Vector3(0.2f, 0f, -0.014f);
        stackRoot.SetActive(false);
    }

    // ---- 외부 API ----
    public void SetTarget(Vector3 p, Quaternion r, float s, bool instant = false)
    {
        tPos = p; slotRot = r; tScale = s;
        RecomputeRot();
        if (instant || !inited) { Snap(); inited = true; }
    }

    public void SetFaceUp(bool up) { faceUp = up; RecomputeRot(); }

    void RecomputeRot() { tRot = faceUp ? slotRot : slotRot * FlipY; }   // 뒤집힘 = 카드 로컬 Y축 180도

    public void SetHighlight(bool on) { glow.SetActive(on); }

    public void SetStack(int sources) { stackRoot.SetActive(sources > 0); stackText.text = "×" + sources; }

    public void SetDp(int dp) { dpText.text = Card.Data.Type == CardType.Digimon ? dp.ToString() : ""; }

    public void Punch(Vector3 offset) { punch = offset; }

    public void Pop(float amount) { pop = amount; }   // 크기가 순간 커졌다 돌아오는 연출

    public Vector3 TargetPos { get { return tPos; } }

    public bool Arrived
    {
        get { return (pos - tPos).sqrMagnitude < 0.01f && Quaternion.Angle(rot, tRot) < 4f && Mathf.Abs(scale - tScale) < 0.04f; }
    }

    public void Snap() { pos = tPos; rot = tRot; scale = tScale; punch = Vector3.zero; pop = 0f; Apply(0f); }

    void Apply(float lift)
    {
        transform.localPosition = pos + punch + new Vector3(0f, lift, 0f);
        transform.localRotation = rot;
        float sc = scale * (1f + pop);
        transform.localScale = new Vector3(sc, sc, 1f);
    }

    void OnEnable() { if (shadow != null) shadow.SetActive(true); }
    void OnDisable() { if (shadow != null) shadow.SetActive(false); }
    void OnDestroy() { if (shadow != null) Destroy(shadow); }

    void Update()
    {
        float k = Anim.Skip ? 1000f : 16f * Anim.Speed;
        float a = 1f - Mathf.Exp(-k * Time.deltaTime);
        pos = Vector3.Lerp(pos, tPos, a);
        rot = Quaternion.Slerp(rot, tRot, a);
        scale = Mathf.Lerp(scale, tScale, a);
        punch = Vector3.Lerp(punch, Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime));
        pop = Mathf.Lerp(pop, 0f, 1f - Mathf.Exp(-9f * Time.deltaTime));
        float lift = Mathf.Min((pos - tPos).magnitude * 0.15f, 0.6f);     // 이동 중 살짝 떠올랐다 내려앉는 호
        Apply(lift);
        UpdateFront();
        UpdateShadow();
        if (!WantVisible && Arrived) gameObject.SetActive(false);
    }

    // 3D 텍스트는 양면이 보이므로, 앞면이 카메라를 향할 때만 켠다 (뒤집히는 도중에도 자연스럽게 사라짐)
    void UpdateFront()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector3 front = transform.rotation * Vector3.back;
        bool show = Vector3.Dot(front, cam.transform.position - transform.position) > 0f;
        if (show != frontShown) { frontShown = show; textsRoot.SetActive(show); }
    }

    void UpdateShadow()
    {
        float h = Mathf.Max(0f, transform.position.y);
        Vector3 top = transform.rotation * Vector3.up;
        float yaw = Mathf.Atan2(top.x, top.z) * Mathf.Rad2Deg;
        shadow.transform.position = new Vector3(transform.position.x + 0.05f * h, 0.004f, transform.position.z - 0.08f * h);
        shadow.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
        float s = scale * (1f + h * 0.08f);
        shadow.transform.localScale = new Vector3(W * s, H * s, 1f);
    }
}
