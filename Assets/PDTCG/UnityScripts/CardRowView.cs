using DigiCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 덱 빌더의 카드 한 줄(카탈로그 행 / 덱 행). 프리팹(CatalogRow, DeckRow)으로 구워 쓰고,
/// 프리팹이 없으면 Create()가 같은 구조를 코드로 만든다. 행은 VirtualList가 재사용하며 Bind로 내용만 바꾼다.
/// </summary>
public class CardRowView : MonoBehaviour
{
    [SerializeField] Image background, bar;
    [SerializeField] Button labelButton, plusButton, minusButton;   // plusButton은 카탈로그 행에만 있다
    [SerializeField] TextMeshProUGUI labelText;

    public CardData Card { get; private set; }

    static readonly Color Normal = new Color(0.2f, 0.25f, 0.4f, 0.95f), Active = new Color(0.25f, 0.5f, 0.95f, 0.95f);

    /// <summary>행을 만든 직후 한 번만 호출한다. 클릭하면 이 행이 지금 담고 있는 카드로 콜백이 불린다.</summary>
    public void Setup(System.Action<CardData> onSelect, System.Action<CardData> onPlus, System.Action<CardData> onMinus)
    {
        foreach (var t in GetComponentsInChildren<TextMeshProUGUI>(true)) KoreanFont.Apply(t);   // 구울 때 폰트와 상관없이 런타임 한글 폰트 적용
        labelButton.onClick.RemoveAllListeners();
        labelButton.onClick.AddListener(() => { if (onSelect != null && Card != null) onSelect(Card); });
        if (plusButton != null)
        {
            plusButton.onClick.RemoveAllListeners();
            plusButton.onClick.AddListener(() => { if (onPlus != null && Card != null) onPlus(Card); });
        }
        minusButton.onClick.RemoveAllListeners();
        minusButton.onClick.AddListener(() => { if (onMinus != null && Card != null) onMinus(Card); });
    }

    public void Bind(CardData card, string label, bool selected)
    {
        Card = card;
        bar.color = CardView.ColorOf(card);
        labelText.text = label;
        UiKit.Tint(labelButton, selected ? Active : Normal);
    }

    /// <summary>행 구조를 코드로 만든다 (프리팹 폴백, 그리고 에디터에서 프리팹을 굽는 데도 쓴다).</summary>
    public static CardRowView Create(Transform parent, bool catalog)
    {
        float h = catalog ? 56f : 48f, barW = catalog ? 8f : 6f;
        var root = UiKit.Panel((RectTransform)parent, catalog ? "CatalogRow" : "DeckRow", new Color(1f, 1f, 1f, 0.05f));
        root.anchorMin = new Vector2(0f, 1f); root.anchorMax = new Vector2(1f, 1f); root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = new Vector2(-16f, h);   // 가로는 부모 너비 - 좌우 패딩 8 (VirtualList와 같은 값)
        var v = root.gameObject.AddComponent<CardRowView>();
        v.background = root.GetComponent<Image>();

        var bar = UiKit.Panel(root, "Bar", Color.white);
        UiKit.Place(bar, 0, 0, barW, h);
        v.bar = bar.GetComponent<Image>();

        var label = catalog ? UiKit.Button(root, "", 14, 3, 690, 50, null, 24) : UiKit.Button(root, "", 10, 2, 340, 44, null, 24);
        label.name = "LabelButton";
        v.labelButton = label;
        v.labelText = label.GetComponentInChildren<TextMeshProUGUI>();
        v.labelText.alignment = TextAlignmentOptions.Left;
        v.labelText.margin = new Vector4(catalog ? 14f : 12f, 0f, 0f, 0f);

        if (catalog)
        {
            v.plusButton = UiKit.Button(root, "+", 716, 3, 100, 50, null, 30);
            v.plusButton.name = "PlusButton";
        }
        v.minusButton = catalog ? UiKit.Button(root, "-", 826, 3, 100, 50, null, 30) : UiKit.Button(root, "-", 360, 2, 90, 44, null, 30);
        v.minusButton.name = "MinusButton";
        return v;
    }
}
