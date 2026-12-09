using System.Collections;
using System.Collections.Generic;
using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 덱 빌더. 왼쪽: 카드 목록(타입/색 필터, +/-로 추가·제거) / 가운데: 선택한 카드 정보 / 오른쪽: 내 덱(이름 변경, 장수, 구축 규칙 검사).
/// 변경은 즉시 저장된다 (PlayerProfile). 카드 보유 장수 제한은 PlayerProfile.Owned()로 걸린다 (뽑기 연동 지점).
///
/// 화면 틀은 씬(MenuCanvas/DeckBuilder)에 구워 둘 수 있다. 구워진 오브젝트는 이름으로 찾아 리스너만 연결하므로
/// 위치, 크기, 색은 에디터에서 자유롭게 고쳐도 되지만 **오브젝트 이름은 바꾸면 안 된다**. 구워진 화면이 없으면 Create()가 코드로 만든다.
/// 카드 목록과 내 덱 목록은 VirtualList로 화면에 보이는 행만 만들어 재사용한다 (행 모양: CatalogRow / DeckRow 프리팹).
/// </summary>
public class DeckBuilderUi
{
    readonly AppRoot app;
    readonly MenuUi menu;
    readonly RectTransform screen;
    VirtualList<CardRowView> catalogList, deckList;
    readonly List<CardData> catalogItems = new List<CardData>(), deckItems = new List<CardData>();
    TextMeshProUGUI infoTitle, infoBody, deckLabel, countsText, errorText, noticeText;
    TMP_InputField nameInput;
    RawImage infoArt;
    readonly List<Button> typeButtons = new List<Button>(), colorButtons = new List<Button>();

    static readonly string[] typeNames = { "전체", "디지몬", "테이머", "옵션", "디지타마" };
    static readonly string[] colorNames = { "전체", "빨강", "파랑" };
    int typeFilter, colorFilter, index;
    CardData selected;
    Coroutine noticeRoutine, searchRoutine;

    // 검색/레벨 필터 (구워진 화면에 해당 컨트롤이 없으면 null이고, 필터 값은 기본값(전체/빈 검색어)으로 남는다)
    TMP_Dropdown levelDropdown;
    TMP_InputField searchInput;
    TextMeshProUGUI resultCount;
    int levelFilter;                                   // 0 = 전체
    string query = "";
    readonly List<int> levelValues = new List<int>();  // 드롭다운 항목 번호 -> 레벨 (0 = 전체)
    static readonly Dictionary<string, string> searchCache = new Dictionary<string, string>();
    const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    static readonly Color Normal = new Color(0.2f, 0.25f, 0.4f, 0.95f), Active = new Color(0.25f, 0.5f, 0.95f, 0.95f);
    static readonly Color Bg = new Color(0.05f, 0.07f, 0.12f, 1f);

    DeckList Cur { get { return PlayerProfile.Decks[index]; } }

    public DeckBuilderUi(AppRoot app, MenuUi menu, RectTransform root)
    {
        this.app = app; this.menu = menu;
        screen = root.Find("DeckBuilder") as RectTransform;
        if (screen == null) screen = Create(root);   // 구워진 화면이 없을 때만 코드로 생성
        Bind();
        screen.gameObject.SetActive(false);
    }

    public void Hide() { screen.gameObject.SetActive(false); }

    public void Open()
    {
        index = Mathf.Clamp(PlayerProfile.Selected, 0, PlayerProfile.Decks.Count - 1);
        screen.gameObject.SetActive(true);
        searchCache.Clear();
        RebuildLevelOptions();
        RebuildCatalogItems();
        catalogList.ScrollToTop();
        Refresh();
    }

    void Close()
    {
        PlayerProfile.Selected = index;
        PlayerProfile.Save();
        Hide();
        menu.ShowMain();
    }

