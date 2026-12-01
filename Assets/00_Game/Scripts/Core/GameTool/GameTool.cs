using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Style = GameToolUi.Style;

/// <summary>
/// Tool cheat / debug trong game (port GameTool của DrinkPacking, bỏ phần SDK/Ads).
/// - Mở: bấm <see cref="ClicksToUnlock"/> lần vào nút có <see cref="GameToolTrigger"/> → nhập mật khẩu.
///   Mở khoá 1 lần dùng cả phiên. Editor: phím ` (backquote) mở thẳng.
/// - Tab = mọi class <see cref="IGameToolTab"/> (tự tìm bằng reflection, xếp theo Order).
/// - UI dựng hoàn toàn bằng code trên canvas Overlay riêng, sống qua các scene.
/// </summary>
public class GameTool : MonoBehaviour
{
    public const string DefaultPassword = "01";
    public const int ClicksToUnlock = 10;
    private const float ClickResetSeconds = 1.5f;
    private const float RefreshInterval = 0.25f;
    private const int SortingOrder = 32000;

    /// <summary>Đổi nguồn mật khẩu (vd remote config). Null / rỗng → <see cref="DefaultPassword"/>.</summary>
    public static Func<string> PasswordProvider;

    public static bool Unlocked { get; set; }
    public static GameTool Instance { get; private set; }

    private static int clickCount;
    private static float lastClick;

    private class Page
    {
        public RectTransform Root;
        public readonly List<Action> Binders = new();
    }

    private readonly List<IGameToolTab> tabs = new();
    private readonly Dictionary<int, Page> pages = new();
    private readonly List<Image> tabImages = new();
    private readonly List<Text> tabTexts = new();
    private readonly List<Canvas> hiddenCanvases = new();

    private Canvas canvas;
    private RectTransform root;
    private RectTransform panel;
    private RectTransform pageHost;
    private ScrollRect scroll;
    private Text subTitle;
    private Page currentPage;
    private int tab;
    private GameObject passwordPanel;
    private InputField passwordInput;
    private GameObject fab;
    private Text fabText;
    private Text fpsOverlay;

    private float refreshTimer;
    private float fpsTimer;
    private int fpsFrames;
    private float fpsMaxDelta;

    public float Fps { get; private set; }
    public float FpsMin { get; private set; }
    public float FrameMs { get; private set; }
    public bool IsOpen => panel != null && panel.gameObject.activeSelf;
    public Canvas Canvas => canvas;

    public static bool FabEnabled { get; set; }
    public static bool FpsOverlayEnabled { get; set; }
    public static bool GameUiHidden { get; private set; }
    public static float UiScale { get; private set; } = 1f;

