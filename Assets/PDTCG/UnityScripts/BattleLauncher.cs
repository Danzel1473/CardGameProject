using System;
using UnityEngine;

/// <summary>대전 씬 구성 요소를 한 번에 만들고(Launch), 정리한다(Cleanup).</summary>
public static class BattleLauncher
{
public static GameObject Launch(Camera cam, DigiCore.DeckList deck, DigiCore.DeckList opponent, Action onExit, GameObject template = null)
    {
        GameObject root;
        if (template != null)
        {
            // 씬의 템플릿(비활성)을 복제한다. 복제본도 비활성이므로 참조를 모두 연결한 뒤에 켠다.
            root = UnityEngine.Object.Instantiate(template);
            root.name = "Game";
        }
        else root = new GameObject("Game");

        var layout = Get<BoardLayout>(root);

        cam.orthographic = false;
        cam.nearClipPlane = 0.3f; cam.farClipPlane = 60f;
        cam.transform.position = layout.cameraPos;
        cam.transform.LookAt(layout.cameraLookAt);
        var fitter = cam.GetComponent<CameraFitter>();
        if (fitter == null) fitter = cam.gameObject.AddComponent<CameraFitter>();
        fitter.layout = layout;

        var board = Get<BoardView>(root); board.layout = layout;
        var queue = Get<PresentationQueue>(root);
        var game = Get<GameController>(root);
        var presenter = Get<BoardPresenter>(root);
        var fx = Get<FxPlayer>(root);
        var hud = Get<GameHud>(root);
        var input = Get<InputController>(root);

        presenter.board = board; presenter.hud = hud; presenter.fx = fx; presenter.cameraRoot = cam.transform; presenter.human = game.Human;
        fx.board = board; fx.hud = hud; fx.cam = cam;
        hud.game = game; hud.board = board; hud.cam = cam;
        game.Presentation = queue; game.Board = board; game.Presenter = presenter; game.Hud = hud;
        game.PlayerDeck = deck; game.OpponentDeck = opponent; game.OnExit = onExit;
        input.game = game; input.board = board; input.cam = cam; input.hud = hud;
        root.SetActive(true);
        hud.Build();
        return root;
    }

    // 대전 종료 후 카메라/전역 상태 원복
    public static void Cleanup(Camera cam)
    {
        var fitter = cam.GetComponent<CameraFitter>();
        if (fitter != null) UnityEngine.Object.Destroy(fitter);
        cam.fieldOfView = 60f;
        Time.timeScale = 1f;      // 히트 스톱 도중에 나가도 메뉴가 멈추지 않도록
        Anim.Skip = false;
    }


static T Get<T>(GameObject g) where T : Component
    {
        var c = g.GetComponent<T>();
        return c != null ? c : g.AddComponent<T>();
    }
}
