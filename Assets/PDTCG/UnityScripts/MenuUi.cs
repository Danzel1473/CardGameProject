using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 메인 메뉴, 덱 선택(대전용), 설정, 확인창. 덱 편집은 DeckBuilderUi.
/// 메인/덱 선택/확인창은 씬(MenuCanvas)에 구워 둘 수 있다. 구워진 오브젝트는 이름으로 찾아 리스너만 연결하고,
/// 없으면 Create*가 코드로 만든다. 설정 패널과 덱 편집 화면은 런타임에 만든다.
/// </summary>
public class MenuUi
{
    readonly AppRoot app;
    readonly RectTransform root;
    RectTransform mainScreen, selectScreen, selectList, settings, confirm;
    TextMeshProUGUI confirmText;
    System.Action confirmYes;
    DeckBuilderUi builder;

    static readonly Color Bg = new Color(0.05f, 0.07f, 0.12f, 1f);

    public MenuUi(AppRoot app, RectTransform root)
    {
        this.app = app; this.root = root;

        mainScreen = root.Find("Main") as RectTransform;
        if (mainScreen == null) mainScreen = CreateMain(root);
        selectScreen = root.Find("Select") as RectTransform;
        if (selectScreen == null) selectScreen = CreateSelect(root);
        confirm = root.Find("Confirm") as RectTransform;
        if (confirm == null) confirm = CreateConfirm(root);

        // 구워진 텍스트에도 런타임 한글 폰트를 적용
        foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>(true)) KoreanFont.Apply(t);

