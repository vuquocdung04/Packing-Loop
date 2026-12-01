using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Style = GameToolUi.Style;

/// <summary>Tab Tools: scene, hiển thị (ẩn UI quay video, nút nổi, FPS góc màn hình, cỡ giao diện, target FPS), tiện ích, khoá tool.</summary>
public class GameToolToolsTab : IGameToolTab
{
    public string Title => "Tools";
    public int Order => 40;

    public void Build(GameTool tool, Transform c)
    {
        // ---------- Scene ----------
        GameToolUi.Section(c, "Scene");
        GameToolUi.Buttons(c, ("Tải lại scene", Style.Normal, tool.ReloadScene));

        RectTransform row = null;
        int count = SceneManager.sceneCountInBuildSettings;
        for (int i = 0; i < count; i++)
        {
            if (i % 3 == 0)
            {
                row = GameToolUi.Node("Scenes", c);
                GameToolUi.HBox(row, 12f).childForceExpandWidth = true;
                GameToolUi.Layout(row, GameToolUi.ButtonHeight);
            }

            string scene = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            Button b = GameToolUi.Button(row, scene, Style.Normal, () => tool.LoadScene(scene));
            b.GetComponentInChildren<Text>().fontSize = GameToolUi.SizeHint;
            Image img = b.GetComponent<Image>();
            GameToolUi.Bind(() => img.color = SceneManager.GetActiveScene().name == scene ? GameToolUi.Accent : GameToolUi.Chip);
        }

        // ---------- Hiển thị ----------
        GameToolUi.Section(c, "Hiển thị");
        GameToolUi.Toggle(c, "Ẩn UI game (quay video)", () => GameTool.GameUiHidden, tool.SetGameUiHidden);
        GameToolUi.Toggle(c, "Nút nổi TOOL", () => GameTool.FabEnabled, v => tool.SetFloating(v, GameTool.FpsOverlayEnabled));
        GameToolUi.Toggle(c, "FPS / RAM góc màn hình", () => GameTool.FpsOverlayEnabled, v => tool.SetFloating(GameTool.FabEnabled, v));
        GameToolUi.Hint(c, "Ẩn UI game: tắt mọi canvas của game (trừ tool). Mở tool bằng nút nổi TOOL để bật lại.");

        RectTransform scaleRow = GameToolUi.Node("Scale", c);
        GameToolUi.HBox(scaleRow, 12f, new RectOffset(6, 0, 8, 8));
        GameToolUi.Layout(scaleRow, 100f);
        Text scaleLabel = GameToolUi.Label(scaleRow, "", GameToolUi.SizeRow + 1, GameToolUi.White);
        GameToolUi.Layout(scaleLabel, -1f, 1f);
        GameToolUi.Bind(() => scaleLabel.text = $"Cỡ giao diện tool: {Mathf.RoundToInt(GameTool.UiScale * 100f)}%");
        Small(scaleRow, "–", () => tool.SetUiScale(GameTool.UiScale - 0.1f));
        Small(scaleRow, "+", () => tool.SetUiScale(GameTool.UiScale + 0.1f));

        RectTransform fpsRow = GameToolUi.Node("TargetFps", c);
        GameToolUi.HBox(fpsRow, 12f, new RectOffset(6, 0, 8, 8));
        GameToolUi.Layout(fpsRow, 100f);
        Text fpsLabel = GameToolUi.Label(fpsRow, "Target FPS", GameToolUi.SizeRow + 1, GameToolUi.White);
        GameToolUi.Layout(fpsLabel, -1f, 1f);

        foreach (int target in new[] { 30, 60, 120 })
        {
            int t = target;
            Button b = Small(fpsRow, t.ToString(), () =>
            {
                Application.targetFrameRate = t;
                tool.RefreshNow();
            });
            Image img = b.GetComponent<Image>();
            GameToolUi.Bind(() => img.color = Application.targetFrameRate == t ? GameToolUi.Accent : GameToolUi.Chip);
        }

        // ---------- Tiện ích ----------
        GameToolUi.Section(c, "Tiện ích");
        GameToolUi.Buttons(c, ("Chụp màn hình (lưu persistentDataPath)", Style.Normal, () => Screenshot(tool)));
        GameToolUi.Buttons(c, ("Copy đường dẫn persistentDataPath", Style.Normal, () => GameTool.Copy(Application.persistentDataPath)));
        GameToolUi.Buttons(c, ("Giải phóng bộ nhớ", Style.Normal, () =>
        {
            Resources.UnloadUnusedAssets();
            GC.Collect();
            GameTool.Toast("Đã giải phóng");
        }));

        // ---------- Khoá ----------
        GameToolUi.Section(c, "Dev mode");
        GameToolUi.Buttons(c, ("Khoá tool", Style.Danger, () =>
        {
            tool.SetGameUiHidden(false);
            tool.Lock();
        }));
        GameToolUi.Hint(c, $"Khoá lại tool, tắt nút nổi TOOL và FPS góc màn hình. Mở lại phải bấm {GameTool.ClicksToUnlock} lần + nhập mật khẩu.");
    }

    private static Button Small(Transform parent, string text, UnityEngine.Events.UnityAction action)
    {
        Button b = GameToolUi.Button(parent, text, Style.Normal, action);
        GameToolUi.Layout(b, GameToolUi.ButtonHeight, -1f, 130f, GameToolUi.ButtonHeight);
        return b;
    }

    private static void Screenshot(GameTool tool)
    {
        string file = $"gametool_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        string path = Application.isMobilePlatform ? file : Path.Combine(Application.persistentDataPath, file);
        tool.Close();
        ScreenCapture.CaptureScreenshot(path);
        GameTool.Toast("Đã chụp " + file);
    }
}