    // ================= 생성 (리스너 없음) =================
    /// <summary>에디터에서 호출: 덱 편집 화면을 만들어 씬에 굽는다 (비활성 상태로).</summary>
    public static RectTransform Bake(RectTransform root)
    {
        var s = Create(root);
        s.gameObject.SetActive(false);
        return s;
    }

    public static RectTransform Create(RectTransform root)
    {
        var screen = UiKit.Panel(root, "DeckBuilder", Bg);
        UiKit.Stretch(screen);

        var title = UiKit.Text(screen, "덱 편집", 48, TextAlignmentOptions.Left, Color.white); title.name = "Title";
        UiKit.Place(title.rectTransform, 24, 18, 500, 64);
        UiKit.Button(screen, "메인으로", 1696, 18, 200, 64, null, 28).name = "CloseButton";

        // ---- 왼쪽: 카드 목록 ----
        for (int i = 0; i < typeNames.Length; i++)
            UiKit.Button(screen, typeNames[i], 24 + i * 190, 100, 182, 52, null, 26).name = "TypeButton_" + i;
        for (int i = 0; i < colorNames.Length; i++)
            UiKit.Button(screen, colorNames[i] == "전체" ? "모든 색" : colorNames[i], 24 + i * 190, 162, 182, 52, null, 26).name = "ColorButton_" + i;
        RectTransform catalogContent;
        UiKit.MakeScroll(screen, 24, 226, 956, 830, out catalogContent, false).name = "CatalogScroll";
        AddSearchBar(screen);   // 레벨 드롭다운, 검색창, 결과 장수, 초기화 버튼 (CatalogScroll 위치도 아래로 조정)

        // ---- 가운데: 카드 정보 ----
        var info = UiKit.Panel(screen, "InfoPanel", new Color(0f, 0f, 0f, 0.35f));
        UiKit.Place(info, 1000, 100, 400, 956);
        var infoTitle = UiKit.Text(info, "카드 이름  (카드번호)", 40, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.5f)); infoTitle.name = "InfoTitle";
        UiKit.Place(infoTitle.rectTransform, 10, 14, 380, 64);
        infoTitle.enableAutoSizing = true; infoTitle.fontSizeMin = 22; infoTitle.fontSizeMax = 40;
        var artGo = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
        artGo.transform.SetParent(info, false);
        var art = artGo.GetComponent<RawImage>(); art.raycastTarget = false; art.color = new Color(0.5f, 0.5f, 0.5f);
        UiKit.Place(art.rectTransform, 16, 84, 368, 263);
        var infoBody = UiKit.Text(info, "카드를 선택하면 정보가 표시됩니다.", 26, TextAlignmentOptions.TopLeft, Color.white); infoBody.name = "InfoBody";
        UiKit.Place(infoBody.rectTransform, 16, 360, 368, 580);
        infoBody.enableAutoSizing = true; infoBody.fontSizeMin = 16; infoBody.fontSizeMax = 26;

