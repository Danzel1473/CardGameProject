using System.Collections;
using System.Collections.Generic;
using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 덱 빌더. 왼쪽: 카드 목록(타입/색 필터, +/-로 추가·제거) / 가운데: 선택한 카드 정보 / 오른쪽: 내 덱(이름 변경, 장수, 구축 규칙 검사).
/// 변경은 즉시 저장된다 (PlayerProfile). 카드 보유 장수 제한은 PlayerProfile.Owned()로 걸린다 (뽑기 연동 지점).
/// </summary>
public class DeckBuilderUi
{
    readonly AppRoot app;
    readonly MenuUi menu;
    readonly RectTransform screen;
    RectTransform catalogContent, deckContent;
    TextMeshProUGUI infoTitle, infoBody, deckLabel, countsText, errorText, noticeText;
    TMP_InputField nameInput;
    RawImage infoArt;
    readonly List<Button> typeButtons = new List<Button>(), colorButtons = new List<Button>();

    static readonly string[] typeNames = { "전체", "디지몬", "테이머", "옵션", "디지타마" };
    static readonly string[] colorNames = { "전체", "빨강", "파랑" };
    int typeFilter, colorFilter, index;
    CardData selected;
    Coroutine noticeRoutine;

    static readonly Color Normal = new Color(0.2f, 0.25f, 0.4f, 0.95f), Active = new Color(0.25f, 0.5f, 0.95f, 0.95f);

    DeckList Cur { get { return PlayerProfile.Decks[index]; } }

    public DeckBuilderUi(AppRoot app, MenuUi menu, RectTransform root)
    {
        this.app = app; this.menu = menu;
        screen = UiKit.Panel(root, "DeckBuilder", new Color(0.05f, 0.07f, 0.12f, 1f));
        UiKit.Stretch(screen);
        Build();
        screen.gameObject.SetActive(false);
    }

    public void Hide() { screen.gameObject.SetActive(false); }

    public void Open()
    {
        index = Mathf.Clamp(PlayerProfile.Selected, 0, PlayerProfile.Decks.Count - 1);
        screen.gameObject.SetActive(true);
        Refresh();
    }

    void Close()
    {
        PlayerProfile.Selected = index;
        PlayerProfile.Save();
        Hide();
        menu.ShowMain();
    }

    // ================= 레이아웃 =================
    void Build()
    {
        var title = UiKit.Text(screen, "덱 편집", 48, TextAlignmentOptions.Left, Color.white);
        UiKit.Place(title.rectTransform, 24, 18, 500, 64);
        UiKit.Button(screen, "메인으로", 1696, 18, 200, 64, Close, 28);

        // ---- 왼쪽: 카드 목록 ----
        for (int i = 0; i < typeNames.Length; i++)
        {
            int ti = i;
            typeButtons.Add(UiKit.Button(screen, typeNames[i], 24 + i * 190, 100, 182, 52, () => { typeFilter = ti; RefreshCatalog(); }, 26));
        }
        for (int i = 0; i < colorNames.Length; i++)
        {
            int ci = i;
            colorButtons.Add(UiKit.Button(screen, colorNames[i] == "전체" ? "모든 색" : colorNames[i], 24 + i * 190, 162, 182, 52, () => { colorFilter = ci; RefreshCatalog(); }, 26));
        }
        UiKit.MakeScroll(screen, 24, 226, 956, 830, out catalogContent);

        // ---- 가운데: 카드 정보 ----
        var info = UiKit.Panel(screen, "InfoPanel", new Color(0f, 0f, 0f, 0.35f));
        UiKit.Place(info, 1000, 100, 400, 956);
        infoTitle = UiKit.Text(info, "", 40, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.5f));
        UiKit.Place(infoTitle.rectTransform, 10, 14, 380, 64);
        infoTitle.enableAutoSizing = true; infoTitle.fontSizeMin = 22; infoTitle.fontSizeMax = 40;
        var artGo = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
        artGo.transform.SetParent(info, false);
        infoArt = artGo.GetComponent<RawImage>(); infoArt.raycastTarget = false;
        UiKit.Place(infoArt.rectTransform, 16, 84, 368, 263);
        infoBody = UiKit.Text(info, "", 26, TextAlignmentOptions.TopLeft, Color.white);
        UiKit.Place(infoBody.rectTransform, 16, 360, 368, 580);
        infoBody.enableAutoSizing = true; infoBody.fontSizeMin = 16; infoBody.fontSizeMax = 26;

