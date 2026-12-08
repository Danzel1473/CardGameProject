using System;
using System.Collections;
using System.Collections.Generic;
using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InfoButton
{
    public string Label;
    public Action OnClick;
}

/// <summary>
/// 코드로 만드는 HUD: 메모리/턴 표시, 존별 매수 배지, 패스·스킵·배속, 선택 요청 패널,
/// 카드 정보창(+[메인] 효과 발동 버튼), 연출용 암전/배너/토스트.
/// </summary>
public class GameHud : MonoBehaviour
{
    public GameController game;
    public BoardView board;
    public Camera cam;


    // 아래 [SerializeField] 필드들은 씬에 구워진 HUD(Game_Template/HUD)와 연결된다. 구워진 HUD가 없으면 Create()가 코드로 만든다.
    [SerializeField] TextMeshProUGUI memoryText, turnText, flashText, titleText, bannerText, toastText, infoTitle, infoBody;
    [SerializeField] RawImage infoArt;
    [SerializeField] RectTransform choiceRoot, choiceList, infoRoot, infoButtons;
    [SerializeField] Image dim;
    PendingChoice shown;
    [SerializeField] Canvas canvas;
    Coroutine flashRoutine, bannerRoutine, toastRoutine;
    // 상태 패널: 양쪽의 패 / 덱 / 트래시 / 디지타마 / 시큐리티 매수를 아이콘+숫자로 한 곳에 모은다
    class StatCell { public TextMeshProUGUI Num; public int Side; public Func<SideView, int> Pick; public Color OnColor; public string Last; }
    readonly List<StatCell> statCells = new List<StatCell>();
    [SerializeField] List<RectTransform> blockers = new List<RectTransform>();

    // 필드 줄 페이지 탭 (양쪽 × 디지몬 줄/테이머 줄)
    class TabGroup
    {
        public int Side, Row;
        public List<Button> Buttons = new List<Button>();
        public List<Image> Images = new List<Image>();
        public List<TextMeshProUGUI> Labels = new List<TextMeshProUGUI>();
    }
    readonly List<TabGroup> tabGroups = new List<TabGroup>();
    [SerializeField] RectTransform hudRoot;
    [SerializeField] Button passButton, settingsButton, exitButton, confirmYesButton, confirmNoButton;
    [SerializeField] List<TextMeshProUGUI> statNums = new List<TextMeshProUGUI>();   // 상태 패널 숫자 칸 10개 (앞 5개 = 상대, 뒤 5개 = 나)

    RectTransform settingsRoot;
    bool infoSticky;      // true: 우클릭/길게 누르기로 연 정보창(버튼 있음, 입력 차단) / false: 손패 호버 정보창(읽기 전용)

    /// <summary>고정(클릭으로 연) 정보창이 열려 있는가</summary>
    public bool InfoOpen { get { return infoRoot != null && infoRoot.gameObject.activeSelf && infoSticky; } }
    public bool SettingsOpen { get { return settingsRoot != null && settingsRoot.gameObject.activeSelf; } }

    // ================= 생성 =================
public void Build()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
#if ENABLE_INPUT_SYSTEM
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
#else
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#endif
        }
        if (canvas == null) Create();   // 씬에 구워진 HUD가 없을 때만 코드로 생성
        Bind();
    }