        // ---- 오른쪽: 내 덱 ----
        float rx = 1420, rw = 476;
        UiKit.Button(screen, "<", rx, 100, 70, 56, null, 30).name = "PrevDeckButton";
        var deckLabel = UiKit.Text(screen, "덱 1 / 1", 28, TextAlignmentOptions.Center, Color.white); deckLabel.name = "DeckLabel";
        UiKit.Place(deckLabel.rectTransform, rx + 76, 100, rw - 152, 56);
        UiKit.Button(screen, ">", rx + rw - 70, 100, 70, 56, null, 30).name = "NextDeckButton";
        CreateInput(screen, "NameInput", "덱 이름", rx, 164, rw, 56);
        var counts = UiKit.Text(screen, "덱 0 / 50     디지타마 0 / 5", 28, TextAlignmentOptions.Left, Color.white); counts.name = "CountsText";
        UiKit.Place(counts.rectTransform, rx, 230, rw, 40);
        var notice = UiKit.Text(screen, "", 24, TextAlignmentOptions.Left, new Color(1f, 0.85f, 0.4f)); notice.name = "NoticeText";
        UiKit.Place(notice.rectTransform, rx, 272, rw, 34);
        var err = UiKit.Text(screen, "구축 규칙을 만족합니다. 대전에 사용할 수 있습니다.", 22, TextAlignmentOptions.TopLeft, new Color(0.55f, 0.9f, 0.6f)); err.name = "ErrorText";
        UiKit.Place(err.rectTransform, rx, 308, rw, 96);
        err.enableAutoSizing = true; err.fontSizeMin = 14; err.fontSizeMax = 22;
        RectTransform deckContent;
        UiKit.MakeScroll(screen, rx, 410, rw, 470, out deckContent, false).name = "DeckScroll";
        UiKit.Button(screen, "새 덱", rx, 896, 150, 60, null, 26).name = "NewDeckButton";
        UiKit.Button(screen, "복제", rx + 163, 896, 150, 60, null, 26).name = "DuplicateButton";
        UiKit.Button(screen, "삭제", rx + 326, 896, 150, 60, null, 26).name = "DeleteButton";
        var hint = UiKit.Text(screen, "변경 내용은 자동으로 저장됩니다.", 22, TextAlignmentOptions.Left, new Color(0.62f, 0.68f, 0.8f)); hint.name = "Hint";
        UiKit.Place(hint.rectTransform, rx, 970, rw, 34);
        return screen;
    }