    private static string Password
    {
        get
        {
            string p = PasswordProvider?.Invoke();
            return string.IsNullOrWhiteSpace(p) ? DefaultPassword : p.Trim();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        Instance = null;
        Unlocked = false;
        clickCount = 0;
        FabEnabled = false;
        FpsOverlayEnabled = false;
        GameUiHidden = false;
        UiScale = 1f;
    }

#if UNITY_EDITOR || GAMETOOL_QUICK
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitQuick()
    {
        Ensure();
#if GAMETOOL_QUICK
        // Bản build test: mở khoá sẵn + hiện nút nổi TOOL, khỏi bấm 10 lần / nhập mật khẩu.
        Unlocked = true;
        FabEnabled = true;
        Instance.UpdateFloating();
#endif
    }
#endif

    // ================= API =================

    /// <summary>Gọi từ nút kích hoạt (GameToolTrigger): đủ 10 lần → hỏi mật khẩu; đã mở khoá → mở luôn.</summary>
    public static void Click()
    {
        Ensure();

        if (Unlocked)
        {
            Instance.Open();
            return;
        }

        if (Time.unscaledTime - lastClick > ClickResetSeconds) clickCount = 0;
        lastClick = Time.unscaledTime;

        if (++clickCount < ClicksToUnlock) return;

        clickCount = 0;
        Instance.ShowPassword(true);
    }

    /// <summary>Mở thẳng (bỏ qua mật khẩu) — dùng cho build test / editor.</summary>
    public static void OpenDirect()
    {
        Ensure();
        Unlocked = true;
        Instance.Open();
    }

    public static void Toast(string message)
    {
        if (ToastManager.Instance != null) ToastManager.Instance.ShowToast(message);
        else Debug.Log("[GameTool] " + message);
    }

    public static void Copy(string text)
    {
        GUIUtility.systemCopyBuffer = text;
        Toast("Đã copy");
    }

    private static void Ensure()
    {
        if (Instance != null) return;

        var go = new GameObject("GameTool");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<GameTool>();
    }

    public void Open()
    {
        if (panel == null) BuildPanel();

        ShowPassword(false);
        panel.gameObject.SetActive(true);
        panel.localScale = Vector3.one * UiScale;
        EnsureEventSystem();
        ShowTab(tab);
        UpdateFloating();
    }

    public void Close()
    {
        if (panel != null) panel.gameObject.SetActive(false);
    }

    /// <summary>Khoá tool lại: lần sau phải bấm 10 lần + mật khẩu.</summary>
    public void Lock()
    {
        Unlocked = false;
        FabEnabled = false;
        FpsOverlayEnabled = false;
        UpdateFloating();
        Close();
    }

    /// <summary>Dựng lại tab đang mở (sau khi đổi bộ lọc / dữ liệu).</summary>
    public void Rebuild(bool keepScroll = true)
    {
        float y = scroll != null ? scroll.verticalNormalizedPosition : 1f;

        if (pages.TryGetValue(tab, out Page old))
        {
            old.Root.gameObject.SetActive(false);
            Destroy(old.Root.gameObject);
            pages.Remove(tab);
        }

        foreach (Page p in pages.Values) p.Root.gameObject.SetActive(false);

        var page = new Page { Root = GameToolUi.Node("Page " + tabs[tab].Title, pageHost) };
        GameToolUi.VBox(page.Root, 10f);
        pages[tab] = page;
        currentPage = page;

        GameToolUi.Binders = page.Binders;
        try
        {
            tabs[tab].Build(this, page.Root);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        GameToolUi.Binders = null;

        RefreshNow();
        LayoutRebuilder.ForceRebuildLayoutImmediate(pageHost);
        scroll.verticalNormalizedPosition = keepScroll ? y : 1f;
    }

    /// <summary>Cập nhật ngay các giá trị động của tab đang mở.</summary>
    public void RefreshNow()
    {
        if (subTitle != null)
            subTitle.text = $"v{Application.version} · {SceneManager.GetActiveScene().name} · {Mathf.RoundToInt(Fps)} FPS";

        if (currentPage == null) return;

        foreach (Action binder in currentPage.Binders)
        {
            try { binder(); }
            catch (Exception) { /* giá trị chưa sẵn (vd manager chưa có) → bỏ qua */ }
        }
    }

    public void LoadScene(string scene)
    {
        Time.timeScale = 1f;
        Close();

        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.LoadScene(scene)) return;
        SceneManager.LoadScene(scene);
    }

    public void ReloadScene() => LoadScene(SceneManager.GetActiveScene().name);

    public void SetUiScale(float value)
    {
        UiScale = Mathf.Clamp(Mathf.Round(value * 10f) / 10f, 0.6f, 1.2f);
        if (panel != null) panel.localScale = Vector3.one * UiScale;
        RefreshNow();
    }

    public void SetFloating(bool fabOn, bool fpsOn)
    {
        FabEnabled = fabOn;
        FpsOverlayEnabled = fpsOn;
        UpdateFloating();
    }

    /// <summary>Ẩn / hiện mọi canvas gốc của game (trừ tool) — để quay video.</summary>
    public void SetGameUiHidden(bool hidden)
    {
        GameUiHidden = hidden;
        ApplyGameUiHidden();

        // Nút kích hoạt (trong UI game) cũng bị ẩn → bật nút nổi để còn mở lại tool.
        if (hidden && !FabEnabled) SetFloating(true, FpsOverlayEnabled);
    }

    // ================= VÒNG ĐỜI =================

    private void Awake()
    {
        Instance = this;
        LoadTabs();
        BuildCanvas();
        BuildFab();
        BuildFpsOverlay();
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fpsFrames++;
        fpsTimer += dt;
        fpsMaxDelta = Mathf.Max(fpsMaxDelta, dt);

        if (fpsTimer >= 0.5f)
        {
            Fps = fpsFrames / fpsTimer;
            FpsMin = fpsMaxDelta > 0f ? 1f / fpsMaxDelta : Fps;
            FrameMs = fpsTimer / fpsFrames * 1000f;
            fpsFrames = 0;
            fpsTimer = 0f;
            fpsMaxDelta = 0f;
            UpdateFloating();
        }

#if UNITY_EDITOR
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.backquoteKey.wasPressedThisFrame)
        {
            if (IsOpen) Close();
            else OpenDirect();
        }
#endif

        if (!IsOpen) return;

        refreshTimer -= dt;
        if (refreshTimer > 0f) return;

        refreshTimer = RefreshInterval;
        RefreshNow();
    }

