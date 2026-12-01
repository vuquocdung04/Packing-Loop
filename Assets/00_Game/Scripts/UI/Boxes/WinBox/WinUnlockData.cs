using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Các mốc trên thanh "mở khoá" của WinBox.
/// - entries: tính năng mở ở level nào (icon + coin thưởng khi chạm mốc).
/// - Hết entries (hoặc chưa tới) → quà coin cứ mỗi giftEvery level.
/// </summary>
[CreateAssetMenu(menuName = "PackingLoop/Win Unlock Data")]
public class WinUnlockData : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Level mở tính năng (level người chơi VÀO được sau khi thắng).")]
        public int level = 5;
        public string title;
        public Sprite icon;
        public int coin = 50;
    }

    public List<Entry> entries = new();

    [Header("Gift")]
    [Min(1)] public int giftEvery = 5;
    public int giftCoin = 100;
}
