using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Các mốc trên thanh "mở khoá" của WinBox.
/// - entries: tính năng mở ở level nào (icon + phần thưởng khi chạm mốc).
/// - Hết entries (hoặc chưa tới) → quà cứ mỗi giftEvery level.
/// Phần thưởng = coin + booster (loại + số lượng), bung ra từ rương quà giữa màn hình.
/// </summary>
[CreateAssetMenu(menuName = "PackingLoop/Win Unlock Data")]
public class WinUnlockData : ScriptableObject
{
    [Serializable]
    public class BoosterReward
    {
        public BoosterType type;
        [Min(1)] public int amount = 1;
    }

    [Serializable]
    public class Entry
    {
        [Tooltip("Level mở tính năng (level người chơi VÀO được sau khi thắng).")]
        public int level = 5;
        public string title;
        public Sprite icon;
        public int coin = 50;
        public List<BoosterReward> boosters = new();
    }

    public List<Entry> entries = new();

    [Header("Gift")]
    [Min(1)] public int giftEvery = 5;
    public int giftCoin = 100;
    public List<BoosterReward> giftBoosters = new();
}

/// <summary>Phần thưởng 1 mốc (đã lưu vào save lúc nhận) — WinBox dùng để diễn hoạt.</summary>
public class WinGift
{
    public int coin;
    public readonly List<WinUnlockData.BoosterReward> boosters = new();

    public bool IsEmpty => coin <= 0 && boosters.Count == 0;
}
