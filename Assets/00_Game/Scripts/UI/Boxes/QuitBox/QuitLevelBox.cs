using UnityEngine.UI;

public enum QuitAction
{
    Leave,
    Restart,
}

public class QuitLevelBox : BaseBox, IPopupScale
{
    public Button btnLeave;
    public Button btnRestart;

    private QuitAction action = QuitAction.Restart;
    private UIPopupFeel feel;

    public void Setup(QuitAction quitAction) => action = quitAction;

    protected override void Init()
    {
        feel = GetComponent<UIPopupFeel>();
        if (btnRestart != null) btnRestart.onClick.AddListener(OnRestart);
    }

    protected override void InitState()
    {
        if (btnLeave != null) btnLeave.gameObject.SetActive(action == QuitAction.Leave);
        if (btnRestart != null)
        {
            btnRestart.gameObject.SetActive(action == QuitAction.Restart);
            btnRestart.interactable = true;
        }
        if (feel != null) feel.Play();
    }

    /// <summary>"Khởi động lại": mất 1 tim rồi chơi lại level hiện tại qua màn chuyển scene.</summary>
    private void OnRestart()
    {
        btnRestart.interactable = false;   // tránh bấm 2 lần trong lúc màn chuyển đang che
        if (HeartManager.Instance != null) HeartManager.Instance.TryUseHeart();
        MapGameController.RestartCurrentLevel();
    }
}