static void CreateInput(RectTransform screen, string name, string placeholder, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        go.transform.SetParent(screen, false);
        UiKit.Place((RectTransform)go.transform, x, y, w, h);
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

        var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(go.transform, false);
        UiKit.Stretch((RectTransform)area.transform, 12, 6, 12, 6);

        var txt = GameHud.Label((RectTransform)area.transform, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), 28);
        txt.name = "Text";
        UiKit.Stretch(txt.rectTransform); txt.alignment = TextAlignmentOptions.Left;
        var ph = GameHud.Label((RectTransform)area.transform, placeholder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), 28);
        ph.name = "Placeholder";
        UiKit.Stretch(ph.rectTransform); ph.alignment = TextAlignmentOptions.Left; ph.color = new Color(1f, 1f, 1f, 0.35f);

        var input = go.GetComponent<TMP_InputField>();
        input.textViewport = (RectTransform)area.transform;
        input.textComponent = txt;
        input.placeholder = ph;
        var f = KoreanFont.Get();
        if (f != null) input.fontAsset = f;
        input.characterLimit = 24;
    }

    /// <summary>검색/필터 컨트롤을 추가한다. 이미 있는 것은 건드리지 않고, CatalogScroll만 아래로 내린다. (이미 구워진 화면에 에디터에서 호출해도 안전)</summary>
    public static void AddSearchBar(RectTransform screen)
    {
        var scroll = screen.Find("CatalogScroll") as RectTransform;
        if (scroll != null) UiKit.Place(scroll, 24, 288, 956, 768);

        if (screen.Find("LevelDropdown") == null) CreateDropdown(screen, "LevelDropdown", 600, 162, 200, 52);
        if (screen.Find("ResultCount") == null)
        {
            var rc = UiKit.Text(screen, "29장", 26, TextAlignmentOptions.Right, new Color(0.65f, 0.72f, 0.85f)); rc.name = "ResultCount";
            UiKit.Place(rc.rectTransform, 810, 162, 170, 52);
        }
        if (screen.Find("SearchInput") == null)
        {
            CreateInput(screen, "SearchInput", "카드 이름 · 번호 · 효과로 검색  (초성 가능)", 24, 226, 760, 52);
            screen.Find("SearchInput").GetComponent<TMP_InputField>().characterLimit = 40;
        }
        if (screen.Find("SearchClearButton") == null) UiKit.Button(screen, "×", 790, 226, 60, 52, null, 32).name = "SearchClearButton";
        if (screen.Find("FilterResetButton") == null) UiKit.Button(screen, "초기화", 856, 226, 124, 52, null, 24).name = "FilterResetButton";
    }

    static void CreateDropdown(RectTransform screen, string name, float x, float y, float w, float h)
    {
        var go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());   // 스프라이트 없이 단색으로 그린다 (다른 UI와 같은 평면 스타일)
        go.name = name;
        go.transform.SetParent(screen, false);
        UiKit.Place((RectTransform)go.transform, x, y, w, h);
        var dd = go.GetComponent<TMP_Dropdown>();
        var panel = new Color(0.2f, 0.25f, 0.4f, 0.95f);
        go.GetComponent<Image>().color = panel;

        dd.captionText.color = Color.white; dd.captionText.fontSize = 24; dd.captionText.alignment = TextAlignmentOptions.Left;

        var arrow = go.transform.Find("Arrow") as RectTransform;   // 스프라이트가 없어서 작은 마름모로 표시
        if (arrow != null)
        {
            arrow.sizeDelta = new Vector2(12f, 12f);
            arrow.anchoredPosition = new Vector2(-20f, 0f);
            arrow.localRotation = Quaternion.Euler(0f, 0f, 45f);
            arrow.GetComponent<Image>().color = new Color(0.85f, 0.9f, 1f);
        }

        var tpl = dd.template;
        tpl.GetComponent<Image>().color = new Color(0.1f, 0.12f, 0.2f, 0.98f);
        tpl.sizeDelta = new Vector2(0f, 308f);   // 한 번에 7개쯤 보인다
        var item = dd.itemText.transform.parent as RectTransform;
        item.sizeDelta = new Vector2(0f, 44f);
        ((RectTransform)item.parent).sizeDelta = new Vector2(0f, 52f);
        dd.itemText.color = Color.white; dd.itemText.fontSize = 24;
        var itemBg = item.Find("Item Background");
        if (itemBg != null) itemBg.GetComponent<Image>().color = panel;
        var chk = item.Find("Item Checkmark");
        if (chk != null) chk.GetComponent<Image>().color = new Color(1f, 0.9f, 0.4f);
        var sb = tpl.GetComponentInChildren<Scrollbar>(true);
        if (sb != null)
        {
            var sbImg = sb.GetComponent<Image>(); if (sbImg != null) sbImg.color = new Color(0f, 0f, 0f, 0.3f);
            if (sb.handleRect != null) sb.handleRect.GetComponent<Image>().color = new Color(0.5f, 0.6f, 0.9f);
        }

        dd.ClearOptions();
        dd.options.Add(new TMP_Dropdown.OptionData("레벨 전체"));
        dd.SetValueWithoutNotify(0);
        dd.RefreshShownValue();
        foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true)) KoreanFont.Apply(t);
    }

    // ================= 연결 (런타임 동작) =================
    Transform Find(string path)
    {
        var t = screen.Find(path);
        if (t == null) throw new System.Exception("DeckBuilderUi: 'DeckBuilder/" + path + "' 오브젝트를 찾지 못했습니다. 구워진 화면의 오브젝트 이름을 바꾸지 마세요.");
        return t;
    }

    Button Btn(string path) { return Find(path).GetComponent<Button>(); }
    TextMeshProUGUI Txt(string path) { return Find(path).GetComponent<TextMeshProUGUI>(); }

    void Click(string path, System.Action a)
    {
        var b = Btn(path);
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => a());
    }

    void Bind()
    {
        Click("CloseButton", Close);
        BindSearch();

        typeButtons.Clear(); colorButtons.Clear();
        for (int i = 0; i < typeNames.Length; i++)
        {
            int ti = i;
            Click("TypeButton_" + i, () => { typeFilter = ti; OnFilterChanged(); });
            typeButtons.Add(Btn("TypeButton_" + i));
        }
        for (int i = 0; i < colorNames.Length; i++)
        {
            int ci = i;
            Click("ColorButton_" + i, () => { colorFilter = ci; OnFilterChanged(); });
            colorButtons.Add(Btn("ColorButton_" + i));
        }
        catalogList = new VirtualList<CardRowView>(Find("CatalogScroll").GetComponent<ScrollRect>(), p => NewRow(p, true), BindCatalogRow, 56f, 6f, 8f);

        infoTitle = Txt("InfoPanel/InfoTitle");
        infoArt = Find("InfoPanel/Art").GetComponent<RawImage>();
        infoBody = Txt("InfoPanel/InfoBody");

        Click("PrevDeckButton", () => SwitchDeck(-1));
        Click("NextDeckButton", () => SwitchDeck(1));
        deckLabel = Txt("DeckLabel");
        countsText = Txt("CountsText");
        noticeText = Txt("NoticeText");
        errorText = Txt("ErrorText");
        deckList = new VirtualList<CardRowView>(Find("DeckScroll").GetComponent<ScrollRect>(), p => NewRow(p, false), BindDeckRow, 48f, 6f, 8f);
        Click("NewDeckButton", NewDeck);
        Click("DuplicateButton", DuplicateDeck);
        Click("DeleteButton", DeleteDeck);

        nameInput = Find("NameInput").GetComponent<TMP_InputField>();
        var f = KoreanFont.Get();
        if (f != null) nameInput.fontAsset = f;   // 구울 때 폰트와 상관없이 런타임 한글 폰트를 적용
        nameInput.onEndEdit.RemoveAllListeners();
        nameInput.onEndEdit.AddListener(s => { if (s.Trim().Length > 0) { Cur.Name = s.Trim(); PlayerProfile.Save(); } Refresh(); });
    }

