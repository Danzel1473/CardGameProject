using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>메뉴/덱 빌더용 UI 도우미 (모두 코드로 생성). 좌표는 1920x1080 기준 좌상단 원점.</summary>
public static class UiKit
{
    public static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
#if ENABLE_INPUT_SYSTEM
        new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
#else
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#endif
    }

    public static RectTransform CreateCanvas(Transform parent, string name)
    {
        EnsureEventSystem();
        var g = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        g.transform.SetParent(parent, false);
        g.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = g.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        return (RectTransform)g.transform;
    }

    // 좌상단 기준 배치: (x, y)는 부모 좌상단에서의 오프셋
    public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static void Stretch(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
    }

    public static RectTransform Panel(RectTransform parent, string name, Color c)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        g.GetComponent<Image>().color = c;
        return (RectTransform)g.transform;
    }

    public static TextMeshProUGUI Text(RectTransform parent, string text, float size, TextAlignmentOptions align, Color color)
    {
        var t = GameHud.Label(parent, text, new Vector2(0f, 1f), Vector2.zero, new Vector2(100, 40), size);
        t.alignment = align; t.color = color;
        return t;
    }

    public static Button Button(RectTransform parent, string text, float x, float y, float w, float h, System.Action onClick, float size = 28f)
    {
        var b = GameHud.MakeButton(parent, text, new Vector2(0f, 1f), Vector2.zero, new Vector2(w, h), onClick);
        Place((RectTransform)b.transform, x, y, w, h);
        var tt = b.GetComponentInChildren<TextMeshProUGUI>();
        tt.enableAutoSizing = true; tt.fontSizeMin = 14; tt.fontSizeMax = size;
        return b;
    }

    public static void Tint(Button b, Color c) { b.GetComponent<Image>().color = c; }

    // 스크롤 목록: viewport(RectMask2D) + content(세로 레이아웃, 내용에 맞춰 늘어남). 마우스 휠/터치 드래그로 스크롤.
public static RectTransform MakeScroll(RectTransform parent, float x, float y, float w, float h, out RectTransform content, bool autoLayout = true)
    {
        var go = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        go.transform.SetParent(parent, false);
        var rt = Place((RectTransform)go.transform, x, y, w, h);
        go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

        var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        vp.transform.SetParent(rt, false);
        Stretch((RectTransform)vp.transform);

        var ct = new GameObject("Content", typeof(RectTransform));
        ct.transform.SetParent(vp.transform, false);
        content = (RectTransform)ct.transform;
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
        if (autoLayout)
        {
            // 일반 목록: 세로 레이아웃 + 내용에 맞춰 늘어남. (가상화 목록은 VirtualList가 행 위치와 content 높이를 직접 관리한다)
            var vlg = ct.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6; vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlHeight = true; vlg.childControlWidth = true; vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;
            ct.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        var sr = go.GetComponent<ScrollRect>();
        sr.viewport = (RectTransform)vp.transform; sr.content = content;
        sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;
        return rt;
    }

    public static void Clear(RectTransform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--) Object.Destroy(content.GetChild(i).gameObject);
    }

    public static RectTransform Row(RectTransform content, float height, Color bg)
    {
        var g = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        g.transform.SetParent(content, false);
        g.GetComponent<Image>().color = bg;
        var le = g.GetComponent<LayoutElement>(); le.minHeight = height; le.preferredHeight = height;
        return (RectTransform)g.transform;
    }
}
