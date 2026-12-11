using UnityEngine;

[CreateAssetMenu(menuName = "Base/Game/Game Config", fileName = "GameConfigSO")]
public class GameConfigSO : ScriptableObject
{
    public const string RESOURCE_PATH = "GameConfigSO";

    private static GameConfigSO instance;

    public static GameConfigSO Instance
    {
        get
        {
            if (instance != null) return instance;

            instance = Resources.Load<GameConfigSO>(RESOURCE_PATH);

            if (instance == null)
            {
                Debug.LogWarning($"[GameConfigSO] Khong tim thay Resources/{RESOURCE_PATH}, dung gia tri mac dinh.");
                instance = CreateInstance<GameConfigSO>();
            }

            return instance;
        }
    }

    [Header("Application")]
    [SerializeField] private int targetFrameRate = 60;

    [Header("Testing")]
    [SerializeField] private bool testing;
    [SerializeField] private int levelTest = 1;
    [Tooltip("Editor: không hiện hướng dẫn (tay / lỗ tối / badge) ở level tutorial.")]
    [SerializeField] private bool skipTutorial;

    public int TargetFrameRate => Mathf.Max(30, targetFrameRate);

    public bool Testing
    {
        get
        {
#if UNITY_EDITOR
            return testing;
#else
            return false;
#endif
        }
    }

    public int LevelTest => Mathf.Max(1, levelTest);

    /// <summary>Bỏ qua hướng dẫn ở level tutorial (chỉ có tác dụng trong Editor).</summary>
    public bool SkipTutorial
    {
        get
        {
#if UNITY_EDITOR
            return skipTutorial;
#else
            return false;
#endif
        }
    }

    public int CurrentLevel => Testing ? LevelTest : UseProfile.Level;
}
