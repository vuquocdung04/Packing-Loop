using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Thanh booster đáy màn hình: 3 booster (+1, Shuffle, Pick) + nút Settings (SettingButton riêng).
/// Số lượt mỗi booster lấy từ kho có lưu (<see cref="UseProfile.GetBooster"/>; người chơi mới = startAmount).
/// Tap khi còn lượt → hỏi gameplay (<see cref="UseRequested"/>); gameplay tự gọi <c>consume</c> đúng lúc booster
/// thực sự được dùng (Pick: lúc tap trúng xe) → mới trừ lượt (và lưu).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BoosterBar : MonoBehaviour
{
    [SerializeField] private List<BoosterButton> buttons = new();
    [SerializeField] private int startAmount = 3;
    [SerializeField] private float hideOffsetY = -320f;
    [SerializeField] private float showTime = 0.25f;

    /// <summary>(loại booster, consume) → true nếu bắt đầu dùng được. Không dùng được thì gameplay tự báo toast.</summary>
    public Func<BoosterType, Action, bool> UseRequested;

    private readonly Dictionary<BoosterType, int> _amounts = new();
    private RectTransform _rect;
    private CanvasGroup _group;
    private float _homeY;

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _group = GetComponent<CanvasGroup>();
        _homeY = _rect.anchoredPosition.y;
        foreach (BoosterButton b in buttons)
            if (b != null) b.Clicked += OnClicked;
        LoadAmounts();
    }

    /// <summary>Đọc lại số lượt từ kho đã lưu (đầu level / sau khi được thưởng booster).</summary>
    public void LoadAmounts()
    {
        foreach (BoosterButton b in buttons)
            if (b != null) Show(b.Type, UseProfile.GetBooster(b.Type, startAmount));
    }

    public int GetAmount(BoosterType type) => _amounts.TryGetValue(type, out int n) ? n : 0;

    /// <summary>Vị trí màn hình (pixel) của icon nút booster — điểm xuất phát hiệu ứng.</summary>
    public Vector2 GetIconScreen(BoosterType type)
    {
        foreach (BoosterButton b in buttons)
        {
            if (b == null || b.Type != type) continue;
            RectTransform icon = b.Icon != null ? b.Icon : (RectTransform)b.transform;
            Canvas c = icon.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera, icon.position);
        }
        return new Vector2(Screen.width * 0.5f, Screen.height * 0.1f);
    }

    /// <summary>Đặt số lượt + LƯU vào kho.</summary>
    public void SetAmount(BoosterType type, int amount)
    {
        Show(type, amount);
        UseProfile.SetBooster(type, _amounts[type]);
    }

    private void Show(BoosterType type, int amount)
    {
        _amounts[type] = Mathf.Max(0, amount);
        foreach (BoosterButton b in buttons)
            if (b != null && b.Type == type) b.SetAmount(_amounts[type]);
    }

    /// <summary>Ẩn (trượt xuống + mờ) / hiện thanh — dùng khi đang chọn xe bằng booster Pick.</summary>
    public void SetShown(bool shown)
    {
        if (_rect == null) Awake();
        _rect.DOKill();
        _group.DOKill();
        _group.interactable = shown;
        _group.blocksRaycasts = shown;
        _rect.DOAnchorPosY(shown ? _homeY : _homeY + hideOffsetY, showTime).SetEase(shown ? Ease.OutBack : Ease.InBack);
        _group.DOFade(shown ? 1f : 0f, showTime);
    }

    private void OnClicked(BoosterButton b)
    {
        BoosterType type = b.Type;
        if (GetAmount(type) <= 0) return; // TODO: mở popup mua booster
        UseRequested?.Invoke(type, () => SetAmount(type, GetAmount(type) - 1));
    }
}
