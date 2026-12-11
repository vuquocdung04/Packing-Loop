using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// Hướng dẫn chơi (level tutorial): phủ tối chừa 1 lỗ quanh xe cần tap (UIFocusHole), bàn tay trỏ + ấn lặp lên xe,
/// badge chữ hướng dẫn ở trên. Toạ độ truyền vào là toạ độ MÀN HÌNH (pixel), cập nhật mỗi frame (xe / camera trôi vẫn khớp).
/// Canvas riêng (ScreenSpaceCamera) có GraphicRaycaster → lớp tối chặn bấm UI bên dưới; gameplay tự lọc tap vào xe.
/// </summary>
public class TutorialGuide : MonoBehaviour
{
    [SerializeField] private UIFocusHole focusHole;
    [SerializeField] private RectTransform badge;
    [SerializeField] private TMP_Text badgeText;
    [SerializeField] private RectTransform hand;

    [Header("Bàn tay")]
    [Tooltip("Tay lùi ra khỏi xe (canvas) giữa 2 lần ấn.")]
    [SerializeField] private Vector2 handLift = new(40f, -55f);
    [Tooltip("1 nhịp: lùi ra → ấn xuống → nhấc lên (giây).")]
    [SerializeField] private float handPeriod = 1.1f;
    [SerializeField] private float handPressScale = 0.86f;
    [SerializeField] private float handInTime = 0.3f;

    [Header("Badge")]
    [SerializeField] private float badgePopTime = 0.3f;
    [Tooltip("Lệch thêm (canvas) so với điểm neo gameplay đưa vào (né biển n/max bên phải).")]
    [SerializeField] private Vector2 badgeOffset = new(-20f, 0f);

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private Func<Vector2> _handTarget;
    private Func<Vector2> _badgeScreen;
    private float _handT, _handIn;
    private bool _shown;

    public bool Shown => _shown;

    private void Awake()
    {
        Ensure();
        HideAll(true);
    }

    private void Ensure()
    {
        if (_canvas != null) return;
        _canvas = GetComponentInParent<Canvas>().rootCanvas;
        _canvasRect = (RectTransform)_canvas.transform;
    }

    /// <summary>Phủ tối chừa lỗ <paramref name="holeRect"/>, tay ấn vào <paramref name="handScreen"/>, badge hiện <paramref name="text"/>.</summary>
    public void Show(Func<Rect> holeRect, Func<Vector2> handScreen, string text)
    {
        Ensure();
        gameObject.SetActive(true);
        _shown = true;
        if (focusHole != null && holeRect != null) focusHole.Focus(holeRect);
        ShowBadge(text);
        _handTarget = handScreen;
        _handT = 0f;
        _handIn = 0f;
        if (hand != null)
        {
            hand.DOKill();
            hand.gameObject.SetActive(handScreen != null);
            hand.SetAsLastSibling();
            hand.localEulerAngles = Vector3.zero;
            hand.localScale = Vector3.one;
            UpdateHand();
        }
    }

    /// <summary>Tâm badge bám điểm màn hình này (pixel, mỗi frame). null = giữ vị trí đặt sẵn trong scene.</summary>
    public void SetBadgeAnchor(Func<Vector2> screen)
    {
        _badgeScreen = screen;
        UpdateBadge();
    }

    /// <summary>Đổi / hiện chữ badge (nảy nhẹ). Rỗng → ẩn badge.</summary>
    public void ShowBadge(string text)
    {
        if (badge == null) return;
        if (string.IsNullOrEmpty(text)) { HideBadge(false); return; }
        if (badgeText != null) badgeText.text = text;
        bool wasOn = badge.gameObject.activeSelf;
        badge.gameObject.SetActive(true);
        UpdateBadge();
        badge.DOKill();
        badge.localScale = Vector3.one * (wasOn ? 0.92f : 0.6f);
        badge.DOScale(1f, badgePopTime).SetEase(Ease.OutBack).SetUpdate(true);
    }

    /// <summary>Bỏ lỗ tối + tay (lúc người chơi đã tap đúng). Badge giữ nguyên.</summary>
    public void ReleaseFocus(bool instant = false)
    {
        _handTarget = null;
        if (focusHole != null) focusHole.Release(instant);
        if (hand != null && hand.gameObject.activeSelf)
        {
            hand.DOKill();
            if (instant) hand.gameObject.SetActive(false);
            else hand.DOScale(0.6f, 0.15f).SetEase(Ease.InBack).SetUpdate(true).OnComplete(() => hand.gameObject.SetActive(false));
        }
    }

    public void HideBadge(bool instant)
    {
        if (badge == null || !badge.gameObject.activeSelf) return;
        badge.DOKill();
        if (instant) badge.gameObject.SetActive(false);
        else badge.DOScale(0.6f, 0.18f).SetEase(Ease.InBack).SetUpdate(true).OnComplete(() => badge.gameObject.SetActive(false));
    }

    public void HideAll(bool instant)
    {
        _shown = false;
        ReleaseFocus(instant);
        HideBadge(instant);
    }

    private void LateUpdate()
    {
        UpdateBadge();
        if (_handTarget == null || hand == null || !hand.gameObject.activeSelf) return;
        _handT += Time.unscaledDeltaTime;
        _handIn = Mathf.Min(1f, _handIn + Time.unscaledDeltaTime / Mathf.Max(0.01f, handInTime));
        UpdateHand();
    }

    private void UpdateBadge()
    {
        if (_badgeScreen == null || badge == null || !badge.gameObject.activeSelf) return;
        badge.anchoredPosition = Local(_badgeScreen()) + badgeOffset;
    }

    /// <summary>Nhịp: 0–45% tay lùi ra rồi lao vào, 45–60% ấn (dẹt), 60–100% nhả và đứng chờ.</summary>
    private void UpdateHand()
    {
        if (_handTarget == null || hand == null) return;
        Vector2 target = Local(_handTarget());
        float u = handPeriod > 0f ? (_handT % handPeriod) / handPeriod : 0f;
        float lift, press;
        if (u < 0.45f) { float k = u / 0.45f; lift = 1f - k * k; press = 0f; }
        else if (u < 0.6f) { lift = 0f; press = Mathf.Sin((u - 0.45f) / 0.15f * Mathf.PI); }
        else { float k = (u - 0.6f) / 0.4f; lift = Mathf.SmoothStep(0f, 1f, k); press = 0f; }
        // Lần đầu hiện: tay bay vào từ xa hơn.
        float enter = 1f - Mathf.Pow(1f - _handIn, 3f);
        Vector2 offset = handLift * lift + handLift * 4f * (1f - enter);
        hand.anchoredPosition = target + offset;
        float s = Mathf.Lerp(1f, handPressScale, press);
        hand.localScale = new Vector3(s * (1f + (1f - s) * 0.6f), s, 1f);
        hand.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, -12f, lift) + (1f - enter) * -20f);
    }

    private Vector2 Local(Vector2 screen)
    {
        Ensure();
        Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, cam, out Vector2 p);
        return p;
    }
}
