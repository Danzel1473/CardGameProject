using System.Collections.Generic;
using System.IO;
using DigiCore;
using UnityEngine;

/// <summary>
/// 카드 이미지 로더. 이미지는 카드번호(Id) 또는 CardData.Art 값을 파일 이름으로 찾는다.
///   1) 프로젝트: Assets/Resources/CardArt/R-01.png   (카드 뒷면은 _back.png)
///   2) 실행 중 외부 폴더: {persistentDataPath}/CardArt/R-01.png (.png/.jpg/.jpeg) — 빌드 없이 이미지 교체/추가 가능
/// 이미지가 없으면 카드 색 기반의 자동 생성 그라데이션을 쓴다 (레이아웃은 동일).
/// </summary>
public static class CardArt
{
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<int, Texture2D> placeholders = new Dictionary<int, Texture2D>();
    static Texture2D back;
    static bool backLoaded;

    public static string Key(CardData d) { return string.IsNullOrEmpty(d.Art) ? d.Id : d.Art; }

    public static string ExternalFolder { get { return Path.Combine(Application.persistentDataPath, "CardArt"); } }

    static Texture2D Find(string key)
    {
        var tex = Resources.Load<Texture2D>("CardArt/" + key);
        if (tex != null) return tex;
        foreach (var ext in new[] { ".png", ".jpg", ".jpeg" })
        {
            string path = Path.Combine(ExternalFolder, key + ext);
            if (!File.Exists(path)) continue;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (t.LoadImage(File.ReadAllBytes(path))) return t;
        }
        return null;
    }

    /// <summary>실제 이미지 (없으면 null)</summary>
    public static Texture2D Load(CardData d)
    {
        string key = Key(d);
        Texture2D tex;
        if (!cache.TryGetValue(key, out tex)) { tex = Find(key); cache[key] = tex; }
        return tex;
    }

    public static bool HasArt(CardData d) { return Load(d) != null; }

    /// <summary>화면에 쓸 이미지: 실제 이미지, 없으면 자동 생성한 플레이스홀더</summary>
    public static Texture2D GetOrPlaceholder(CardData d)
    {
        var tex = Load(d);
        return tex != null ? tex : Placeholder(CardView.ColorOf(d));
    }

    /// <summary>카드 뒷면 이미지 (없으면 null → 단색 뒷면)</summary>
    public static Texture2D Back()
    {
        if (!backLoaded) { back = Find("_back"); backLoaded = true; }
        return back;
    }

    // 세로 그라데이션 + 옅은 사선 띠 (이미지가 들어갈 자리임을 알려 주는 임시 그림)
    static Texture2D Placeholder(Color c)
    {
        Color32 key32 = c;
        int key = key32.r | (key32.g << 8) | (key32.b << 16);
        Texture2D t;
        if (placeholders.TryGetValue(key, out t)) return t;
        const int w = 96, h = 70;
        t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = y / (float)(h - 1);
                float k = 0.55f + 0.6f * v;
                float stripe = ((x + y) / 9) % 2 == 0 ? 0.04f : 0f;
                t.SetPixel(x, y, new Color(Mathf.Clamp01(c.r * k + stripe), Mathf.Clamp01(c.g * k + stripe), Mathf.Clamp01(c.b * k + stripe), 1f));
            }
        t.Apply();
        placeholders[key] = t;
        return t;
    }

    /// <summary>RawImage 같은 UI에서 이미지를 영역 비율로 가운데 잘라 보이게 하는 uvRect</summary>
    public static Rect CoverUv(Texture2D tex, float regionAspect)
    {
        float ta = (float)tex.width / tex.height;
        if (ta > regionAspect) { float sx = regionAspect / ta; return new Rect((1f - sx) * 0.5f, 0f, sx, 1f); }
        float sy = ta / regionAspect;
        return new Rect(0f, (1f - sy) * 0.5f, 1f, sy);
    }
}