// HUD 오브젝트를 코드로 만든다. 에디터에서 한 번 실행해 씬에 굽는 데도 쓴다. 리스너는 붙이지 않는다(Bind의 몫).
    public void Create()
    {
        var cg = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cg.transform.SetParent(transform, false);
        canvas = cg.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = cg.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)cg.transform;

        // 암전 막 (가장 뒤: 보드만 어두워지고 HUD는 그대로)
        var dg = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dg.transform.SetParent(root, false);
        var drt = (RectTransform)dg.transform;
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
        dim = dg.GetComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0f); dim.raycastTarget = false;

        hudRoot = root;
        BuildStatus(root);
        turnText.name = "TurnText";

        memoryText = Label(root, "메모리 0", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600, 70), 44); memoryText.name = "MemoryText";
        toastText = Label(root, "", new Vector2(0.5f, 1f), new Vector2(0f, -115f), new Vector2(1500, 60), 30); toastText.name = "ToastText";
        toastText.color = new Color(1f, 0.95f, 0.6f);
        toastText.gameObject.SetActive(false);
        flashText = Label(root, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 120), 72); flashText.name = "FlashText";
        flashText.gameObject.SetActive(false);
        bannerText = Label(root, "", new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1600, 160), 96); bannerText.name = "BannerText";
        bannerText.color = new Color(1f, 0.85f, 0.3f);
        bannerText.gameObject.SetActive(false);

        passButton = MakeButton(root, "턴 종료 (패스)", new Vector2(1f, 0.5f), new Vector2(-170f, 70f), new Vector2(300, 90), null); passButton.name = "PassButton";
        settingsButton = MakeButton(root, "설정", new Vector2(1f, 1f), new Vector2(-110f, -50f), new Vector2(180, 70), null); settingsButton.name = "SettingsButton";
        exitButton = MakeButton(root, "나가기", new Vector2(1f, 1f), new Vector2(-110f, -130f), new Vector2(180, 70), null); exitButton.name = "ExitButton";
        blockers.Add((RectTransform)passButton.transform);
        blockers.Add((RectTransform)settingsButton.transform);
        blockers.Add((RectTransform)exitButton.transform);

        BuildChoicePanel(root);
        titleText.name = "ChoiceTitle"; choiceList.name = "ChoiceList";
        BuildInfoPanel(root);
        infoTitle.name = "InfoTitle"; infoBody.name = "InfoBody"; infoButtons.name = "InfoButtons";
        BuildConfirm(root);
        confirmText.name = "ConfirmText"; confirmYesButton.name = "YesButton"; confirmNoButton.name = "NoButton";
    }

    // 구워진 HUD(또는 방금 Create한 HUD)에 런타임 동작을 연결한다: 폰트, 버튼 리스너, 상태 패널 셀, 설정 패널.
    void Bind()
    {
        foreach (var t in hudRoot.GetComponentsInChildren<TextMeshProUGUI>(true)) KoreanFont.Apply(t);   // 구울 때 폰트와 상관없이 런타임 한글 폰트를 적용

        passButton.onClick.RemoveAllListeners();
        passButton.onClick.AddListener(() => { if (game.CanHumanAct) game.SubmitAction(new GameAction(ActionType.Pass)); });
        settingsButton.onClick.RemoveAllListeners();
        settingsButton.onClick.AddListener(() => settingsRoot.gameObject.SetActive(!settingsRoot.gameObject.activeSelf));
        exitButton.onClick.RemoveAllListeners();
        exitButton.onClick.AddListener(() => game.RequestExit());
        confirmYesButton.onClick.RemoveAllListeners();
        confirmYesButton.onClick.AddListener(() => { confirmRoot.gameObject.SetActive(false); var y = confirmYes; confirmYes = null; if (y != null) y(); });
        confirmNoButton.onClick.RemoveAllListeners();
        confirmNoButton.onClick.AddListener(() => { confirmRoot.gameObject.SetActive(false); confirmYes = null; });

        // 상태 패널: 앞 5칸은 상대(1 - Human), 뒤 5칸은 나(Human). 칸 순서 = 패 / 덱 / 트래시 / 디지타마 / 시큐리티
        Func<SideView, int>[] picks = { s => s.Hand.Count, s => s.Deck.Count, s => s.Trash.Count, s => s.EggDeck.Count, s => s.Security.Count };
        Color[] colors = { new Color(0.86f, 0.9f, 0.98f), new Color(0.86f, 0.9f, 0.98f), new Color(0.78f, 0.8f, 0.86f), new Color(0.97f, 0.93f, 0.72f), new Color(1f, 0.45f, 0.4f) };
        statCells.Clear();
        for (int i = 0; i < statNums.Count; i++)
            statCells.Add(new StatCell { Num = statNums[i], Side = i < 5 ? 1 - game.Human : game.Human, Pick = picks[i % 5], OnColor = colors[i % 5] });

        tabGroups.Clear();
        for (int s = 0; s < 2; s++) for (int r = 0; r < 2; r++) tabGroups.Add(new TabGroup { Side = s, Row = r });

        // 설정 패널은 메인 메뉴와 공용이라 굽지 않고 런타임에 만든다 (확인창 바로 아래 순서)
        settingsRoot = SettingsPanel.Create(hudRoot);
        settingsRoot.SetSiblingIndex(confirmRoot.GetSiblingIndex());
        blockers.Add(settingsRoot);
    }


    void BuildChoicePanel(RectTransform root)
    {
        var panel = new GameObject("Choice", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root, false);
        choiceRoot = (RectTransform)panel.transform;
        choiceRoot.anchorMin = choiceRoot.anchorMax = new Vector2(0.5f, 0.5f);
        choiceRoot.sizeDelta = new Vector2(760, 520);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);
        titleText = Label(choiceRoot, "", new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(720, 70), 40);
        choiceList = MakeList(choiceRoot, new Vector2(30, 30), new Vector2(-30, -100));
        choiceRoot.gameObject.SetActive(false);
        blockers.Add(choiceRoot);
    }

    void BuildInfoPanel(RectTransform root)
    {
        var panel = new GameObject("Info", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root, false);
        infoRoot = (RectTransform)panel.transform;
        panel.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.1f, 0.94f);
        infoTitle = Label(infoRoot, "", new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(500, 80), 44);
        infoTitle.color = new Color(1f, 0.9f, 0.5f);
        infoTitle.enableAutoSizing = true; infoTitle.fontSizeMin = 24; infoTitle.fontSizeMax = 44;
        var artGo = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
        artGo.transform.SetParent(infoRoot, false);
        infoArt = artGo.GetComponent<RawImage>(); infoArt.raycastTarget = false;
        var art = infoArt.rectTransform;
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 1f); art.pivot = new Vector2(0.5f, 1f);
        art.anchoredPosition = new Vector2(0f, -104f); art.sizeDelta = new Vector2(372f, 266f);
        infoBody = Label(infoRoot, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 400), 26);
        infoBody.alignment = TextAlignmentOptions.TopLeft;
        infoBody.enableAutoSizing = true; infoBody.fontSizeMin = 16; infoBody.fontSizeMax = 26;
        infoButtons = MakeList(infoRoot, new Vector2(30, 24), new Vector2(-30, 0));
        infoButtons.anchorMin = new Vector2(0f, 0f); infoButtons.anchorMax = new Vector2(1f, 0f);
        infoButtons.pivot = new Vector2(0.5f, 0f);
        infoRoot.gameObject.SetActive(false);
        blockers.Add(infoRoot);
    }

    // 고정 모드(버튼 있음, 크게) / 호버 모드(읽기 전용, 작게). 호버 모드는 상태 패널 아래 왼쪽, 또는 포인터 반대편(오른쪽)에 뜬다.
    void ConfigureInfo(bool sticky, int buttonCount, bool tall = false, bool right = false)
    {
        infoSticky = sticky;
        var body = infoBody.rectTransform;
        body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
        if (sticky)
        {
            infoRoot.anchorMin = infoRoot.anchorMax = new Vector2(0f, 0.5f);
            infoRoot.pivot = new Vector2(0f, 0.5f);
            infoRoot.anchoredPosition = new Vector2(24f, 0f);
            infoRoot.sizeDelta = new Vector2(600, 1000);
            float btnH = buttonCount * 90f;
            infoArt.gameObject.SetActive(true);
            infoButtons.gameObject.SetActive(true);
            infoButtons.anchoredPosition = new Vector2(0f, 24f);
            infoButtons.sizeDelta = new Vector2(-60f, btnH);
            body.offsetMin = new Vector2(30f, btnH + 44f); body.offsetMax = new Vector2(-30f, -388f);   // 제목 + 카드 이미지 아래
        }
        else
        {
            float x = right ? 1f : 0f;
            infoRoot.anchorMin = infoRoot.anchorMax = new Vector2(x, 1f);
            infoRoot.pivot = new Vector2(x, 1f);
            infoRoot.anchoredPosition = right ? new Vector2(-24f, -110f) : new Vector2(24f, -128f);
            infoRoot.sizeDelta = new Vector2(540f, tall ? 600f : 430f);
            infoButtons.gameObject.SetActive(false);
            infoArt.gameObject.SetActive(false);                       // 호버 정보창은 글만 (작게)
            body.offsetMin = new Vector2(24f, 20f); body.offsetMax = new Vector2(-24f, -105f);
        }
    }

    // ---------- 확인창 (예/아니오) ----------
    [SerializeField] RectTransform confirmRoot;
    [SerializeField] TextMeshProUGUI confirmText;
    Action confirmYes;

