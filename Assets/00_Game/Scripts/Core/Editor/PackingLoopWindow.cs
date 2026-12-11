using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Window "Packing Loop": GameConfig (level test, bỏ qua tutorial) + test popup Win / Lose.
/// - Set: ghi level vào GameConfig (bật Testing) → lần Play sau vào đúng level đó.
/// - Play: Set rồi vào Play luôn (đang Play thì chuyển sang level đó).
/// </summary>
public class PackingLoopWindow : OdinEditorWindow
{
    private const string GameScene = "Assets/00_Game/Scenes/GamePlayScene.unity";
    private const string LevelDir = "Assets/00_Game/Data/Levels";
    private const float Row = 24f;
    private const float BtnW = 64f;

    private static readonly Color Blue = new(0.55f, 0.8f, 1f);
    private static readonly Color Green = new(0.45f, 0.9f, 0.5f);
    private static readonly Color Red = new(1f, 0.5f, 0.5f);
    private static readonly Color Orange = new(1f, 0.65f, 0.35f);

    [MenuItem("Packing Loop/Packing Loop Window", priority = 0)]
    private static void Open()
    {
        var w = GetWindow<PackingLoopWindow>();
        w.titleContent = new GUIContent("Packing Loop");
        w.minSize = new Vector2(360, 240);
    }

    private GameConfigSO _config;
    private SerializedObject _so;
    private int _level = 1;

    protected override void OnEnable()
    {
        base.OnEnable();
        Locate();
        if (_config != null) _level = Mathf.Max(1, _config.LevelTest);
    }

    private void Locate()
    {
        _config = Resources.Load<GameConfigSO>(GameConfigSO.RESOURCE_PATH);
        if (_config == null)
        {
            string guid = AssetDatabase.FindAssets("t:GameConfigSO").FirstOrDefault();
            if (guid != null) _config = AssetDatabase.LoadAssetAtPath<GameConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
        }
        _so = _config != null ? new SerializedObject(_config) : null;
    }

    [OnInspectorGUI]
    private void Draw()
    {
        if (_config == null || _so == null)
        {
            SirenixEditorGUI.ErrorMessageBox("Không tìm thấy GameConfigSO (Resources/GameConfigSO).");
            if (GUILayout.Button("Tìm lại", GUILayout.Height(Row))) Locate();
            return;
        }
        _so.Update();
        List<string> names = LevelNames();

        DrawConfig(names);
        GUILayout.Space(4);
        DrawLevel(names);
        GUILayout.Space(4);
        DrawPopup();
    }

    // ================= GAME CONFIG =================

    private void DrawConfig(List<string> names)
    {
        Header("Game Config", null);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField(_config, typeof(GameConfigSO), false);

        GUILayout.BeginHorizontal();
        bool testing = Prop("testing").boolValue;
        bool t = EditorGUILayout.ToggleLeft("Dùng level test", testing, GUILayout.Width(120));
        if (t != testing) SetProp(() => Prop("testing").boolValue = t);
        int lt = Mathf.Max(1, Prop("levelTest").intValue);
        GUILayout.Label(testing ? $"▶ Play vào: Level {lt} — {NameAt(names, lt)}" : "▶ Play vào: 'Level bắt đầu' của MapGame",
            EditorStyles.miniLabel);
        GUILayout.EndHorizontal();
        SirenixEditorGUI.EndBox();
    }

    // ================= LEVEL =================

    private void DrawLevel(List<string> names)
    {
        Header("Level", $"{names.Count} level");

        GUILayout.BeginHorizontal();
        GUILayout.Label("Level", GUILayout.Width(38), GUILayout.Height(Row));
        _level = Mathf.Clamp(EditorGUILayout.IntField(_level, GUILayout.Width(44), GUILayout.Height(Row - 4)), 1, Mathf.Max(1, names.Count));
        GUILayout.Label(NameAt(names, _level), EditorStyles.miniLabel, GUILayout.Height(Row), GUILayout.MinWidth(60));
        GUILayout.FlexibleSpace();
        if (Btn("Set", Blue, "Ghi level vào GameConfig. Lần vào Play mode sau sẽ ra đúng level này.")) SetLevel();
        if (Btn("Play", Green, "Set rồi vào Play mode luôn. Đang Play thì chuyển ngay sang level này.")) PlayLevel();
        GUILayout.EndHorizontal();

        bool skip = Prop("skipTutorial").boolValue;
        GUI.color = skip ? Orange : Color.white;
        var label = new GUIContent(skip ? "Bỏ qua tutorial: BẬT" : "Bỏ qua tutorial: TẮT",
            "Bật: level tutorial chơi như level thường (không tay / lỗ tối / badge). Áp dụng khi load level.");
        if (GUILayout.Button(label, GUILayout.Height(Row))) SetProp(() => Prop("skipTutorial").boolValue = !skip);
        GUI.color = Color.white;
        SirenixEditorGUI.EndBox();
    }