        // ---- 오른쪽: 내 덱 ----
        float rx = 1420, rw = 476;
        UiKit.Button(screen, "<", rx, 100, 70, 56, () => SwitchDeck(-1), 30);
        deckLabel = UiKit.Text(screen, "", 28, TextAlignmentOptions.Center, Color.white);
        UiKit.Place(deckLabel.rectTransform, rx + 76, 100, rw - 152, 56);
        UiKit.Button(screen, ">", rx + rw - 70, 100, 70, 56, () => SwitchDeck(1), 30);
        BuildNameInput(rx, 164, rw, 56);
        countsText = UiKit.Text(screen, "", 28, TextAlignmentOptions.Left, Color.white);
        UiKit.Place(countsText.rectTransform, rx, 230, rw, 40);
        noticeText = UiKit.Text(screen, "", 24, TextAlignmentOptions.Left, new Color(1f, 0.85f, 0.4f));
        UiKit.Place(noticeText.rectTransform, rx, 272, rw, 34);
        errorText = UiKit.Text(screen, "", 22, TextAlignmentOptions.TopLeft, new Color(1f, 0.55f, 0.5f));
        UiKit.Place(errorText.rectTransform, rx, 308, rw, 96);
        errorText.enableAutoSizing = true; errorText.fontSizeMin = 14; errorText.fontSizeMax = 22;
        UiKit.MakeScroll(screen, rx, 410, rw, 470, out deckContent);
        UiKit.Button(screen, "새 덱", rx, 896, 150, 60, NewDeck, 26);
        UiKit.Button(screen, "복제", rx + 163, 896, 150, 60, DuplicateDeck, 26);
        UiKit.Button(screen, "삭제", rx + 326, 896, 150, 60, DeleteDeck, 26);
        var hint = UiKit.Text(screen, "변경 내용은 자동으로 저장됩니다.", 22, TextAlignmentOptions.Left, new Color(0.62f, 0.68f, 0.8f));
        UiKit.Place(hint.rectTransform, rx, 970, rw, 34);
    }

    void BuildNameInput(float x, float y, float w, float h)
    {
        var go = new GameObject("NameInput", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        go.transform.SetParent(screen, false);
        UiKit.Place((RectTransform)go.transform, x, y, w, h);
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

        var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        area.transform.SetParent(go.transform, false);
        UiKit.Stretch((RectTransform)area.transform, 12, 6, 12, 6);

        var txt = GameHud.Label((RectTransform)area.transform, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), 28);
        UiKit.Stretch(txt.rectTransform); txt.alignment = TextAlignmentOptions.Left;
        var ph = GameHud.Label((RectTransform)area.transform, "덱 이름", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10), 28);
        UiKit.Stretch(ph.rectTransform); ph.alignment = TextAlignmentOptions.Left; ph.color = new Color(1f, 1f, 1f, 0.35f);

        nameInput = go.GetComponent<TMP_InputField>();
        nameInput.textViewport = (RectTransform)area.transform;
        nameInput.textComponent = txt;
        nameInput.placeholder = ph;
        var f = KoreanFont.Get();
        if (f != null) nameInput.fontAsset = f;
        nameInput.characterLimit = 24;
        nameInput.onEndEdit.AddListener(s => { if (s.Trim().Length > 0) { Cur.Name = s.Trim(); PlayerProfile.Save(); } Refresh(); });
    }

    // ================= 갱신 =================
    void Refresh() { RefreshCatalog(); RefreshDeck(); RefreshHeader(); RefreshInfo(); }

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

    void RefreshCatalog()
    {
        for (int i = 0; i < typeButtons.Count; i++) UiKit.Tint(typeButtons[i], i == typeFilter ? Active : Normal);
        for (int i = 0; i < colorButtons.Count; i++) UiKit.Tint(colorButtons[i], i == colorFilter ? Active : Normal);
        UiKit.Clear(catalogContent);
        var list = new List<CardData>();
        foreach (var c in CardDatabase.All) if (Passes(c)) list.Add(c);
        list.Sort(Compare);
        foreach (var c in list)
        {
            var card = c;
            int n = Cur.CountOf(card.Id);
            var row = UiKit.Row(catalogContent, 56, new Color(1f, 1f, 1f, 0.05f));
            var bar = UiKit.Panel(row, "bar", CardView.ColorOf(card)); UiKit.Place(bar, 0, 0, 8, 56);
            var label = UiKit.Button(row, CardLine(card) + (n > 0 ? "    ×" + n : ""), 14, 3, 690, 50, () => Select(card), 24);
            UiKit.Tint(label, selected == card ? Active : Normal);
            label.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
            label.GetComponentInChildren<TextMeshProUGUI>().margin = new Vector4(14, 0, 0, 0);
            UiKit.Button(row, "+", 716, 3, 100, 50, () => AddCard(card), 30);
            UiKit.Button(row, "-", 826, 3, 100, 50, () => RemoveCard(card), 30);
        }
    }

    void RefreshDeck()
    {
        UiKit.Clear(deckContent);
        var list = new List<CardData>();
        foreach (var id in Cur.Eggs.Keys) list.Add(CardDatabase.ById(id));
        foreach (var id in Cur.Cards.Keys) list.Add(CardDatabase.ById(id));
        list.RemoveAll(c => c == null);
        list.Sort((a, b) => { int r = TypeOrder(a.Type).CompareTo(TypeOrder(b.Type)); return r != 0 ? r : Compare(a, b); });
        foreach (var c in list)
        {
            var card = c;
            var row = UiKit.Row(deckContent, 48, new Color(1f, 1f, 1f, 0.05f));
            var bar = UiKit.Panel(row, "bar", CardView.ColorOf(card)); UiKit.Place(bar, 0, 0, 6, 48);
            var label = UiKit.Button(row, card.Name + "   ×" + Cur.CountOf(card.Id), 10, 2, 340, 44, () => Select(card), 24);
            UiKit.Tint(label, selected == card ? Active : Normal);
            label.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
            label.GetComponentInChildren<TextMeshProUGUI>().margin = new Vector4(12, 0, 0, 0);
            UiKit.Button(row, "-", 360, 2, 90, 44, () => RemoveCard(card), 30);
        }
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
        var tex = CardArt.GetOrPlaceholder(selected);
        infoArt.texture = tex; infoArt.uvRect = CardArt.CoverUv(tex, CardView.ArtAspect);
        infoTitle.text = selected.Name + "  (" + selected.Id + ")";
        infoBody.text = CardText.Body(selected) + "\n\n덱에 " + Cur.CountOf(selected.Id) + "장";
    }

    // ================= 동작 =================
    void Select(CardData c) { selected = c; RefreshCatalog(); RefreshDeck(); RefreshInfo(); }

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
