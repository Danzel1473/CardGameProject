using TMPro;
using UnityEngine;

/// <summary>
/// 빈 씬에 빈 GameObject를 만들고 이 컴포넌트 하나만 붙이면 앱 전체(메인 메뉴 → 덱 편집 → 대전)가 생성된다.
/// 입력은 PointerInput이 새 Input System / 기존 Input Manager 모두 처리한다.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    [Tooltip("한글 TMP 폰트 에셋 (예: HANCOM GOTHIC BOLD SDF). Resources 폴더 밖에 있어도 여기에 끌어다 놓으면 된다.")]
    public TMP_FontAsset koreanFont;

    [Tooltip("씬에 구워 둔 대전 보드(Game_Template, 비활성). 대전마다 복제해서 쓴다. 비워 두면 기존처럼 코드로 생성한다.")]
    public GameObject battleTemplate;

    [Tooltip("씬에 구워 둔 메뉴 캔버스(MenuCanvas). 비워 두면 기존처럼 코드로 생성한다.")]
    public RectTransform menuCanvas;

    [Tooltip("덱 편집 화면의 카드 행 프리팹 (카탈로그 행 / 덱 행). 비워 두면 기존처럼 코드로 생성한다.")]
    public GameObject catalogRowPrefab, deckRowPrefab;

    void Awake()
    {
        KoreanFont.Override = koreanFont;

        var cam = Camera.main;
        if (cam == null)
        {
            var cg = new GameObject("Main Camera", typeof(Camera));
            cg.tag = "MainCamera";
            cam = cg.GetComponent<Camera>();
        }
        cam.orthographic = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);

        var app = new GameObject("App").AddComponent<AppRoot>();
        app.cam = cam;
        if (battleTemplate != null) battleTemplate.SetActive(false);   // 실수로 켜져 있어도 원본이 직접 실행되지 않게
        app.battleTemplate = battleTemplate;
        app.menuCanvas = menuCanvas;
        app.catalogRowPrefab = catalogRowPrefab;
        app.deckRowPrefab = deckRowPrefab;
    }
}