    private void SetLevel()
    {
        SetProp(() =>
        {
            Prop("testing").boolValue = true;
            Prop("levelTest").intValue = _level;
        });
        ShowNotification(new GUIContent($"Set Level {_level}"), 1f);
    }

    private void PlayLevel()
    {
        SetLevel();
        if (Application.isPlaying)
        {
            var mg = Object.FindFirstObjectByType<MapGameController>();
            if (mg != null) mg.GoToLevel(_level);
            return;
        }
        if (!EnsureGameScene()) return;
        EditorApplication.EnterPlaymode();
    }

    // ================= POPUP =================

    private void DrawPopup()
    {
        bool playing = Application.isPlaying;
        Header("Popup", playing ? null : "chỉ trong Play mode");
        using (new EditorGUI.DisabledScope(!playing))
        {
            GUILayout.BeginHorizontal();
            GUI.color = Green;
            if (GUILayout.Button("Show Win", GUILayout.Height(Row + 4))) ShowWin();
            GUI.color = Red;
            if (GUILayout.Button("Show Lose", GUILayout.Height(Row + 4))) ShowLose();
            GUI.color = Color.white;
            GUILayout.EndHorizontal();
        }
        SirenixEditorGUI.EndBox();
    }

    private static void ShowWin()
    {
        var mg = Object.FindFirstObjectByType<MapGameController>();
        if (mg != null && !mg.Ended) { mg.Win(); return; }
        PopupManager.Show<WinBox>(box => box.Setup(40, mg != null ? mg.Level : 1)).Forget();
    }

    private static void ShowLose()
    {
        var mg = Object.FindFirstObjectByType<MapGameController>();
        if (mg != null && !mg.Ended) { mg.Lose(); return; }
        PopupManager.Show<LoseBox>(box => box.Setup(mg != null ? mg.Level : 1)).Forget();
    }

    // ================= HỖ TRỢ =================

    /// <summary>Mở box có header (tiêu đề trái, ghi chú phải). Đóng bằng SirenixEditorGUI.EndBox().</summary>
    private static void Header(string title, string note)
    {
        SirenixEditorGUI.BeginBox();
        SirenixEditorGUI.BeginBoxHeader();
        GUILayout.Label(title, EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (!string.IsNullOrEmpty(note)) GUILayout.Label(note, EditorStyles.miniLabel);
        SirenixEditorGUI.EndBoxHeader();
    }

    private static bool Btn(string text, Color color, string tip)
    {
        GUI.color = color;
        bool click = GUILayout.Button(new GUIContent(text, tip), GUILayout.Width(BtnW), GUILayout.Height(Row));
        GUI.color = Color.white;
        return click;
    }

    private SerializedProperty Prop(string name) => _so.FindProperty(name);

    private void SetProp(System.Action change)
    {
        _so.Update();
        change();
        _so.ApplyModifiedProperties();   // có Undo
        EditorUtility.SetDirty(_config);
        AssetDatabase.SaveAssetIfDirty(_config);
    }

    private static string NameAt(List<string> names, int level)
    {
        int i = level - 1;
        return i >= 0 && i < names.Count ? names[i] : "(không có)";
    }

    /// <summary>Tên level theo thứ tự MapGame.levels trong scene đang mở; không có scene game → các file JSON trong thư mục level.</summary>
    private static List<string> LevelNames()
    {
        var mg = Object.FindFirstObjectByType<MapGameController>(FindObjectsInactive.Include);
        if (mg != null)
        {
            SerializedProperty lv = new SerializedObject(mg).FindProperty("levels");
            var names = new List<string>();
            for (int i = 0; i < lv.arraySize; i++)
            {
                Object o = lv.GetArrayElementAtIndex(i).objectReferenceValue;
                names.Add(o != null ? o.name : "(trống)");
            }
            return names;
        }
        if (!Directory.Exists(LevelDir)) return new List<string>();
        return Directory.GetFiles(LevelDir, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToList();
    }

    /// <summary>Scene đang mở không có MapGame → hỏi lưu rồi mở GamePlayScene.</summary>
    private static bool EnsureGameScene()
    {
        if (Object.FindFirstObjectByType<MapGameController>(FindObjectsInactive.Include) != null) return true;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        EditorSceneManager.OpenScene(GameScene);
        return true;
    }
}
