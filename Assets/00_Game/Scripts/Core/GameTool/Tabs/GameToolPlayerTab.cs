using System;
using System.Globalization;
using EventDispatcher;
using UnityEngine;
using Style = GameToolUi.Style;

/// <summary>Tab Player: coin, tim (đầy / hết / vô hạn), tiến trình level — dữ liệu của base (UseProfile, HeartManager).</summary>
public class GameToolPlayerTab : IGameToolTab
{
    public string Title => "Player";
    public int Order => 30;

    public void Build(GameTool tool, Transform c)
    {
        // ---------- Coin ----------
        GameToolUi.Section(c, "Coin");
        RectTransform card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Coin", () => UseProfile.Coin.ToString("N0", CultureInfo.InvariantCulture));
        GameToolUi.Buttons(c,
            ("+1.000", Style.Normal, () => SetCoin(tool, UseProfile.Coin + 1000)),
            ("+10.000", Style.Normal, () => SetCoin(tool, UseProfile.Coin + 10000)),
            ("Về 0", Style.Normal, () => SetCoin(tool, 0)));
        GameToolUi.InputLine(c, "Đặt coin", "1000", "OK", s =>
        {
            if (int.TryParse(s, out int v) && v >= 0) SetCoin(tool, v);
        });

        // ---------- Tim ----------
        GameToolUi.Section(c, "Tim");
        card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Tim", () => HeartManager.Instance != null ? $"{HeartManager.Instance.CurrentHeart} / {HeartManager.Instance.MaxHearts}" : "-");
        GameToolUi.Row(card, "Vô hạn", () => HeartManager.Instance != null && HeartManager.Instance.IsUnlimited
            ? Span(HeartManager.Instance.GetUnlimitedTimeRemaining())
            : "KHÔNG");
        GameToolUi.Buttons(c,
            ("+1 tim", Style.Normal, () => Heart(tool, h => h.SetHearts(h.CurrentHeart + 1))),
            ("Đầy tim", Style.Normal, () => Heart(tool, h => h.Refill())),
            ("Hết tim", Style.Normal, () => Heart(tool, h => h.SetHearts(0))));
        GameToolUi.Buttons(c,
            ("Vô hạn 30p", Style.Normal, () => Heart(tool, h => h.TryAddUnlimited(30))),
            ("Vô hạn 2p", Style.Normal, () => Heart(tool, h => h.TryAddUnlimited(2))),
            ("Bỏ vô hạn", Style.Normal, () => Heart(tool, h => h.ClearUnlimited())));
        GameToolUi.Toggle(c, "Chơi không tốn tim", () => HeartManager.BypassHeartCost, v => HeartManager.BypassHeartCost = v);

        // ---------- Tiến trình ----------
        GameToolUi.Section(c, "Tiến trình");
        card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Level đã lưu", () => UseProfile.Level.ToString());
        GameToolUi.InputLine(c, "Hoàn thành tới level", "9", "OK", s =>
        {
            if (!int.TryParse(s, out int lv) || lv < 0) return;
            UseProfile.Level = lv + 1;
            GameTool.Toast($"Level tiếp theo: {lv + 1}");
            tool.RefreshNow();
        });
        GameToolUi.Hint(c, "Vd nhập 9: xong level 1-9, level 10 là level chơi tiếp.");
        GameToolUi.Buttons(c, ("Reset tiến trình", Style.Danger, () =>
        {
            UseProfile.Level = 1;
            GameTool.Toast("Đã reset tiến trình");
            if (GameToolHooks.Game != null)
            {
                tool.Close();
                GameToolHooks.Game.GoToLevel(1);
            }
        }));
    }

    private static string Span(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{(int)span.TotalHours}h{span.Minutes:00}m" : $"{span.Minutes}m{span.Seconds:00}s";

    private static void SetCoin(GameTool tool, int value)
    {
        UseProfile.Coin = Mathf.Max(0, value);
        if (EventDispatcher.EventDispatcher.HasInstance()) EventDispatcher.EventDispatcher.Instance.PostEvent(EventID.CHANGE_COIN);
        tool.RefreshNow();
    }

    private static void Heart(GameTool tool, Action<HeartManager> action)
    {
        if (HeartManager.Instance == null)
        {
            GameTool.Toast("Chưa có HeartManager");
            return;
        }

        action(HeartManager.Instance);
        tool.RefreshNow();
    }
}
