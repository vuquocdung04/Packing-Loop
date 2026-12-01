using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>Top bar gameplay: coin (CoinView riêng) bên trái + chữ "Level N" ở giữa.</summary>
public class GameTopBar : MonoBehaviour
{
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private string format = "Level {0}";
    [Tooltip("Ẩn: trượt lên bao nhiêu (px) + mờ đi.")]
    [SerializeField] private float hideOffsetY = 220f;
    [SerializeField] private float showTime = 0.25f;

    private RectTransform _rect;
    private CanvasGroup _group;
    private float _homeY;

    /// <param name="level">Số level hiển thị (bắt đầu từ 1).</param>
    public void SetLevel(int level)
    {
        if (levelText != null) levelText.text = string.Format(format, level);
    }

    /// <summary>Ẩn (trượt lên + mờ) / hiện cả top bar (chữ Level + thanh coin).</summary>
    public void SetShown(bool shown, bool instant = false)
    {
        if (_rect == null)
        {
            _rect = (RectTransform)transform;
            _homeY = _rect.anchoredPosition.y;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        }

        _rect.DOKill();
        _group.DOKill();
        _group.interactable = shown;
        _group.blocksRaycasts = shown;

        float y = shown ? _homeY : _homeY + hideOffsetY;
        float a = shown ? 1f : 0f;

        if (instant)
        {
            _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, y);
            _group.alpha = a;
            return;
        }

        // Thời gian thật: lúc ẩn game đang chạy nhanh (timeScale 2).
        _rect.DOAnchorPosY(y, showTime).SetEase(shown ? Ease.OutBack : Ease.InBack).SetUpdate(true);
        _group.DOFade(a, showTime).SetUpdate(true);
    }
}
