using DigiCore;
using UnityEngine;

/// <summary>앱 흐름: 메인 메뉴 ⇄ (덱 선택 / 덱 편집) ⇄ 대전. 한 씬 안에서 화면만 전환한다.</summary>
public class AppRoot : MonoBehaviour
{
    public Camera cam;
    public GameObject battleTemplate;
    public RectTransform menuCanvas;
    public GameObject catalogRowPrefab, deckRowPrefab;   // 덱 편집 화면의 카드 행 프리팹. 비어 있으면 코드로 생성한다.    // 씬에 구워 둔 메뉴 캔버스(MenuCanvas). 비어 있으면 코드로 생성한다.   // 씬에 구워 둔 대전 보드(비활성). 대전마다 복제해서 쓴다.
    GameObject battle;
    MenuUi menu;

    void Start()
    {
        CardCatalogIO.LoadExternal();     // 외부 카드 JSON이 있으면 카탈로그에 반영 (덱 불러오기보다 먼저)
        PlayerProfile.Load();
        RectTransform canvas;
        if (menuCanvas != null) { UiKit.EnsureEventSystem(); canvas = menuCanvas; }
        else canvas = UiKit.CreateCanvas(transform, "MenuCanvas");
        menu = new MenuUi(this, canvas);
        menu.ShowMain();
    }

    public void StartBattle(DeckList deck)
    {
        if (battle != null) return;
        menu.HideAll();
        battle = BattleLauncher.Launch(cam, deck, PlayerProfile.Opponent(deck), ExitBattle, battleTemplate);
    }

    public void ExitBattle()
    {
        if (battle != null) Destroy(battle);
        battle = null;
        BattleLauncher.Cleanup(cam);
        menu.ShowMain();
    }
}
