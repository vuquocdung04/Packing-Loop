using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thanh booster đáy màn hình: 3 booster (+1, Shuffle, Pick) + nút Settings (SettingButton riêng).
/// Giữ số lượng mỗi booster; tap khi còn lượt → trừ 1 và bắn <see cref="Used"/> cho gameplay xử lý.
/// </summary>
public class BoosterBar : MonoBehaviour
{
    [SerializeField] private List<BoosterButton> buttons = new();
    [SerializeField] private int startAmount = 3;

    /// <summary>Gameplay đăng ký để thực thi booster. Trả false nếu không dùng được lúc này (không trừ lượt).</summary>
    public event Func<BoosterType, bool> Used;

    private readonly Dictionary<BoosterType, int> _amounts = new();

    private void Awake()
    {
        foreach (BoosterButton b in buttons)
        {
            if (b == null) continue;
            _amounts[b.Type] = startAmount;
            b.SetAmount(startAmount);
            b.Clicked += OnClicked;
        }
    }

    public int GetAmount(BoosterType type) => _amounts.TryGetValue(type, out int n) ? n : 0;

    public void SetAmount(BoosterType type, int amount)
    {
        _amounts[type] = Mathf.Max(0, amount);
        foreach (BoosterButton b in buttons)
            if (b != null && b.Type == type) b.SetAmount(_amounts[type]);
    }

    private void OnClicked(BoosterButton b)
    {
        int n = GetAmount(b.Type);
        if (n <= 0) return; // TODO: mở popup mua booster
        if (Used != null && !Used(b.Type)) return;
        SetAmount(b.Type, n - 1);
    }
}
