using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 가상화 스크롤 목록. 항목이 수백~수천 개여도 화면에 보이는 만큼(+여유분)의 행만 만들어 두고,
/// 스크롤하면 행을 재사용하며 내용만 다시 채운다 (Instantiate/Destroy 없음).
/// 스크롤 content에는 VerticalLayoutGroup/ContentSizeFitter가 없어야 한다 (UiKit.MakeScroll(..., autoLayout:false)).
/// </summary>
public class VirtualList<T> where T : Component
{
    readonly ScrollRect scroll;
    readonly RectTransform content, viewport;
    readonly Func<Transform, T> create;
    readonly Action<T, int> bind;
    readonly float itemH, spacing, pad;
    readonly List<T> pool = new List<T>();
    int[] bound = new int[0];
    int count;

    public int Count { get { return count; } }

    public VirtualList(ScrollRect scroll, Func<Transform, T> create, Action<T, int> bind, float itemHeight, float spacing, float padding)
    {
        this.scroll = scroll; this.create = create; this.bind = bind;
        itemH = itemHeight; this.spacing = spacing; pad = padding;
        content = scroll.content; viewport = scroll.viewport;
        scroll.onValueChanged.AddListener(_ => Layout(false));
    }

    float Step { get { return itemH + spacing; } }

    float ViewHeight
    {
        get
        {
            float h = viewport != null ? viewport.rect.height : 0f;
            if (h <= 0f) h = ((RectTransform)scroll.transform).rect.height;
            return h > 0f ? h : 1080f;
        }
    }

    /// <summary>항목 수가 바뀌었을 때 (필터 변경, 덱에 새 카드 추가 등). 스크롤 위치는 범위 안으로만 보정한다.</summary>
    public void SetCount(int n)
    {
        count = n;
        float h = n <= 0 ? 0f : pad * 2f + n * itemH + (n - 1) * spacing;
        content.sizeDelta = new Vector2(0f, h);
        var p = content.anchoredPosition;
        p.y = Mathf.Clamp(p.y, 0f, Mathf.Max(0f, h - ViewHeight));
        content.anchoredPosition = p;
        Layout(true);
    }

    /// <summary>항목 수는 그대로, 보이는 행의 내용만 다시 채운다 (수량/선택 표시 변경).</summary>
    public void Refresh() { Layout(true); }

    public void ScrollToTop()
    {
        content.anchoredPosition = Vector2.zero;
        Layout(true);
    }

    void Layout(bool force)
    {
        int size = Mathf.CeilToInt(ViewHeight / Step) + 3;
        while (pool.Count < size) pool.Add(create(content));
        if (bound.Length != pool.Count)
        {
            var nb = new int[pool.Count];
            for (int i = 0; i < nb.Length; i++) nb[i] = i < bound.Length ? bound[i] : -1;
            bound = nb;
        }

        int n = pool.Count;
        int first = Mathf.Max(0, Mathf.FloorToInt((content.anchoredPosition.y - pad) / Step));
        for (int idx = first; idx < first + n; idx++)
        {
            int slot = idx % n;   // 행은 슬롯 번호를 유지한 채 재사용 -> 스크롤 중 새로 들어오는 행만 다시 채운다
            var row = pool[slot];
            if (idx >= count)
            {
                if (row.gameObject.activeSelf) row.gameObject.SetActive(false);
                bound[slot] = -1;
                continue;
            }
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            if (bound[slot] == idx && !force) continue;

            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(-2f * pad, itemH);
            rt.anchoredPosition = new Vector2(0f, -(pad + idx * Step));
            bind(row, idx);
            bound[slot] = idx;
        }
    }
}
