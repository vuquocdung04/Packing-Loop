using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Style = GameToolUi.Style;

/// <summary>
/// Tab Game: màn chơi hiện tại (qua <see cref="IGameToolGame"/>) — Thắng / Thua / Chơi lại, tốc độ game,
/// đi tới level, lưới chọn level.
/// </summary>
public class GameToolGameTab : IGameToolTab
{
    private const int PerRow = 5;

    private bool showList;

    public string Title => "Game";
    public int Order => 20;

    private static IGameToolGame Game => GameToolHooks.Game;

    public void Build(GameTool tool, Transform c)
    {
        GameToolUi.Section(c, "Màn chơi hiện tại");
        RectTransform card = GameToolUi.CardBox(c);
        GameToolUi.Row(card, "Level đang chơi", () => Game != null ? Game.LevelCount > 0 ? $"{Game.Level} / {Game.LevelCount}" : Game.Level.ToString() : "-");
        GameToolUi.Row(card, "Level đã lưu", () => UseProfile.Level.ToString());
        GameToolUi.Row(card, "Scene", () => SceneManager.GetActiveScene().name);
        GameToolUi.Row(card, "Trạng thái", () => Game == null ? "Không trong màn chơi" : Game.Ended ? "Đã kết thúc" : "Đang chơi",
            () => Game == null ? GameToolUi.Muted : Game.Ended ? GameToolUi.Warn : GameToolUi.Good);

        GameToolUi.Buttons(c,
            ("Thắng ngay", Style.Primary, () => Run(tool, g => g.Win(), true)),
            ("Thua ngay", Style.Danger, () => Run(tool, g => g.Lose(), true)));
        GameToolUi.Buttons(c, ("Chơi lại màn", Style.Normal, () => Run(tool, g => g.Restart(), false)));
        GameToolUi.Hint(c, "Vào một màn chơi để dùng Thắng / Thua.");

        GameToolUi.Section(c, "Tốc độ game");
        RectTransform speed = GameToolUi.Buttons(c,
            ("Dừng", Style.Normal, () => Time.timeScale = 0f),
            ("0.5x", Style.Normal, () => Time.timeScale = 0.5f),
            ("1x", Style.Normal, () => Time.timeScale = 1f),
            ("2x", Style.Normal, () => Time.timeScale = 2f),
            ("4x", Style.Normal, () => Time.timeScale = 4f));
        float[] scales = { 0f, 0.5f, 1f, 2f, 4f };
        for (int i = 0; i < scales.Length; i++)
        {
            Image img = speed.GetChild(i).GetComponent<Image>();
            float s = scales[i];
            GameToolUi.Bind(() => img.color = Mathf.Approximately(Time.timeScale, s) ? GameToolUi.Accent : GameToolUi.Chip);
        }

        GameToolUi.Section(c, "Đi tới level");
        GameToolUi.InputLine(c, "Level", (Game != null ? Game.Level : UseProfile.Level).ToString(), "Chơi", s =>
        {
            if (int.TryParse(s, out int lv) && lv >= 1) GoTo(tool, lv);
        });

        int count = Game != null ? Game.LevelCount : 0;
        if (count <= 0) return;

        GameToolUi.Toggle(c, $"Danh sách level ({count})", () => showList, v =>
        {
            showList = v;
            tool.Rebuild();
        });

        if (showList) BuildList(tool, c, count);
    }

    private static void BuildList(GameTool tool, Transform c, int count)
    {
        GameToolUi.Hint(c, "Bấm vào ô để chơi level đó. Ô xanh = level đang chơi.");

        int current = Game != null ? Game.Level : -1;
        RectTransform row = null;
        int inRow = 0;

        for (int level = 1; level <= count; level++)
        {
            if (row == null || inRow == PerRow)
            {
                row = GameToolUi.Node("LevelRow", c);
                GameToolUi.HBox(row, 10f).childForceExpandWidth = true;
                GameToolUi.Layout(row, 110f);
                inRow = 0;
            }

            int lv = level;
            Button b = GameToolUi.Button(row, lv.ToString(), lv == current ? Style.Primary : Style.Normal, () => GoTo(tool, lv));
            GameToolUi.Layout(b, 110f, 1f, 10f, 110f);
            inRow++;
        }

        if (row != null)
            for (; inRow < PerRow; inRow++)
                GameToolUi.Layout(GameToolUi.Node("Empty", row), 110f, 1f, 10f, 110f);
    }

    private static void Run(GameTool tool, System.Action<IGameToolGame> action, bool needPlaying)
    {
        IGameToolGame game = Game;
        if (game == null || (needPlaying && game.Ended))
        {
            GameTool.Toast("Không trong màn chơi");
            return;
        }

        Time.timeScale = 1f;
        tool.Close();
        action(game);
    }

    private static void GoTo(GameTool tool, int level)
    {
        if (Game == null)
        {
            GameTool.Toast("Không trong màn chơi");
            return;
        }

        Time.timeScale = 1f;
        tool.Close();
        Game.GoToLevel(level);
    }
}
