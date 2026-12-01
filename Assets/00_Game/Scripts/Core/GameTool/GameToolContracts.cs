using UnityEngine;

/// <summary>
/// 1 tab của GameTool. Class có constructor rỗng là tự được thêm vào tool (không cần đăng ký) —
/// module / game muốn thêm tab riêng chỉ cần viết class mới.
/// </summary>
public interface IGameToolTab
{
    string Title { get; }
    int Order { get; }

    /// <summary>Dựng nội dung tab vào <paramref name="content"/> bằng GameToolUi (Row / Button / Toggle…).</summary>
    void Build(GameTool tool, Transform content);
}

/// <summary>
/// Màn chơi hiện tại — game cụ thể implement rồi gán <see cref="GameToolHooks.Game"/> khi vào màn chơi
/// (vd MapGameController). Tab Game dùng để Thắng / Thua / Chơi lại / Đi tới level.
/// </summary>
public interface IGameToolGame
{
    /// <summary>Level đang chơi (1-based).</summary>
    int Level { get; }

    /// <summary>Tổng số level (0 = không rõ).</summary>
    int LevelCount { get; }

    /// <summary>Màn đã kết thúc (thắng / thua).</summary>
    bool Ended { get; }

    void Win();
    void Lose();
    void Restart();

    /// <summary>Chơi level (1-based).</summary>
    void GoToLevel(int level);
}

public static class GameToolHooks
{
    /// <summary>Màn chơi đang chạy (null = không trong màn chơi).</summary>
    public static IGameToolGame Game { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => Game = null;
}