    private void OnSceneChanged(Scene from, Scene to)
    {
        // Trang cũ có thể giữ tham chiếu object của scene trước → dựng lại.
        foreach (Page p in pages.Values)
            if (p.Root != null) Destroy(p.Root.gameObject);

        pages.Clear();
        currentPage = null;
        hiddenCanvases.Clear();
        ApplyGameUiHidden();

        if (IsOpen) ShowTab(tab);
    }

    private void LoadTabs()
    {
        foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch { continue; }

            foreach (Type type in types)
            {
                if (type.IsAbstract || type.IsInterface || !typeof(IGameToolTab).IsAssignableFrom(type)) continue;
                if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                tabs.Add((IGameToolTab)Activator.CreateInstance(type));
            }
        }

        tabs.Sort((a, b) => a.Order.CompareTo(b.Order));
    }

    // ================= DỰNG UI =================

    private void BuildCanvas()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0f;

        gameObject.AddComponent<GraphicRaycaster>();
        gameObject.layer = 5;
        root = (RectTransform)transform;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;

        var es = new GameObject("EventSystem (GameTool)", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(es);
    }

    private void BuildFab()
    {
        RectTransform rt = GameToolUi.Node("GameToolFab", root);
        rt.sizeDelta = new Vector2(170f, 120f);
        GameToolUi.Bg(rt, new Color(0.08f, 0.09f, 0.12f, 0.88f), 1.2f);
        fabText = GameToolUi.Label(rt, "TOOL", 36, GameToolUi.AccentSoft, TextAnchor.MiddleCenter);
        GameToolUi.Stretch(fabText.rectTransform);
        var f = rt.gameObject.AddComponent<GameToolFab>();
        f.Clicked = () => { if (IsOpen) Close(); else Open(); };
        fab = rt.gameObject;
        fab.SetActive(false);
    }

    private void BuildFpsOverlay()
    {
        RectTransform rt = GameToolUi.Node("GameToolFps", root);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f, -8f);
        rt.sizeDelta = new Vector2(420f, 44f);
        fpsOverlay = GameToolUi.Label(rt, "", 26, GameToolUi.Good);
        GameToolUi.Stretch(fpsOverlay.rectTransform);
        var shadow = fpsOverlay.gameObject.AddComponent<Outline>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        fpsOverlay.gameObject.SetActive(false);
    }

    private void UpdateFloating()
    {
        if (fab != null)
        {
            bool show = FabEnabled;
            if (fab.activeSelf != show) fab.SetActive(show);
            if (show) fabText.text = $"TOOL\n<size=22>{Mathf.RoundToInt(Fps)} fps</size>";
        }

        if (fpsOverlay != null)
        {
            bool show = FpsOverlayEnabled;
            if (fpsOverlay.gameObject.activeSelf != show) fpsOverlay.gameObject.SetActive(show);
            if (show) fpsOverlay.text = $"{Mathf.RoundToInt(Fps)} FPS  {Profiler.GetTotalAllocatedMemoryLong() / 1048576f:0} MB";
        }
    }

    private void BuildPanel()
    {
        panel = GameToolUi.Node("GameToolPanel", root);
        GameToolUi.Stretch(panel, 22f, 22f, 30f, 30f);
        GameToolUi.Bg(panel, GameToolUi.Panel, 0.8f);
        VerticalLayoutGroup v = GameToolUi.VBox(panel, 14f, new RectOffset(28, 28, 30, 24));
        v.childForceExpandHeight = false;

        // Header: tiêu đề + nút thu nhỏ
        RectTransform head = GameToolUi.Node("Header", panel);
        GameToolUi.HBox(head, 16f).childAlignment = TextAnchor.UpperLeft;
        GameToolUi.Layout(head, 110f);
        RectTransform titles = GameToolUi.Node("Titles", head);
        GameToolUi.VBox(titles, 4f);
        GameToolUi.Layout(titles, -1f, 1f);
        Text title = GameToolUi.Label(titles, "GAME TOOL", GameToolUi.SizeTitle, GameToolUi.White);
        GameToolUi.Layout(title, 60f);
        subTitle = GameToolUi.Label(titles, "", GameToolUi.SizeSub, GameToolUi.Muted);
        GameToolUi.Layout(subTitle, 36f);
        Button close = GameToolUi.Button(head, "–", Style.Normal, Close);
        GameToolUi.Layout(close, 96f, -1f, 110f, 96f);

        // Tabs (tối đa 6 / hàng)
        const int PerRow = 6;
        RectTransform row = null;
        for (int i = 0; i < tabs.Count; i++)
        {
            if (i % PerRow == 0)
            {
                row = GameToolUi.Node("Tabs", panel);
                GameToolUi.HBox(row, 10f).childForceExpandWidth = true;
                GameToolUi.Layout(row, 96f);
            }

            int index = i;
            Button b = GameToolUi.Button(row, tabs[i].Title, Style.Normal, () => ShowTab(index));
            GameToolUi.Layout(b, 96f, 1f, 10f, 96f);
            tabImages.Add(b.GetComponent<Image>());
            Text t = b.GetComponentInChildren<Text>();
            t.fontSize = GameToolUi.SizeTab;
            tabTexts.Add(t);
        }

        RectTransform body = GameToolUi.Node("Body", panel);
        GameToolUi.Layout(body, 200f).flexibleHeight = 1f;
        scroll = GameToolUi.Scroll(body, out pageHost);

        fab.transform.SetAsLastSibling();
        fpsOverlay.transform.parent.SetAsLastSibling();
    }

    private void ShowTab(int index)
    {
        if (tabs.Count == 0) return;

        tab = Mathf.Clamp(index, 0, tabs.Count - 1);

        for (int i = 0; i < tabImages.Count; i++)
        {
            tabImages[i].color = i == tab ? GameToolUi.Accent : GameToolUi.Chip;
            tabTexts[i].color = i == tab ? GameToolUi.White : GameToolUi.Muted;
        }

        if (!pages.TryGetValue(tab, out Page page))
        {
            Rebuild(false);
            return;
        }

        foreach (Page p in pages.Values) p.Root.gameObject.SetActive(p == page);

        currentPage = page;
        RefreshNow();
        LayoutRebuilder.ForceRebuildLayoutImmediate(pageHost);
        scroll.verticalNormalizedPosition = 1f;
    }

    // ================= MẬT KHẨU =================

    private void ShowPassword(bool show)
    {
        if (show && passwordPanel == null) BuildPassword();
        if (passwordPanel == null) return;

        passwordInput.text = string.Empty;
        passwordPanel.SetActive(show);
        if (!show) return;

        EnsureEventSystem();
        passwordPanel.transform.SetAsLastSibling();
        passwordInput.ActivateInputField();
    }

    private void BuildPassword()
    {
        RectTransform dim = GameToolUi.Node("GameToolPassword", root);
        GameToolUi.Stretch(dim);
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform card = GameToolUi.Node("Card", dim);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(820f, 470f);
        GameToolUi.Bg(card, GameToolUi.Panel, 0.8f);
        GameToolUi.VBox(card, 20f, new RectOffset(40, 40, 40, 40));

        Text title = GameToolUi.Label(card, "GAME TOOL", GameToolUi.SizeTitle, GameToolUi.White, TextAnchor.MiddleCenter);
        GameToolUi.Layout(title, 70f);
        GameToolUi.Hint(card, "Nhập mật khẩu để mở tool.");
        passwordInput = GameToolUi.Input(card, "", -1f, InputField.ContentType.Password, "Mật khẩu");
        GameToolUi.Buttons(card, ("Đóng", Style.Normal, () => ShowPassword(false)), ("Mở", Style.Primary, SubmitPassword));

        passwordPanel = dim.gameObject;
        passwordPanel.SetActive(false);
    }

    private void SubmitPassword()
    {
        if (passwordInput.text.Trim() != Password)
        {
            passwordInput.text = string.Empty;
            Toast("Sai mật khẩu");
            return;
        }

        Unlocked = true;
        ShowPassword(false);
        Open();
    }

    // ================= ẨN UI GAME =================

    private void ApplyGameUiHidden()
    {
        if (!GameUiHidden)
        {
            foreach (Canvas c in hiddenCanvases)
                if (c != null) c.enabled = true;

            hiddenCanvases.Clear();
            return;
        }

        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == canvas || !c.isRootCanvas || !c.enabled) continue;
            if (c.renderMode == RenderMode.WorldSpace) continue;   // chữ / biển 3D trong scene giữ nguyên
            c.enabled = false;
            hiddenCanvases.Add(c);
        }
    }
}
