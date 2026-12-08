using System;
using System.Collections;
using DigiCore;
using UnityEngine;

/// <summary>
/// 등장/진화 연출. 에셋 없이 코드로 만든 빛 번짐·불꽃·빛기둥을 쓴다 (나중에 ParticleSystem/VFX 프리팹으로 교체).
///  - 일반 카드: 짧은 번쩍임 + 팝 (비차단: 다음 이벤트, 예: 진화 드로우를 기다리지 않게 한다)
///  - CardData.Fx 가 있는 특수 카드: 암전 + 카메라 줌 + 빛기둥 + 이름 배너 (차단: 끝까지 재생)
/// 스킵 중(Anim.Skip)에는 아무것도 생성하지 않는다.
/// </summary>
public class FxPlayer : MonoBehaviour
{
    public BoardView board;
    public GameHud hud;
    public Camera cam;

    static Texture2D glow;

    static Texture2D Glow()
    {
        if (glow != null) return glow;
        const int n = 64;
        glow = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                glow.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        glow.Apply();
        return glow;
    }

    static Material Fresh(Color c)
    {
        var m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = Glow();
        m.color = c;
        return m;
    }

    // ---------- 공개 API ----------
    public void PlayAsync(PermView pv, CardData d, bool evolve) { StartCoroutine(Play(pv, d, evolve)); }

    // 특수 연출 건너뛰기 설정이 켜져 있으면 특수 카드도 일반 연출로 처리한다
    public bool IsSpecial(CardData d) { return !string.IsNullOrEmpty(d.Fx) && !GameSettings.SkipSpecialFx; }

    public IEnumerator Play(PermView pv, CardData d, bool evolve)
    {
        if (Anim.Skip || pv == null || pv.Cards.Count == 0) yield break;
        var top = pv.Top;
        Vector3 p = top.TargetPos;
        Color c = CardView.ColorOf(d);

        if (!IsSpecial(d))
        {
            if (evolve ? GameSettings.SkipDigivolveFx : GameSettings.SkipAppearFx) yield break;
            top.Pop(evolve ? 0.32f : 0.22f);
            Ring(p, c, evolve ? 3.2f : 2.4f, 0.4f);
            Pillar(p, c, evolve ? 3.5f : 2.2f, 0.4f, 0.6f);
            Sparks(p, c, evolve ? 14 : 8, 2.4f, 0.5f);
            yield return Anim.Wait(0.12f);
            yield break;
        }

        // ---- 특수 연출 ("mega"): 암전 → 줌 → 빛기둥 → 이름 배너 ----
        float baseFov = cam.fieldOfView;
        hud.ShowBanner(d.Name + (evolve ? "  진화!" : "  등장!"), 1.4f);
        yield return Tween(0.25f, k => { hud.SetDim(0.6f * k); cam.fieldOfView = baseFov * (1f - 0.06f * k); });
        Pillar(p, c, 9f, 0.9f, 1.4f);
        Ring(p, c, 4.5f, 0.7f);
        Sparks(p, c, 34, 4.2f, 1.0f);
        top.Pop(0.55f);
        yield return Anim.Wait(0.6f);
        Ring(p, Color.white, 7f, 0.55f);
        yield return Anim.Wait(0.35f);
        yield return Tween(0.3f, k => { hud.SetDim(0.6f * (1f - k)); cam.fieldOfView = baseFov * (1f - 0.06f * (1f - k)); });
        hud.SetDim(0f);
        cam.fieldOfView = baseFov;
    }

    // ---------- 프리미티브 ----------
    IEnumerator Tween(float dur, Action<float> step)
    {
        float t = 0f;
        while (t < dur && !Anim.Skip)
        {
            t += Time.deltaTime * Anim.Speed;
            step(Mathf.Clamp01(t / dur));
            yield return null;
        }
        step(1f);
    }

    void Ring(Vector3 pos, Color c, float size, float dur) { StartCoroutine(RingRoutine(pos, c, size, dur)); }

    IEnumerator RingRoutine(Vector3 pos, Color c, float size, float dur)
    {
        var mat = Fresh(c);
        var g = Prim.MakeFlat(transform, "FxRing", mat, pos + new Vector3(0f, 0.08f, 0f), new Vector2(0.3f, 0.3f));
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime * Anim.Speed;
            float k = Mathf.Clamp01(t / dur);
            float s = 0.3f + size * k;
            g.transform.localScale = new Vector3(s, s, 1f);
            mat.color = new Color(c.r, c.g, c.b, 0.9f * (1f - k));
            yield return null;
        }
        Destroy(g); Destroy(mat);
    }

    // 카메라를 향하는 세로 빛기둥
    void Pillar(Vector3 pos, Color c, float height, float dur, float width) { StartCoroutine(PillarRoutine(pos, c, height, dur, width)); }

    IEnumerator PillarRoutine(Vector3 pos, Color c, float height, float dur, float width)
    {
        var mat = Fresh(c);
        var g = Prim.MakeQuad(transform, "FxPillar", mat, pos, new Vector2(width, 0.1f), Quaternion.identity);
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime * Anim.Speed;
            float k = Mathf.Clamp01(t / dur);
            float h = height * Mathf.Min(1f, k * 3f);                                  // 빠르게 솟아오름
            g.transform.rotation = cam.transform.rotation;                             // 빌보드
            g.transform.localScale = new Vector3(width * (1f - 0.5f * k), h, 1f);
            g.transform.position = pos + new Vector3(0f, h * 0.5f, 0f);
            mat.color = new Color(c.r, c.g, c.b, 0.85f * (1f - k));
            yield return null;
        }
        Destroy(g); Destroy(mat);
    }

    void Sparks(Vector3 pos, Color c, int count, float speed, float dur) { StartCoroutine(SparksRoutine(pos, c, count, speed, dur)); }

    IEnumerator SparksRoutine(Vector3 pos, Color c, int count, float speed, float dur)
    {
        var mat = Fresh(c);
        var objs = new GameObject[count];
        var vel = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            objs[i] = Prim.MakeQuad(transform, "FxSpark", mat, pos, new Vector2(0.28f, 0.28f), Quaternion.identity);
            float ang = UnityEngine.Random.Range(0f, 6.2831f);
            float sp = speed * UnityEngine.Random.Range(0.4f, 1f);
            vel[i] = new Vector3(Mathf.Cos(ang) * sp, UnityEngine.Random.Range(1f, 1f + speed), Mathf.Sin(ang) * sp);
        }
        float t = 0f;
        while (t < dur)
        {
            float dt = Time.deltaTime * Anim.Speed;
            t += dt;
            float k = Mathf.Clamp01(t / dur);
            for (int i = 0; i < count; i++)
            {
                vel[i] += new Vector3(0f, -4f * dt, 0f);
                objs[i].transform.position += vel[i] * dt;
                objs[i].transform.rotation = cam.transform.rotation;
                float s = 0.28f * (1f - k);
                objs[i].transform.localScale = new Vector3(s, s, 1f);
            }
            mat.color = new Color(c.r, c.g, c.b, 1f - k * k);
            yield return null;
        }
        for (int i = 0; i < count; i++) Destroy(objs[i]);
        Destroy(mat);
    }
}
