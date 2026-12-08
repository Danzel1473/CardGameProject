using UnityEngine;

/// <summary>
/// 카메라 위치/각도는 고정하고, 화면 비율에 맞춰 FOV만 조절한다.
/// 보드 모서리와 내 손패가 항상 화면에 들어오는 가장 좁은 FOV를 계산한다 (모바일 와이드/태블릿 대응).
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFitter : MonoBehaviour
{
    public BoardLayout layout;
    public float margin = 1.04f;
    float lastAspect;

    void LateUpdate()
    {
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        if (Mathf.Abs(aspect - lastAspect) < 0.001f) return;
        lastAspect = aspect;
        var cam = GetComponent<Camera>();
        cam.orthographic = false;
        float t = 0.1f;
        foreach (var p in layout.FitPoints())
        {
            Vector3 v = transform.InverseTransformPoint(p);      // 카메라 로컬: x 오른쪽, y 위, z 앞
            if (v.z < 0.1f) continue;
            t = Mathf.Max(t, Mathf.Abs(v.y) / v.z, Mathf.Abs(v.x) / (v.z * aspect));
        }
        cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(t * margin) * Mathf.Rad2Deg, 20f, 80f);
    }
}
