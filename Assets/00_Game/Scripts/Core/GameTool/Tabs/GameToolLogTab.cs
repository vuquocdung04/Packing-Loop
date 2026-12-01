using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Style = GameToolUi.Style;

/// <summary>Tab Log: xem log Unity ngay trên máy — lọc Log/Warn/Error, tìm, gộp trùng, tạm dừng, copy, lưu file.</summary>
public class GameToolLogTab : IGameToolTab
{
    private const int Shown = 60;
    private const int MaxChars = 220;

    private bool showInfo = true;
    private bool showWarn = true;
    private bool showError = true;
    private bool collapse;
    private string query = "";

    public string Title => "Log";
    public int Order => 10;

    public void Build(GameTool tool, Transform c)
    {
        RectTransform filters = GameToolUi.Node("Filters", c);
        GameToolUi.HBox(filters, 12f).childForceExpandWidth = true;
        GameToolUi.Layout(filters, GameToolUi.ButtonHeight);
        Filter(tool, filters, () => showInfo, v => showInfo = v, () => $"Log {GameToolLog.LogCount}", GameToolUi.White);
        Filter(tool, filters, () => showWarn, v => showWarn = v, () => $"Warn {GameToolLog.WarnCount}", GameToolUi.Warn);
        Filter(tool, filters, () => showError, v => showError = v, () => $"Error {GameToolLog.ErrorCount}", GameToolUi.Bad);

        RectTransform search = GameToolUi.Node("Search", c);
        GameToolUi.HBox(search, 12f);
        GameToolUi.Layout(search, 100f);
        InputField input = GameToolUi.Input(search, query, -1f, InputField.ContentType.Standard, "Tìm trong log...");
        input.onEndEdit.AddListener(s =>
        {
            query = s ?? "";
            tool.Rebuild();
        });
        Button clear = GameToolUi.Button(search, "Xoá", Style.Danger, () =>
        {
            GameToolLog.Clear();
            tool.Rebuild();
        });
        GameToolUi.Layout(clear, GameToolUi.ButtonHeight, -1f, 170f, GameToolUi.ButtonHeight);

        RectTransform row = GameToolUi.Node("Actions", c);
        GameToolUi.HBox(row, 12f).childForceExpandWidth = true;
        GameToolUi.Layout(row, GameToolUi.ButtonHeight);
        Filter(tool, row, () => collapse, v => collapse = v, () => "Gộp", GameToolUi.White);
        Filter(tool, row, () => GameToolLog.Paused, v => GameToolLog.Paused = v, () => "Tạm dừng", GameToolUi.White);
        GameToolUi.Button(row, "Copy", Style.Normal, () => GameTool.Copy(Text(int.MaxValue, int.MaxValue)));
        GameToolUi.Button(row, "Lưu", Style.Normal, Save);

        RectTransform box = GameToolUi.Node("LogBox", c);
        GameToolUi.Bg(box, GameToolUi.ChipOff, 1.2f);
        GameToolUi.VBox(box, 0f, new RectOffset(22, 22, 18, 18));
        GameToolUi.Layout(box, 700f);
        Text text = GameToolUi.Label(box, "", 22, GameToolUi.Fg, TextAnchor.UpperLeft);

        int version = -1;
        GameToolUi.Bind(() =>
        {
            if (version == GameToolLog.Version) return;
            version = GameToolLog.Version;
            text.text = Text(Shown, MaxChars);
        });
    }

    private static void Filter(GameTool tool, Transform parent, Func<bool> isOn, Action<bool> set, Func<string> label, Color onColor)
    {
        Button b = GameToolUi.Button(parent, "", Style.Normal, () =>
        {
            set(!isOn());
            tool.Rebuild();
        });
        Image img = b.GetComponent<Image>();
        Text t = b.GetComponentInChildren<Text>();

        GameToolUi.Bind(() =>
        {
            bool on = isOn();
            img.color = on ? GameToolUi.Chip : GameToolUi.ChipOff;
            t.color = on ? onColor : GameToolUi.Muted;
            t.text = label();
        });
    }

    private bool Visible(GameToolLog.Entry e)
    {
        bool typeOk = e.Type == LogType.Log ? showInfo : e.Type == LogType.Warning ? showWarn : showError;
        return typeOk && (string.IsNullOrEmpty(query) || e.Message.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// <summary>maxChars = int.MaxValue → bản đầy đủ (kèm stack lỗi, không rich text) để copy / lưu.</summary>
    private string Text(int maxLines, int maxChars)
    {
        IReadOnlyList<GameToolLog.Entry> entries = GameToolLog.Entries;
        var seen = collapse ? new Dictionary<string, int>() : null;
        var lines = new List<KeyValuePair<GameToolLog.Entry, string>>();

        for (int i = entries.Count - 1; i >= 0 && lines.Count < maxLines; i--)
        {
            GameToolLog.Entry e = entries[i];
            if (!Visible(e)) continue;

            if (seen != null)
            {
                if (seen.ContainsKey(e.Message))
                {
                    seen[e.Message]++;
                    continue;
                }

                seen[e.Message] = 1;
            }

            string line = GameToolLog.Format(e);
            if (line.Length > maxChars) line = line.Substring(0, maxChars) + "…";
            lines.Add(new KeyValuePair<GameToolLog.Entry, string>(e, line));
        }

        bool rich = maxChars != int.MaxValue;
        var sb = new StringBuilder();

        foreach (KeyValuePair<GameToolLog.Entry, string> pair in lines)
        {
            string line = pair.Value;
            if (seen != null && seen[pair.Key.Message] > 1) line += $"  x{seen[pair.Key.Message]}";

            if (!rich)
            {
                sb.AppendLine(line);
                if (pair.Key.Type != LogType.Log && pair.Key.Type != LogType.Warning) sb.AppendLine(pair.Key.Stack);
                continue;
            }

            line = line.Replace("<", "‹").Replace(">", "›");
            string color = pair.Key.Type == LogType.Log ? null : pair.Key.Type == LogType.Warning ? "#F5C04A" : "#FF5A5A";
            sb.AppendLine(color == null ? line : $"<color={color}>{line}</color>");
        }

        return lines.Count == 0 ? (rich ? "<color=#8B94A5>Chưa có log.</color>" : "") : sb.ToString();
    }

    private void Save()
    {
        string path = Path.Combine(Application.persistentDataPath, $"gametool_log_{DateTime.Now:yyyyMMdd_HHmmss}.txt");

        try
        {
            File.WriteAllText(path, Text(int.MaxValue, int.MaxValue));
            GameTool.Toast("Đã lưu " + Path.GetFileName(path));
        }
        catch (Exception e)
        {
            GameTool.Toast("Lưu lỗi: " + e.Message);
        }
    }
}
