using System.Collections;
using UnityEngine;

/// <summary>스킵/배속을 존중하는 연출 헬퍼. DOTween을 쓴다면 이 부분만 Sequence로 교체.</summary>
public static class Anim
{
    public static float Speed = 1f;      // 설정: 1x / 2x / 4x
    public static bool Skip;             // 스킵 중이면 대기 없이 최종 상태로 스냅

    public static IEnumerator Wait(float sec)
    {
        if (Skip) yield break;
        yield return new WaitForSeconds(sec / Speed);
    }

    public static IEnumerator MoveTo(Transform t, Vector3 to, float dur, AnimationCurve ease = null)
    {
        if (Skip || dur <= 0f) { t.position = to; yield break; }
        Vector3 from = t.position;
        float el = 0f, d = dur / Speed;
        while (el < d)
        {
            el += Time.deltaTime;
            float k = Mathf.Clamp01(el / d);
            t.position = Vector3.LerpUnclamped(from, to, ease != null ? ease.Evaluate(k) : 1f - (1f - k) * (1f - k));
            yield return null;
        }
        t.position = to; // 스킵 여부와 무관하게 항상 최종 상태 보장
    }

    // 타격감: 히트 스톱 + 카메라 쉐이크
    public static IEnumerator HitStop(float sec = 0.05f)
    {
        if (Skip) yield break;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(sec);
        Time.timeScale = 1f;
    }

    public static IEnumerator Shake(Transform cam, float power = 0.15f, float dur = 0.2f)
    {
        if (Skip) yield break;
        Vector3 origin = cam.localPosition;
        for (float el = 0; el < dur / Speed; el += Time.deltaTime)
        {
            cam.localPosition = origin + (Vector3)Random.insideUnitCircle * power * (1f - el / (dur / Speed));
            yield return null;
        }
        cam.localPosition = origin;
    }
}
