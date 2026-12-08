using System.Collections.Generic;
using UnityEngine;

/// <summary>에셋 없이 쓰는 프리미티브 도우미: 공유 쿼드 메시, 머티리얼 캐시, 쿼드 오브젝트 생성.</summary>
public static class Prim
{
    static Mesh quad;
    static readonly Dictionary<Color32, Material> opaque = new Dictionary<Color32, Material>();
    static readonly Dictionary<Color32, Material> transparent = new Dictionary<Color32, Material>();

    // 앞면이 -Z를 향하는 1x1 쿼드 (Unity 기본 Quad와 같은 방향). 카드는 이걸 눕혀서 테이블에 올린다.
    public static Mesh Quad()
    {
        if (quad == null)
        {
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();
        }
        return quad;
    }

    // 불투명 Unlit: 조명/그림자 비용 없음 (모바일 친화). URP/Built-in 자동 대응.
    public static Material Opaque(Color c)
    {
        Color32 key = c;
        Material m;
        if (!opaque.TryGetValue(key, out m))
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            m = new Material(sh);
            m.color = c;
            opaque[key] = m;
        }
        return m;
    }

    static readonly Dictionary<string, Material> textured = new Dictionary<string, Material>();

    // 텍스처를 입힌 불투명 Unlit. regionAspect: 그려질 영역의 가로/세로 비 → 이미지를 가운데 기준으로 잘라 채운다(cover).
    public static Material Textured(Texture2D tex, float regionAspect)
    {
        string key = tex.GetInstanceID() + ":" + regionAspect;
        Material m;
        if (textured.TryGetValue(key, out m)) return m;
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Texture");
        m = new Material(sh);
        m.mainTexture = tex;
        float ta = (float)tex.width / tex.height;
        if (ta > regionAspect) { float sx = regionAspect / ta; m.mainTextureScale = new Vector2(sx, 1f); m.mainTextureOffset = new Vector2((1f - sx) * 0.5f, 0f); }
        else { float sy = ta / regionAspect; m.mainTextureScale = new Vector2(1f, sy); m.mainTextureOffset = new Vector2(0f, (1f - sy) * 0.5f); }
        textured[key] = m;
        return m;
    }

    // 알파 블렌딩(하이라이트, 그림자, 존 표시). Sprites/Default는 모든 파이프라인에서 동작.
    public static Material Transparent(Color c)
    {
        Color32 key = c;
        Material m;
        if (!transparent.TryGetValue(key, out m))
        {
            m = new Material(Shader.Find("Sprites/Default"));
            m.color = c;
            transparent[key] = m;
        }
        return m;
    }

    public static GameObject MakeQuad(Transform parent, string name, Material mat, Vector3 localPos, Vector2 size, Quaternion localRot)
    {
        var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = localRot;
        g.transform.localScale = new Vector3(size.x, size.y, 1f);
        g.GetComponent<MeshFilter>().sharedMesh = Quad();
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    // 테이블 위에 눕힌 쿼드 (크기: x = 가로, y = 세로(Z 방향))
    public static GameObject MakeFlat(Transform parent, string name, Material mat, Vector3 pos, Vector2 size)
    {
        return MakeQuad(parent, name, mat, pos, size, Quaternion.Euler(90f, 0f, 0f));
    }
}
