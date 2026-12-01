using Sirenix.OdinInspector;
using UnityEngine;

/// <summary>
/// Test nhanh WinBox trong Play mode (không cần chơi hết level).
/// - Show WinBox: như thắng level <see cref="playedLevel"/>.
/// - Show WinBox + đầy progress: tự chọn level vừa chạm mốc quà / mở khoá đầu tiên và xoá cờ "đã nhận"
///   để lần nào bấm cũng xem được đủ: khoá vỡ → +coin bay lên top bar → thanh sang mốc kế.
/// Continue / x-hệ số → coin bay lên top bar rồi đóng popup (không sang level).
/// </summary>
public class WinBoxTester : MonoBehaviour
{
    [Title("Win Box Tester", "Chỉ dùng trong Play mode")]
    [LabelText("Coin thắng"), Min(0)] public int coin = 40;
    [LabelText("Level vừa thắng"), Min(1)] public int playedLevel = 1;
    [LabelText("Data mốc mở khoá"), Required] public WinUnlockData unlockData;

    private bool IsPlaying => Application.isPlaying;

    [Button("Show WinBox", ButtonSizes.Large), GUIColor(0.4f, 0.8f, 1f), EnableIf(nameof(IsPlaying))]
    private void ShowWin() => Show(playedLevel);

    [Button("Show WinBox + đầy progress", ButtonSizes.Large), GUIColor(0.4f, 0.9f, 0.5f), EnableIf(nameof(IsPlaying))]
    private void ShowWinFull()
    {
        int milestone = FirstMilestone();
        GamePrefs.Delete(WinUnlock.GiftKey + milestone);   // cho nhận quà lại
        Show(milestone - 1);                               // thắng level ngay trước mốc → thanh đầy
    }

    [ShowInInspector, ReadOnly, LabelText("Mốc đầu tiên (level)")]
    private int FirstMilestonePreview => unlockData != null ? FirstMilestone() : 0;

    /// <summary>Mốc đầu tiên giống WinUnlock: entry nhỏ nhất (&gt; 1), không có → quà sau giftEvery level.</summary>
    private int FirstMilestone()
    {
        int best = int.MaxValue;
        if (unlockData != null)
            foreach (WinUnlockData.Entry e in unlockData.entries)
                if (e != null && e.level > 1 && e.level < best) best = e.level;

        if (best != int.MaxValue) return best;
        return 1 + Mathf.Max(1, unlockData != null ? unlockData.giftEvery : 5);
    }

    private void Show(int level)
    {
        if (PopupManager.Instance == null)
        {
            Debug.LogWarning("[WinBoxTester] Scene chưa có PopupManager.");
            return;
        }

        BaseBox open = PopupManager.Peek<WinBox>();
        if (open != null) open.Close();

        PopupManager.Show<WinBox>(box => box.Setup(coin, Mathf.Max(1, level))).Forget();
    }
}