        BindMain();
        BindSelect();
        builder = new DeckBuilderUi(app, this, root);
        settings = SettingsPanel.Create(root);
        BindConfirm();
        HideAll();
    }

    public void HideAll()
    {
        mainScreen.gameObject.SetActive(false);
        selectScreen.gameObject.SetActive(false);
        builder.Hide();
        settings.gameObject.SetActive(false);
        confirm.gameObject.SetActive(false);
    }

    public void ShowMain() { HideAll(); mainScreen.gameObject.SetActive(true); }

    // ---------------- 에디터에서 호출: 정적 화면을 만들어 씬에 굽는다 ----------------
    public static void Bake(RectTransform root)
    {
        CreateMain(root);
        CreateSelect(root).gameObject.SetActive(false);
        CreateConfirm(root).gameObject.SetActive(false);
    }

    // ---------------- 생성 (리스너 없음) ----------------
    public static RectTransform CreateMain(RectTransform root)
    {
        var main = UiKit.Panel(root, "Main", Bg);
        UiKit.Stretch(main);
        var title = UiKit.Text(main, "DIGI  TCG", 120, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.35f));
        title.name = "Title";
        UiKit.Place(title.rectTransform, 0, 130, 1920, 160);
        var sub = UiKit.Text(main, "룰 엔진 + 2.5D 대전 + 덱 빌딩  (포트폴리오 프로토타입)", 32, TextAlignmentOptions.Center, new Color(0.65f, 0.72f, 0.85f));
        sub.name = "Subtitle";
        UiKit.Place(sub.rectTransform, 0, 290, 1920, 50);

        float x = 710, w = 500, h = 92, y = 400, gap = 22;
        UiKit.Button(main, "대전 시작", x, y, w, h, null, 36).name = "StartButton";
        UiKit.Button(main, "덱 편집", x, y + (h + gap), w, h, null, 36).name = "DeckEditButton";
        var gacha = UiKit.Button(main, "카드 뽑기  (준비 중)", x, y + 2 * (h + gap), w, h, null, 36);
        gacha.name = "GachaButton";
        gacha.interactable = false; UiKit.Tint(gacha, new Color(0.2f, 0.2f, 0.25f, 0.8f));
        UiKit.Button(main, "설정", x, y + 3 * (h + gap), w, h, null, 36).name = "SettingsButton";
        UiKit.Button(main, "종료", x, y + 4 * (h + gap), w, h, null, 36).name = "QuitButton";

        // 개발용 안내: 카드 이미지/데이터 위치(경로 문자열은 Bind에서 채운다)와 JSON 내보내기
        var gray = new Color(0.6f, 0.66f, 0.78f);
        var l1 = UiKit.Text(main, "", 20, TextAlignmentOptions.Left, gray); l1.name = "DevInfo_CardArt";
        UiKit.Place(l1.rectTransform, 24, 944, 1870, 30);
        var l2 = UiKit.Text(main, "", 20, TextAlignmentOptions.Left, gray); l2.name = "DevInfo_CardData";
        UiKit.Place(l2.rectTransform, 24, 976, 1870, 30);
        var exportResult = UiKit.Text(main, "", 20, TextAlignmentOptions.Left, new Color(0.55f, 0.9f, 0.6f)); exportResult.name = "ExportResult";
        UiKit.Place(exportResult.rectTransform, 560, 1022, 1340, 30);
        UiKit.Button(main, "카드 데이터 JSON 내보내기 (템플릿)", 24, 1012, 520, 52, null, 24).name = "ExportButton";
        return main;
    }

    public static RectTransform CreateSelect(RectTransform root)
    {
        var sel = UiKit.Panel(root, "Select", Bg);
        UiKit.Stretch(sel);
        var title = UiKit.Text(sel, "대전할 덱을 선택하세요", 56, TextAlignmentOptions.Center, Color.white); title.name = "Title";
        UiKit.Place(title.rectTransform, 0, 50, 1920, 80);
        var hint = UiKit.Text(sel, "상대는 AI입니다. 구축 규칙을 만족한 덱만 선택할 수 있습니다.", 28, TextAlignmentOptions.Center, new Color(0.65f, 0.72f, 0.85f)); hint.name = "Hint";
        UiKit.Place(hint.rectTransform, 0, 130, 1920, 44);
        RectTransform list;
        UiKit.MakeScroll(sel, 460, 200, 1000, 700, out list);
        UiKit.Button(sel, "메인으로", 760, 930, 400, 84, null, 32).name = "BackButton";
        return sel;
    }

    public static RectTransform CreateConfirm(RectTransform root)
    {
        var c = UiKit.Panel(root, "Confirm", new Color(0f, 0f, 0f, 0.93f));
        c.anchorMin = c.anchorMax = new Vector2(0.5f, 0.5f);
        c.sizeDelta = new Vector2(860, 380);
        var txt = GameHud.Label(c, "", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(780, 160), 34); txt.name = "ConfirmText";
        GameHud.MakeButton(c, "예", new Vector2(0.5f, 0f), new Vector2(-170f, 75f), new Vector2(280, 90), null).name = "YesButton";
        GameHud.MakeButton(c, "아니오", new Vector2(0.5f, 0f), new Vector2(170f, 75f), new Vector2(280, 90), null).name = "NoButton";
        return c;
    }

    // ---------------- 연결 (런타임 동작) ----------------
    static void Click(Transform parent, string path, System.Action a)
    {
        var t = parent.Find(path);
        if (t == null) { Debug.LogWarning("MenuUi: 버튼을 찾지 못함 - " + parent.name + "/" + path); return; }
        var b = t.GetComponent<Button>();
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => a());
    }

    static void SetText(Transform parent, string path, string text)
    {
        var t = parent.Find(path);
        if (t == null) return;
        t.GetComponent<TextMeshProUGUI>().text = text;
    }

    void BindMain()
    {
        Click(mainScreen, "StartButton", ShowSelect);
        Click(mainScreen, "DeckEditButton", () => { mainScreen.gameObject.SetActive(false); builder.Open(); });
        Click(mainScreen, "SettingsButton", () => settings.gameObject.SetActive(true));
        Click(mainScreen, "QuitButton", Application.Quit);
        SetText(mainScreen, "DevInfo_CardArt", "카드 이미지: Assets/Resources/CardArt/<카드번호>.png  또는  " + CardArt.ExternalFolder);
        SetText(mainScreen, "DevInfo_CardData", "카드 데이터: Assets/Resources/CardData/cards.json  또는  " + CardCatalogIO.ExternalPath);
        var exportResult = mainScreen.Find("ExportResult").GetComponent<TextMeshProUGUI>();
        exportResult.text = "";
        Click(mainScreen, "ExportButton", () => exportResult.text = "저장됨: " + CardCatalogIO.ExportSample());
    }

    void BindSelect()
    {
        selectList = (RectTransform)selectScreen.Find("Scroll/Viewport/Content");
        Click(selectScreen, "BackButton", ShowMain);
    }

    void BindConfirm()
    {
        confirmText = confirm.Find("ConfirmText").GetComponent<TextMeshProUGUI>();
        Click(confirm, "YesButton", () => { confirm.gameObject.SetActive(false); var y = confirmYes; confirmYes = null; if (y != null) y(); });
        Click(confirm, "NoButton", () => { confirm.gameObject.SetActive(false); confirmYes = null; });
    }

    // ---------------- 대전용 덱 선택 (목록은 런타임에 채운다) ----------------
    void ShowSelect()
    {
        HideAll();
        selectScreen.gameObject.SetActive(true);
        UiKit.Clear(selectList);
        foreach (var d in PlayerProfile.Decks)
        {
            var deck = d;
            var errors = deck.Validate();
            var row = UiKit.Row(selectList, 110, new Color(1f, 1f, 1f, 0.05f));
            string status = errors.Count == 0 ? "사용 가능" : "사용 불가: " + errors[0];
            var b = UiKit.Button(row, deck.Name + "\n<size=60%>덱 " + deck.DeckCount + "장 · 디지타마 " + deck.EggCount + "장 · " + status + "</size>", 8, 8, 960, 94,
                errors.Count == 0 ? (System.Action)(() => app.StartBattle(deck)) : null, 36);
            if (errors.Count > 0) { b.interactable = false; UiKit.Tint(b, new Color(0.25f, 0.2f, 0.2f, 0.9f)); }
        }
    }

    // ---------------- 확인창 ----------------
    public void ShowConfirm(string msg, System.Action yes)
    {
        confirmText.text = msg; confirmYes = yes;
        confirm.SetAsLastSibling();
        confirm.gameObject.SetActive(true);
    }
}
