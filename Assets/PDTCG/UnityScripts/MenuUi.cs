using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>메인 메뉴, 덱 선택(대전용), 설정, 확인창. 덱 편집은 DeckBuilderUi.</summary>
public class MenuUi
{
    readonly AppRoot app;
    readonly RectTransform root;
    RectTransform mainScreen, selectScreen, selectList, settings, confirm;
    TextMeshProUGUI confirmText;
    System.Action confirmYes;
    DeckBuilderUi builder;

    public MenuUi(AppRoot app, RectTransform root)
    {
        this.app = app; this.root = root;
        BuildMain();
        BuildSelect();
        builder = new DeckBuilderUi(app, this, root);
        settings = SettingsPanel.Create(root);
        BuildConfirm();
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

    // ---------------- 메인 ----------------
    void BuildMain()
    {
        mainScreen = UiKit.Panel(root, "Main", new Color(0.05f, 0.07f, 0.12f, 1f));
        UiKit.Stretch(mainScreen);
        var title = UiKit.Text(mainScreen, "DIGI  TCG", 120, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.35f));
        UiKit.Place(title.rectTransform, 0, 130, 1920, 160);
        var sub = UiKit.Text(mainScreen, "룰 엔진 + 2.5D 대전 + 덱 빌딩  (포트폴리오 프로토타입)", 32, TextAlignmentOptions.Center, new Color(0.65f, 0.72f, 0.85f));
        UiKit.Place(sub.rectTransform, 0, 290, 1920, 50);

        float x = 710, w = 500, h = 92, y = 400, gap = 22;
        UiKit.Button(mainScreen, "대전 시작", x, y, w, h, ShowSelect, 36);
        UiKit.Button(mainScreen, "덱 편집", x, y + (h + gap), w, h, () => { mainScreen.gameObject.SetActive(false); builder.Open(); }, 36);
        var gacha = UiKit.Button(mainScreen, "카드 뽑기  (준비 중)", x, y + 2 * (h + gap), w, h, null, 36);
        gacha.interactable = false; UiKit.Tint(gacha, new Color(0.2f, 0.2f, 0.25f, 0.8f));
        UiKit.Button(mainScreen, "설정", x, y + 3 * (h + gap), w, h, () => settings.gameObject.SetActive(true), 36);
        UiKit.Button(mainScreen, "종료", x, y + 4 * (h + gap), w, h, Application.Quit, 36);

        // 개발용 안내: 카드 이미지/데이터 위치와 JSON 내보내기
        var gray = new Color(0.6f, 0.66f, 0.78f);
        var l1 = UiKit.Text(mainScreen, "카드 이미지: Assets/Resources/CardArt/<카드번호>.png  또는  " + CardArt.ExternalFolder, 20, TextAlignmentOptions.Left, gray);
        UiKit.Place(l1.rectTransform, 24, 944, 1870, 30);
        var l2 = UiKit.Text(mainScreen, "카드 데이터: Assets/Resources/CardData/cards.json  또는  " + CardCatalogIO.ExternalPath, 20, TextAlignmentOptions.Left, gray);
        UiKit.Place(l2.rectTransform, 24, 976, 1870, 30);
        var exportResult = UiKit.Text(mainScreen, "", 20, TextAlignmentOptions.Left, new Color(0.55f, 0.9f, 0.6f));
        UiKit.Place(exportResult.rectTransform, 560, 1022, 1340, 30);
        UiKit.Button(mainScreen, "카드 데이터 JSON 내보내기 (템플릿)", 24, 1012, 520, 52, () => exportResult.text = "저장됨: " + CardCatalogIO.ExportSample(), 24);
    }

    // ---------------- 대전용 덱 선택 ----------------
    void BuildSelect()
    {
        selectScreen = UiKit.Panel(root, "Select", new Color(0.05f, 0.07f, 0.12f, 1f));
        UiKit.Stretch(selectScreen);
        var title = UiKit.Text(selectScreen, "대전할 덱을 선택하세요", 56, TextAlignmentOptions.Center, Color.white);
        UiKit.Place(title.rectTransform, 0, 50, 1920, 80);
        var hint = UiKit.Text(selectScreen, "상대는 AI입니다. 구축 규칙을 만족한 덱만 선택할 수 있습니다.", 28, TextAlignmentOptions.Center, new Color(0.65f, 0.72f, 0.85f));
        UiKit.Place(hint.rectTransform, 0, 130, 1920, 44);
        UiKit.MakeScroll(selectScreen, 460, 200, 1000, 700, out selectList);
        UiKit.Button(selectScreen, "메인으로", 760, 930, 400, 84, ShowMain, 32);
    }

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

    // ---------------- 확인창 (예/아니오) ----------------
    void BuildConfirm()
    {
        confirm = UiKit.Panel(root, "Confirm", new Color(0f, 0f, 0f, 0.93f));
        confirm.anchorMin = confirm.anchorMax = new Vector2(0.5f, 0.5f);
        confirm.sizeDelta = new Vector2(860, 380);
        confirmText = GameHud.Label(confirm, "", new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(780, 160), 34);
        GameHud.MakeButton(confirm, "예", new Vector2(0.5f, 0f), new Vector2(-170f, 75f), new Vector2(280, 90), () => { confirm.gameObject.SetActive(false); var y = confirmYes; confirmYes = null; if (y != null) y(); });
        GameHud.MakeButton(confirm, "아니오", new Vector2(0.5f, 0f), new Vector2(170f, 75f), new Vector2(280, 90), () => { confirm.gameObject.SetActive(false); confirmYes = null; });
    }

    public void ShowConfirm(string msg, System.Action yes)
    {
        confirmText.text = msg; confirmYes = yes;
        confirm.SetAsLastSibling();
        confirm.gameObject.SetActive(true);
    }
}
