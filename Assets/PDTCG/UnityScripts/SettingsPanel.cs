using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>연출 설정 패널 (전투 HUD와 메인 메뉴에서 공통 사용). 항목별 ON/OFF를 PlayerPrefs에 저장.</summary>
public static class SettingsPanel
{
    public static RectTransform Create(RectTransform root)
    {
        var panel = new GameObject("Settings", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root, false);
        var rt = (RectTransform)panel.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1000, 900);
        panel.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.97f);
        GameHud.Label(rt, "설정 · 연출", new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900, 70), 44);
        var hint = GameHud.Label(rt, "켜진 항목은 해당 연출을 건너뜁니다. 게임 진행에는 영향이 없습니다.", new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(900, 40), 24);
        hint.color = new Color(0.7f, 0.75f, 0.85f);
        var list = GameHud.MakeList(rt, new Vector2(40f, 120f), new Vector2(-40f, -140f));
        foreach (var opt in GameSettings.Options) AddToggle(list, opt);
        GameHud.MakeButton(rt, "닫기", new Vector2(0.5f, 0f), new Vector2(0f, 65f), new Vector2(300, 76), () => panel.SetActive(false));
        panel.SetActive(false);
        return rt;
    }

    static void AddToggle(RectTransform list, GameSettings.Option opt)
    {
        Button b = null;
        Action refresh = () =>
        {
            bool on = GameSettings.Get(opt.Key);
            b.GetComponent<Image>().color = on ? new Color(0.2f, 0.5f, 0.3f, 0.95f) : new Color(0.2f, 0.25f, 0.4f, 0.95f);
            b.GetComponentInChildren<TextMeshProUGUI>().text = (on ? "[켜짐]  " : "[꺼짐]  ") + opt.Label;
        };
        b = GameHud.MakeButton(list, "", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 76), () => { GameSettings.Set(opt.Key, !GameSettings.Get(opt.Key)); refresh(); });
        var le = b.gameObject.AddComponent<LayoutElement>(); le.minHeight = 76; le.preferredHeight = 76;
        var tt = b.GetComponentInChildren<TextMeshProUGUI>(); tt.enableAutoSizing = true; tt.fontSizeMin = 18; tt.fontSizeMax = 30;
        refresh();
    }
}
