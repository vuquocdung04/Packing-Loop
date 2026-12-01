using UnityEngine;

/// <summary>Nối màn chơi với GameTool (tab Game): Thắng / Thua / Chơi lại / Đi tới level.</summary>
public partial class MapGameController : IGameToolGame
{
    private bool _lost;

    public int Level => _level >= 0 ? _level + 1 : 0;
    public int LevelCount => levels.Count;
    public bool Ended => _won || _lost;

    private void OnEnable() => GameToolHooks.Game = this;

    private void UnregisterGameTool()
    {
        if (ReferenceEquals(GameToolHooks.Game, this)) GameToolHooks.Game = null;
    }

    public void Win()
    {
        if (Ended) return;
        _won = true;
        StartCoroutine(WinRoutine());
    }

    /// <summary>Thua (hiện chỉ có từ GameTool): khoá tap, hiện LoseBox; "Chơi lại" mất 1 tim như QuitLevelBox.</summary>
    public void Lose()
    {
        if (Ended) return;
        _lost = true;
        SetSpeedUp(false);

        int played = Level;
        PopupManager.Show<LoseBox>(box =>
        {
            box.Setup(played);
            Bind(box.btnTryAgain);
            Bind(box.btnBackToLobby);   // chưa có lobby → cũng chơi lại
        }).Forget();
    }

    private static void Bind(UnityEngine.UI.Button button)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.interactable = true;
        button.onClick.AddListener(() =>
        {
            button.interactable = false;   // tránh bấm 2 lần trong lúc màn chuyển đang che
            if (HeartManager.Instance != null) HeartManager.Instance.TryUseHeart();
            RestartCurrentLevel();
        });
    }

    public void Restart() => RestartCurrentLevel();

    public void GoToLevel(int level)
    {
        if (levels.Count == 0) return;
        s_restartLevel = Mathf.Clamp(level - 1, 0, levels.Count - 1);
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.ReloadScene()) return;
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }
}
