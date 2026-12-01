using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Style = GameToolUi.Style;

/// <summary>Tab Info: hiệu năng, thiết bị, ứng dụng, các manager của base đã có chưa. Copy báo cáo để gửi kèm bug.</summary>
public class GameToolInfoTab : IGameToolTab
{
    public string Title => "Info";
    public int Order => 0;

    public void Build(GameTool tool, Transform c)
    {
        GameToolUi.Section(c, "Hiệu năng");
        RectTransform card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "FPS (min 0.5s)", () => $"{Mathf.RoundToInt(tool.Fps)}  (min {Mathf.RoundToInt(tool.FpsMin)})",
            () => tool.Fps >= 50f ? GameToolUi.Good : tool.Fps >= 30f ? GameToolUi.Warn : GameToolUi.Bad);
        GameToolUi.Row(card, "Frame time", () => $"{tool.FrameMs:0.0} ms");
        GameToolUi.Row(card, "Target FPS / VSync", () => $"{Application.targetFrameRate} / {QualitySettings.vSyncCount}");
        GameToolUi.Row(card, "Bộ nhớ đã cấp (Unity)", () => Mb(Profiler.GetTotalAllocatedMemoryLong()));
        GameToolUi.Row(card, "Bộ nhớ dự trữ (Unity)", () => Mb(Profiler.GetTotalReservedMemoryLong()));
        GameToolUi.Row(card, "Mono heap (used/size)", () => $"{Mb(Profiler.GetMonoUsedSizeLong())} / {Mb(Profiler.GetMonoHeapSizeLong())}");
        GameToolUi.Row(card, "Graphics driver", () => Mb(Profiler.GetAllocatedMemoryForGraphicsDriver()));
        GameToolUi.Row(card, "Time scale", () => Time.timeScale.ToString("0.##", CultureInfo.InvariantCulture));
        GameToolUi.Row(card, "Thời gian chạy", () =>
        {
            int s = (int)Time.realtimeSinceStartup;
            return $"{s / 60}m{s % 60:00}s";
        });

        GameToolUi.Section(c, "Thiết bị");
        card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Model", () => SystemInfo.deviceModel);
        GameToolUi.Row(card, "OS", () => SystemInfo.operatingSystem);
        GameToolUi.Row(card, "CPU", () => $"{SystemInfo.processorType} x{SystemInfo.processorCount}");
        GameToolUi.Row(card, "RAM / VRAM", () => $"{SystemInfo.systemMemorySize} MB / {SystemInfo.graphicsMemorySize} MB");
        GameToolUi.Row(card, "GPU", () => SystemInfo.graphicsDeviceName);
        GameToolUi.Row(card, "Graphics API", () => SystemInfo.graphicsDeviceType.ToString());
        GameToolUi.Row(card, "Màn hình", () => $"{Screen.width}x{Screen.height} @{Screen.dpi:0}dpi");
        GameToolUi.Row(card, "Safe area", () => Screen.safeArea.ToString());
        GameToolUi.Row(card, "Pin", () => SystemInfo.batteryLevel < 0f ? "-" : $"{Mathf.RoundToInt(SystemInfo.batteryLevel * 100f)}% ({SystemInfo.batteryStatus})");

        GameToolUi.Section(c, "Ứng dụng");
        card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Bundle", () => Application.identifier);
        GameToolUi.Row(card, "Version", () => Application.version);
        GameToolUi.Row(card, "Unity", () => Application.unityVersion);
        GameToolUi.Row(card, "Platform", () => Application.platform.ToString());
        GameToolUi.Row(card, "Build", () => Debug.isDebugBuild ? "Development" : "Release");
        GameToolUi.Row(card, "Ngôn ngữ hệ thống", () => Application.systemLanguage.ToString());
        GameToolUi.Row(card, "Internet", InternetText, () => Application.internetReachability != NetworkReachability.NotReachable ? GameToolUi.Good : GameToolUi.Bad);
        GameToolUi.Row(card, "Scene", () => SceneManager.GetActiveScene().name);

        GameToolUi.Section(c, "Module");
        card = GameToolUi.CardBox(c);
        GameToolUi.RowState(card, "GameManager", () => GameManager.Instance != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "AudioManager", () => AudioManager.Instance != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "PopupManager", () => PopupManager.Instance != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "HeartManager", () => HeartManager.Instance != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "RewardManager", () => GameManager.Instance != null && GameManager.Instance.rewardManager != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "ToastManager", () => ToastManager.Instance != null, "CÓ", "KHÔNG");
        GameToolUi.RowState(card, "Màn chơi (IGameToolGame)", () => GameToolHooks.Game != null, "CÓ", "KHÔNG");

        GameToolUi.Buttons(c, ("Copy thông tin thiết bị", Style.Normal, () => GameTool.Copy(Report(tool))));
    }

    private static string Mb(long bytes) => bytes >= 1073741824L ? $"{bytes / 1073741824f:0.00} GB" : $"{bytes / 1048576f:0.0} MB";

    private static string InternetText()
    {
        switch (Application.internetReachability)
        {
            case NetworkReachability.ReachableViaLocalAreaNetwork: return "WIFI / LAN";
            case NetworkReachability.ReachableViaCarrierDataNetwork: return "4G / 5G";
            default: return "KHÔNG CÓ";
        }
    }

    private static string Report(GameTool tool)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Bundle: {Application.identifier} v{Application.version} ({(Debug.isDebugBuild ? "Development" : "Release")})");
        sb.AppendLine($"Unity: {Application.unityVersion} / {Application.platform}");
        sb.AppendLine($"Model: {SystemInfo.deviceModel}");
        sb.AppendLine($"OS: {SystemInfo.operatingSystem}");
        sb.AppendLine($"CPU: {SystemInfo.processorType} x{SystemInfo.processorCount}");
        sb.AppendLine($"RAM/VRAM: {SystemInfo.systemMemorySize} MB / {SystemInfo.graphicsMemorySize} MB");
        sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
        sb.AppendLine($"Screen: {Screen.width}x{Screen.height} @{Screen.dpi:0}dpi safe {Screen.safeArea}");
        sb.AppendLine($"FPS: {Mathf.RoundToInt(tool.Fps)} (min {Mathf.RoundToInt(tool.FpsMin)})");
        sb.AppendLine($"Memory: {Mb(Profiler.GetTotalAllocatedMemoryLong())} / {Mb(Profiler.GetTotalReservedMemoryLong())}");
        IGameToolGame game = GameToolHooks.Game;
        sb.AppendLine($"Level: {(game != null ? game.Level : UseProfile.Level)}  Scene: {SceneManager.GetActiveScene().name}");
        return sb.ToString();
    }
}