// 검색창, 레벨 드롭다운, 결과 장수, 초기화 버튼 연결. 구워진 화면에 없으면 건너뛴다.
    void BindSearch()
    {
        var ld = screen.Find("LevelDropdown");
        if (ld != null)
        {
            levelDropdown = ld.GetComponent<TMP_Dropdown>();
            levelDropdown.onValueChanged.RemoveAllListeners();
            levelDropdown.onValueChanged.AddListener(i => { levelFilter = i >= 0 && i < levelValues.Count ? levelValues[i] : 0; OnFilterChanged(); });
        }
        var rc = screen.Find("ResultCount");
        if (rc != null) resultCount = rc.GetComponent<TextMeshProUGUI>();
        var si = screen.Find("SearchInput");
        if (si != null)
        {
            searchInput = si.GetComponent<TMP_InputField>();
            var f = KoreanFont.Get();
            if (f != null) searchInput.fontAsset = f;
            searchInput.characterLimit = 40;
            searchInput.onValueChanged.RemoveAllListeners();
            searchInput.onValueChanged.AddListener(OnSearchChanged);
        }
        if (screen.Find("SearchClearButton") != null) Click("SearchClearButton", ClearSearch);
        if (screen.Find("FilterResetButton") != null) Click("FilterResetButton", ResetFilters);
        foreach (var t in screen.GetComponentsInChildren<TextMeshProUGUI>(true)) KoreanFont.Apply(t);   // 드롭다운 템플릿 포함, 런타임 한글 폰트 적용
    }

    // ================= 검색 / 레벨 필터 =================
    // 레벨 드롭다운 항목은 카드 DB에 실제로 있는 레벨로 만든다 (카드가 늘어도 코드 수정 불필요)
    void RebuildLevelOptions()
    {
        if (levelDropdown == null) return;
        var levels = new SortedSet<int>();
        foreach (var c in CardDatabase.All) if (c.Level > 0) levels.Add(c.Level);
        levelValues.Clear(); levelValues.Add(0);
        var names = new List<string> { "레벨 전체" };
        foreach (var l in levels) { levelValues.Add(l); names.Add("Lv." + l); }
        levelDropdown.ClearOptions();
        levelDropdown.AddOptions(names);
        int idx = levelValues.IndexOf(levelFilter);
        if (idx < 0) { idx = 0; levelFilter = 0; }
        levelDropdown.SetValueWithoutNotify(idx);
        levelDropdown.RefreshShownValue();
    }

    // 타이핑 중에는 0.15초 뒤에 한 번만 목록을 다시 계산한다 (카드가 많을 때 글자마다 필터링하지 않도록)
    void OnSearchChanged(string s)
    {
        query = s ?? "";
        if (searchRoutine != null) app.StopCoroutine(searchRoutine);
        searchRoutine = app.StartCoroutine(ApplySearchDelayed());
    }

    IEnumerator ApplySearchDelayed()
    {
        yield return new WaitForSecondsRealtime(0.15f);
        searchRoutine = null;
        OnFilterChanged();
    }

    void ClearSearch()
    {
        query = "";
        if (searchInput != null) searchInput.SetTextWithoutNotify("");
        OnFilterChanged();
    }

    void ResetFilters()
    {
        typeFilter = 0; colorFilter = 0; levelFilter = 0; query = "";
        if (searchInput != null) searchInput.SetTextWithoutNotify("");
        if (levelDropdown != null) { levelDropdown.SetValueWithoutNotify(0); levelDropdown.RefreshShownValue(); }
        OnFilterChanged();
    }

    // 공백으로 나눈 단어가 모두 들어 있어야 통과한다 (AND). 이름/카드번호/효과 텍스트를 대소문자 구분 없이 검색하고,
    // 단어가 초성뿐이면 카드 이름의 초성과도 비교한다.
    bool MatchesQuery(CardData c)
    {
        if (string.IsNullOrEmpty(query)) return true;
        foreach (var raw in query.Trim().ToLowerInvariant().Split(' '))
        {
            if (raw.Length == 0) continue;
            if (SearchText(c).Contains(raw)) continue;
            if (IsChoseong(raw) && Choseong(c.Name).Contains(raw)) continue;
            return false;
        }
        return true;
    }

    static string SearchText(CardData c)
    {
        string s;
        if (!searchCache.TryGetValue(c.Id, out s))
        {
            s = (c.Name + " " + c.Id + " " + CardText.Body(c)).ToLowerInvariant();
            searchCache[c.Id] = s;
        }
        return s;
    }

    static string Choseong(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in s)
            sb.Append(ch >= 0xAC00 && ch <= 0xD7A3 ? Cho[(ch - 0xAC00) / 588] : ch);
        return sb.ToString();
    }

    static bool IsChoseong(string t)
    {
        if (t.Length == 0) return false;
        foreach (char ch in t) if (Cho.IndexOf(ch) < 0) return false;
        return true;
    }


    // ================= 행 생성 / 바인딩 =================
    // 행은 목록이 필요할 때만 (화면에 보이는 수 + 여유분) 한 번씩 만들고 이후 계속 재사용한다.
    CardRowView NewRow(Transform parent, bool catalog)
    {
        var prefab = catalog ? app.catalogRowPrefab : app.deckRowPrefab;
        CardRowView row = null;
        if (prefab != null)
        {
            var go = Object.Instantiate(prefab, parent, false);
            row = go.GetComponent<CardRowView>();
            if (row == null) Debug.LogWarning("DeckBuilderUi: 행 프리팹에 CardRowView가 없어 코드로 생성합니다 - " + prefab.name);
        }
        if (row == null) row = CardRowView.Create(parent, catalog);
        row.Setup(Select, catalog ? (System.Action<CardData>)AddCard : null, RemoveCard);
        return row;
    }

    void BindCatalogRow(CardRowView row, int i)
    {
        var c = catalogItems[i];
        int n = Cur.CountOf(c.Id);
        row.Bind(c, CardLine(c) + (n > 0 ? "    ×" + n : ""), selected == c);
    }

    void BindDeckRow(CardRowView row, int i)
    {
        var c = deckItems[i];
        row.Bind(c, c.Name + "   ×" + Cur.CountOf(c.Id), selected == c);
    }

    // ================= 갱신 =================
    // 전체 갱신: 보이는 행의 내용만 다시 채운다 (행을 새로 만들지 않는다)
    void Refresh() { RefreshFilterButtons(); catalogList.Refresh(); RefreshDeck(); RefreshHeader(); RefreshInfo(); }

    static int TypeOrder(CardType t) { return t == CardType.DigiEgg ? 0 : t == CardType.Digimon ? 1 : t == CardType.Tamer ? 2 : 3; }

    static int Compare(CardData a, CardData b)
    {
        int r = ((int)a.Colors).CompareTo((int)b.Colors); if (r != 0) return r;
        r = TypeOrder(a.Type).CompareTo(TypeOrder(b.Type)); if (r != 0) return r;
        r = a.Level.CompareTo(b.Level); if (r != 0) return r;
        r = a.PlayCost.CompareTo(b.PlayCost); if (r != 0) return r;
        return string.CompareOrdinal(a.Id, b.Id);
    }

    bool Passes(CardData c)
    {
        if (typeFilter == 1 && c.Type != CardType.Digimon) return false;
        if (typeFilter == 2 && c.Type != CardType.Tamer) return false;
        if (typeFilter == 3 && c.Type != CardType.Option) return false;
        if (typeFilter == 4 && c.Type != CardType.DigiEgg) return false;
        if (colorFilter == 1 && (c.Colors & CardColor.Red) == 0) return false;
        if (colorFilter == 2 && (c.Colors & CardColor.Blue) == 0) return false;
        if (levelFilter != 0 && c.Level != levelFilter) return false;
        if (!MatchesQuery(c)) return false;
        return true;
    }

    static string CardLine(CardData c)
    {
        switch (c.Type)
        {
            case CardType.DigiEgg: return c.Name + "   디지타마 Lv." + c.Level;
            case CardType.Tamer: return c.Name + "   테이머   등장 " + c.PlayCost;
            case CardType.Option: return c.Name + "   옵션   사용 " + c.PlayCost;
            default: return c.Name + "   Lv." + c.Level + "   등장 " + c.PlayCost + "  " + CardText.EvolveCostLabel(c) + "   DP " + c.Dp;
        }
    }

    void RefreshFilterButtons()
    {
        for (int i = 0; i < typeButtons.Count; i++) UiKit.Tint(typeButtons[i], i == typeFilter ? Active : Normal);
        for (int i = 0; i < colorButtons.Count; i++) UiKit.Tint(colorButtons[i], i == colorFilter ? Active : Normal);
    }

    void OnFilterChanged()
    {
        RefreshFilterButtons();
        RebuildCatalogItems();
        catalogList.ScrollToTop();
    }

    // 카탈로그 목록(어떤 카드가 몇 번째에 오는가)은 필터가 바뀔 때만 다시 계산한다. 덱 수량 변경은 행 내용만 갱신하면 된다.
    void RebuildCatalogItems()
    {
        catalogItems.Clear();
        foreach (var c in CardDatabase.All) if (Passes(c)) catalogItems.Add(c);
        catalogItems.Sort(Compare);
        if (resultCount != null) resultCount.text = catalogItems.Count + "장";
        catalogList.SetCount(catalogItems.Count);
    }

    // 덱 목록은 카드가 새로 들어오거나 빠지면 항목 수가 달라지므로 매번 다시 계산한다 (행은 재사용).
    void RefreshDeck()
    {
        deckItems.Clear();
        foreach (var id in Cur.Eggs.Keys) deckItems.Add(CardDatabase.ById(id));
        foreach (var id in Cur.Cards.Keys) deckItems.Add(CardDatabase.ById(id));
        deckItems.RemoveAll(c => c == null);
        deckItems.Sort((a, b) => { int r = TypeOrder(a.Type).CompareTo(TypeOrder(b.Type)); return r != 0 ? r : Compare(a, b); });
        deckList.SetCount(deckItems.Count);
    }

    void RefreshHeader()
    {
        deckLabel.text = "덱 " + (index + 1) + " / " + PlayerProfile.Decks.Count;
        nameInput.SetTextWithoutNotify(Cur.Name);
        countsText.text = "덱 " + Cur.DeckCount + " / 50     디지타마 " + Cur.EggCount + " / 5";
        var errors = Cur.Validate();
        if (errors.Count == 0) { errorText.text = "구축 규칙을 만족합니다. 대전에 사용할 수 있습니다."; errorText.color = new Color(0.55f, 0.9f, 0.6f); }
        else { errorText.text = string.Join("\n", errors.ToArray()); errorText.color = new Color(1f, 0.55f, 0.5f); }
    }

    void RefreshInfo()
    {
        if (selected == null) { infoTitle.text = ""; infoArt.gameObject.SetActive(false); infoBody.text = "카드를 선택하면 정보가 표시됩니다."; return; }
        infoArt.gameObject.SetActive(true);
        infoArt.color = Color.white;
        var tex = CardArt.GetOrPlaceholder(selected);
        infoArt.texture = tex; infoArt.uvRect = CardArt.CoverUv(tex, CardView.ArtAspect);
        infoTitle.text = selected.Name + "  (" + selected.Id + ")";
        infoBody.text = CardText.Body(selected) + "\n\n덱에 " + Cur.CountOf(selected.Id) + "장";
    }

    // ================= 동작 =================
    void Select(CardData c) { selected = c; catalogList.Refresh(); deckList.Refresh(); RefreshInfo(); }

    void AddCard(CardData c)
    {
        selected = c;
        if (Cur.Add(c, PlayerProfile.Owned(c.Id))) PlayerProfile.Save();
        else if (Cur.CountOf(c.Id) >= PlayerProfile.Owned(c.Id)) Notice("보유한 장수(" + PlayerProfile.Owned(c.Id) + "장)까지만 넣을 수 있습니다");
        else if (Cur.CountOf(c.Id) >= 4) Notice("같은 카드번호는 4장까지입니다");
        else if (c.Type == CardType.DigiEgg) Notice("디지타마 덱은 5장까지입니다");
        else Notice("덱은 50장까지입니다");
        Refresh();
    }

    void RemoveCard(CardData c)
    {
        selected = c;
        if (Cur.Remove(c)) PlayerProfile.Save();
        Refresh();
    }

    void SwitchDeck(int dir)
    {
        index = (index + dir + PlayerProfile.Decks.Count) % PlayerProfile.Decks.Count;
        PlayerProfile.Selected = index; PlayerProfile.Save();
        Refresh();
    }

    void NewDeck()
    {
        PlayerProfile.Decks.Add(new DeckList { Name = "새 덱 " + (PlayerProfile.Decks.Count + 1) });
        index = PlayerProfile.Decks.Count - 1;
        PlayerProfile.Selected = index; PlayerProfile.Save();
        Refresh();
    }

    void DuplicateDeck()
    {
        var copy = Cur.Clone(); copy.Name = Cur.Name + " 복사";
        PlayerProfile.Decks.Add(copy);
        index = PlayerProfile.Decks.Count - 1;
        PlayerProfile.Selected = index; PlayerProfile.Save();
        Refresh();
    }

    void DeleteDeck()
    {
        if (PlayerProfile.Decks.Count <= 1) { Notice("덱은 최소 1개가 필요합니다"); return; }
        menu.ShowConfirm("'" + Cur.Name + "' 덱을 삭제할까요?", () =>
        {
            PlayerProfile.Decks.RemoveAt(index);
            index = Mathf.Clamp(index, 0, PlayerProfile.Decks.Count - 1);
            PlayerProfile.Selected = index; PlayerProfile.Save();
            Refresh();
        });
    }

    void Notice(string msg)
    {
        noticeText.text = msg;
        if (noticeRoutine != null) app.StopCoroutine(noticeRoutine);
        noticeRoutine = app.StartCoroutine(ClearNotice());
    }

    IEnumerator ClearNotice()
    {
        yield return new WaitForSeconds(2f);
        noticeText.text = "";
    }
}