void BuildConfirm(RectTransform root)
    {
        var panel = new GameObject("Confirm", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root, false);
        confirmRoot = (RectTransform)panel.transform;
        confirmRoot.anchorMin = confirmRoot.anchorMax = new Vector2(0.5f, 0.5f);
        confirmRoot.sizeDelta = new Vector2(820, 380);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.92f);
        confirmText = Label(confirmRoot, "", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(740, 160), 34);
        confirmYesButton = MakeButton(confirmRoot, "예", new Vector2(0.5f, 0f), new Vector2(-170f, 75f), new Vector2(280, 90), null);
        confirmNoButton = MakeButton(confirmRoot, "아니오", new Vector2(0.5f, 0f), new Vector2(170f, 75f), new Vector2(280, 90), null);
        confirmRoot.gameObject.SetActive(false);
        blockers.Add(confirmRoot);
    }

    public void ShowConfirm(string msg, Action yes)
    {
        confirmText.text = msg; confirmYes = yes;
        confirmRoot.gameObject.SetActive(true);
    }

    public bool ConfirmOpen { get { return confirmRoot != null && confirmRoot.gameObject.activeSelf; } }

    // ---------- 상태 패널 ----------
    static Sprite circleSprite;
    static Sprite Circle()
    {
        if (circleSprite != null) return circleSprite;
        const int n = 64;
        var tx = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f - n * 0.5f) / (n * 0.5f), dy = (y + 0.5f - n * 0.5f) / (n * 0.5f);
                float a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * n * 0.5f);
                tx.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tx.Apply();
        circleSprite = Sprite.Create(tx, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }

    static Image Shape(RectTransform parent, Vector2 pos, Vector2 size, Color c, float rot = 0f, Sprite sprite = null)
    {
        var g = new GameObject("shape", typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        var im = g.GetComponent<Image>();
        im.color = c; im.sprite = sprite; im.raycastTarget = false;
        return im;
    }

    // 에셋/폰트 없이 도형으로 그린 아이콘: hand / deck / trash / egg / security
    static void MakeIcon(string kind, RectTransform parent, Vector2 pos, float s, Color c)
    {
        var g = new GameObject("Icon_" + kind, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(s, s);
        Color dark = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.6f, 1f), mid = new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.8f, 1f);
        switch (kind)
        {
            case "hand":      // 부채꼴로 든 카드 3장
                Shape(rt, new Vector2(-0.2f * s, -0.02f * s), new Vector2(0.34f * s, 0.54f * s), dark, 24f);
                Shape(rt, new Vector2(0.2f * s, -0.02f * s), new Vector2(0.34f * s, 0.54f * s), mid, -24f);
                Shape(rt, new Vector2(0f, 0.04f * s), new Vector2(0.34f * s, 0.56f * s), c, 0f);
                break;
            case "deck":      // 비스듬히 쌓인 카드 더미
                Shape(rt, new Vector2(-0.1f * s, -0.07f * s), new Vector2(0.5f * s, 0.62f * s), dark);
                Shape(rt, new Vector2(0f, 0f), new Vector2(0.5f * s, 0.62f * s), mid);
                Shape(rt, new Vector2(0.1f * s, 0.07f * s), new Vector2(0.5f * s, 0.62f * s), c);
                break;
            case "trash":     // 휴지통
                Shape(rt, new Vector2(0f, -0.1f * s), new Vector2(0.46f * s, 0.52f * s), c);
                Shape(rt, new Vector2(0f, 0.2f * s), new Vector2(0.66f * s, 0.1f * s), c);
                Shape(rt, new Vector2(0f, 0.3f * s), new Vector2(0.22f * s, 0.08f * s), c);
                Shape(rt, new Vector2(-0.09f * s, -0.1f * s), new Vector2(0.04f * s, 0.3f * s), new Color(0.08f, 0.1f, 0.18f));
                Shape(rt, new Vector2(0.09f * s, -0.1f * s), new Vector2(0.04f * s, 0.3f * s), new Color(0.08f, 0.1f, 0.18f));
                break;
            case "egg":       // 디지타마
                Shape(rt, Vector2.zero, new Vector2(0.54f * s, 0.7f * s), c, 0f, Circle());
                Shape(rt, new Vector2(-0.1f * s, 0.13f * s), new Vector2(0.14f * s, 0.2f * s), new Color(1f, 1f, 1f, 0.75f), 20f, Circle());
                break;
            default:          // 시큐리티: 방패
                Shape(rt, new Vector2(0f, 0.13f * s), new Vector2(0.62f * s, 0.42f * s), c);
                Shape(rt, new Vector2(0f, -0.11f * s), new Vector2(0.44f * s, 0.44f * s), c, 45f);
                Shape(rt, new Vector2(0f, 0.02f * s), new Vector2(0.26f * s, 0.26f * s), dark, 45f);
                break;
        }
    }

    // 내 패널은 내 덱/트래시/시큐리티가 있는 오른쪽 아래, 상대 패널은 상대 쪽이 있는 왼쪽 위 (보드가 점대칭이라 위치가 서로 대응)
    void BuildStatus(RectTransform root)
    {
        BuildSidePanel(root, 1 - game.Human, false);
        BuildSidePanel(root, game.Human, true);
        turnText = Label(root, "", new Vector2(0.5f, 1f), new Vector2(-470f, -40f), new Vector2(320, 50), 28);
        turnText.alignment = TextAlignmentOptions.Right;
        turnText.color = new Color(1f, 0.9f, 0.5f);
    }

    void BuildSidePanel(RectTransform root, int side, bool mine)
    {
        var go = new GameObject(mine ? "StatusMine" : "StatusEnemy", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        Vector2 corner = mine ? new Vector2(1f, 0f) : new Vector2(0f, 1f);
        rt.anchorMin = rt.anchorMax = corner; rt.pivot = corner;
        rt.anchoredPosition = mine ? new Vector2(-16f, 16f) : new Vector2(16f, -16f);
        rt.sizeDelta = new Vector2(304f, 92f);
        go.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.82f);
        blockers.Add(rt);
        Shape(rt, new Vector2(2.5f, -46f), new Vector2(5f, 92f), mine ? new Color(0.35f, 0.7f, 1f) : new Color(1f, 0.45f, 0.4f));   // 소유자 색 띠
        var strip = (RectTransform)rt.GetChild(rt.childCount - 1);
        strip.anchorMin = strip.anchorMax = new Vector2(0f, 1f);

        const float padL = 12f, cellW = 56f;
        string[] names = { "패", "덱", "트래시", "디지타마", "시큐리티" };
        string[] kinds = { "hand", "deck", "trash", "egg", "security" };
        Color[] colors = { new Color(0.86f, 0.9f, 0.98f), new Color(0.86f, 0.9f, 0.98f), new Color(0.78f, 0.8f, 0.86f), new Color(0.97f, 0.93f, 0.72f), new Color(1f, 0.45f, 0.4f) };
        Func<SideView, int>[] picks = { s => s.Hand.Count, s => s.Deck.Count, s => s.Trash.Count, s => s.EggDeck.Count, s => s.Security.Count };
        for (int i = 0; i < 5; i++)
        {
            float cx = padL + i * cellW + cellW * 0.5f;
            var n = Label(rt, names[i], new Vector2(0f, 1f), new Vector2(cx, -14f), new Vector2(cellW, 22), 13);
            n.color = new Color(0.62f, 0.68f, 0.8f);
            MakeIcon(kinds[i], rt, new Vector2(cx - 14f, -55f), 27f, colors[i]);
            var num = Label(rt, "-", new Vector2(0f, 1f), new Vector2(cx + 14f, -55f), new Vector2(32, 36), i == 4 ? 26 : 23);
            statNums.Add(num);
        }
    }

    void UpdateStatus()
    {
        foreach (var c in statCells)
        {
            var sv = board.Sides[c.Side];
            string s = sv == null ? "-" : c.Pick(sv).ToString();             // 연출 진행에 맞춰 갱신되는 뷰 기준 매수
            if (s == c.Last) continue;
            c.Last = s;
            c.Num.text = s;
            c.Num.color = s == "0" ? new Color(0.5f, 0.54f, 0.62f) : Color.white;
        }
    }

    public static RectTransform MakeList(RectTransform parent, Vector2 offMin, Vector2 offMax)
    {
        var list = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list.transform.SetParent(parent, false);
        var rt = (RectTransform)list.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offMin; rt.offsetMax = offMax;
        var vlg = list.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 14; vlg.childControlHeight = false; vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
        return rt;
    }

    public static TextMeshProUGUI Label(RectTransform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
    {
        var g = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        g.transform.SetParent(parent, false);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = g.GetComponent<TextMeshProUGUI>();
        KoreanFont.Apply(t);
        t.text = text; t.fontSize = fontSize; t.alignment = TextAlignmentOptions.Center; t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    public static Button MakeButton(RectTransform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick)
    {
        var g = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button));
        g.transform.SetParent(parent, false);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        g.GetComponent<Image>().color = new Color(0.2f, 0.25f, 0.4f, 0.95f);
        var lb = Label(rt, text, new Vector2(0.5f, 0.5f), Vector2.zero, size, 30);
        var lrt = lb.rectTransform;                                   // 글자 영역을 버튼 전체로 늘림 (크기 0 방지)
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        var b = g.GetComponent<UnityEngine.UI.Button>();
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    public static void AddListButton(RectTransform list, string text, Action onClick)
    {
        var b = MakeButton(list, text, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 76), onClick);
        var le = b.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 76; le.preferredHeight = 76;
        var tt = b.GetComponentInChildren<TextMeshProUGUI>();          // 긴 효과 문구는 자동으로 글자 크기를 줄인다
        tt.enableAutoSizing = true; tt.fontSizeMin = 18; tt.fontSizeMax = 30;
    }

    // ================= 외부 API =================
    public void SetMemory(int mine) { memoryText.text = mine >= 0 ? "메모리  내 쪽 " + mine : "메모리  상대 쪽 " + (-mine); }
    public void SetTurn(bool mine, int turn) { turnText.text = (mine ? "내 턴 " : "상대 턴 ") + turn; }
    public void SetDim(float alpha) { dim.color = new Color(0f, 0f, 0f, alpha); }

    public void Flash(string msg) { Restart(ref flashRoutine, ShowTimed(flashText, msg, 0.9f)); }
    public void ShowBanner(string msg, float sec) { Restart(ref bannerRoutine, ShowTimed(bannerText, msg, sec)); }
    public void Toast(string msg) { Restart(ref toastRoutine, ShowTimed(toastText, msg, 1.6f)); }

    void Restart(ref Coroutine slot, IEnumerator routine)
    {
        if (slot != null) StopCoroutine(slot);
        slot = StartCoroutine(routine);
    }

    IEnumerator ShowTimed(TextMeshProUGUI t, string msg, float sec)
    {
        t.text = msg; t.gameObject.SetActive(true);
        yield return new WaitForSeconds(sec);
        t.gameObject.SetActive(false);
    }

    /// <summary>화면 좌표가 HUD(패널/버튼) 위인가 → 보드 입력을 막는다</summary>
    public bool BlocksPointer(Vector2 screen)
    {
        foreach (var r in blockers)
            if (!(r == infoRoot && !infoSticky) && r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, screen, null)) return true;
        foreach (var g in tabGroups)
            foreach (var b in g.Buttons)
                if (b.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, screen, null)) return true;
        return false;
    }

    // ---------- 카드 정보창 ----------
    /// <summary>고정 정보창 (우클릭/길게 누르기). buttons: 메인 효과 사용 등, extra: 진화원 정보 같은 추가 본문</summary>
    public void ShowInfo(CardData d, List<InfoButton> buttons, string extra = null)
    {
        int count = (buttons == null ? 0 : buttons.Count) + 1;       // + 닫기
        ConfigureInfo(true, count);
        infoTitle.text = d.Name;
        var tex = CardArt.GetOrPlaceholder(d);
        infoArt.texture = tex; infoArt.uvRect = CardArt.CoverUv(tex, CardView.ArtAspect);
        infoBody.text = CardText.Body(d) + (string.IsNullOrEmpty(extra) ? "" : "\n\n" + extra);
        foreach (Transform c in infoButtons) Destroy(c.gameObject);
        if (buttons != null)
            foreach (var b in buttons) { var act = b.OnClick; AddListButton(infoButtons, b.Label, () => { CloseInfo(); if (act != null) act(); }); }
        AddListButton(infoButtons, "닫기", CloseInfo);
        infoRoot.gameObject.SetActive(true);
    }

    /// <summary>마우스를 올린 카드의 이름/코스트/DP/효과를 표시 (고정 정보창이 열려 있으면 무시).
    /// extra: 진화원 정보, right: 오른쪽에 표시 (포인터가 화면 왼쪽에 있을 때 카드를 가리지 않도록)</summary>
    public void ShowHoverInfo(CardData d, string extra = null, bool right = false)
    {
        if (InfoOpen) return;
        ConfigureInfo(false, 0, !string.IsNullOrEmpty(extra), right);
        infoTitle.text = d.Name;
        infoBody.text = CardText.Body(d) + (string.IsNullOrEmpty(extra) ? "" : "\n\n" + extra);
        infoRoot.gameObject.SetActive(true);
    }

    public void HideHoverInfo()
    {
        if (infoSticky || infoRoot == null) return;
        infoRoot.gameObject.SetActive(false);
    }

    public void CloseInfo()
    {
        infoSticky = false;
        infoRoot.gameObject.SetActive(false);
    }

    // ================= 매 프레임 =================
    void Update()
    {
        UpdateStatus();
        UpdateTabs();
        UpdateChoice();
    }

    // 페이지가 2개 이상인 줄에만 탭을 보인다. 현재 페이지=파랑, 강조 대상(공격/진화 대상)이 있는 페이지=노랑
    void UpdateTabs()
    {
        if (cam == null) return;
        foreach (var g in tabGroups)
        {
            if (board.Sides[g.Side] == null) continue;
            int pages = board.PageCount(g.Side, g.Row);
            bool mine = board.Sides[g.Side].Mine;
            while (g.Buttons.Count < pages) AddTab(g);
            Vector3 sp = cam.WorldToScreenPoint(board.layout.RowTabAnchor(g.Row, mine));
            for (int i = 0; i < g.Buttons.Count; i++)
            {
                bool on = pages > 1 && i < pages && sp.z > 0f;
                g.Buttons[i].gameObject.SetActive(on);
                if (!on) continue;
                float dir = mine ? -1f : 1f;                                  // 내 쪽은 왼쪽으로, 상대 쪽은 오른쪽으로 펼침
                ((RectTransform)g.Buttons[i].transform).position = new Vector3(sp.x + dir * i * 58f, sp.y, 0f);
                bool current = i == board.Page(g.Side, g.Row);
                bool hint = !current && board.PageHasHighlight(g.Side, g.Row, i);
                g.Images[i].color = current ? new Color(0.25f, 0.5f, 0.95f, 0.95f) : (hint ? new Color(0.95f, 0.8f, 0.2f, 0.95f) : new Color(0.2f, 0.22f, 0.3f, 0.85f));
                g.Labels[i].color = hint ? Color.black : Color.white;
            }
        }
    }

    void AddTab(TabGroup g)
    {
        int idx = g.Buttons.Count, side = g.Side, row = g.Row;
        var b = MakeButton(hudRoot, (idx + 1).ToString(), new Vector2(0f, 0f), Vector2.zero, new Vector2(52f, 46f), () => board.SetPage(side, row, idx));
        g.Buttons.Add(b);
        g.Images.Add(b.GetComponent<Image>());
        g.Labels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
    }

    void UpdateChoice()
    {
        var p = game.State == null ? null : game.State.Pending;
        bool show = p != null && game.IsHumanDecision;
        if (!show) { if (shown != null) HideChoice(); return; }
        if (p != shown) ShowChoice(p);
    }

    void ShowChoice(PendingChoice p)
    {
        shown = p;
        foreach (Transform c in choiceList) Destroy(c.gameObject);
        titleText.text = game.TitleOf(p);
        foreach (var a in p.Options)
        {
            var act = a;
            AddListButton(choiceList, game.Describe(a, p), () => game.SubmitAction(act));
        }
        board.SetHighlights(game.HighlightsFor(p));
        choiceRoot.gameObject.SetActive(true);
    }

    void HideChoice()
    {
        shown = null;
        choiceRoot.gameObject.SetActive(false);
        board.SetHighlights(null);
    }
}
