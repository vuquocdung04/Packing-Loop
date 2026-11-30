using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phủ tối toàn màn hình, chừa 1 lỗ chữ nhật bo góc (shader UIJuice/UI Hole Rect, như TutorialHoleDrink bên DrinkPacking).
/// Lỗ bám theo 1 vùng TRÊN MÀN HÌNH (pixel) do gameplay cung cấp, cập nhật mỗi frame → camera đang trôi lỗ vẫn khớp.
/// Focus: lỗ thu từ to hơn màn hình về vùng đích; Release: nở ra rồi tắt.
/// Tuỳ chọn đặt 1 RectTransform (banner) ngay phía trên lỗ.
/// </summary>
[RequireComponent(typeof(Image))]
public class UIFocusHole : MonoBehaviour
{
    private static readonly int HoleCenterId = Shader.PropertyToID("_HoleCenter");
    private static readonly int HoleSizeId = Shader.PropertyToID("_HoleSize");
    private static readonly int HoleRadiusId = Shader.PropertyToID("_HoleRadius");

    [SerializeField] private Vector2 padding = new(16f, 16f);
    [SerializeField] private float cornerRadius = 36f;
    [SerializeField] private float focusTime = 0.45f;
    [SerializeField] private float releaseTime = 0.3f;
    [Tooltip("Banner đặt ngay trên mép trên của lỗ (anchor giữa canvas, pivot đáy).")]
    [SerializeField] private RectTransform aboveHole;
    [SerializeField] private float aboveGap = 30f;

    private Image _image;
    private Material _mat;
    private Canvas _canvas;
    private RectTransform _canvasRect;
    private Func<Rect> _screenRect;
    private float _p;
    private Tween _tween;

    public void Focus(Func<Rect> screenRect)
    {
        _screenRect = screenRect;
        gameObject.SetActive(true);
        Ensure();
        _tween?.Kill();
        _p = 0f;
        Apply();
        _tween = DOTween.To(() => _p, v => { _p = v; Apply(); }, 1f, focusTime).SetEase(Ease.OutCubic).SetTarget(this);
    }

    public void Release(bool instant = false)
    {
        _tween?.Kill();
        if (instant || !gameObject.activeSelf)
        {
            _p = 0f;
            gameObject.SetActive(false);
            return;
        }
        _tween = DOTween.To(() => _p, v => { _p = v; Apply(); }, 0f, releaseTime).SetEase(Ease.InCubic).SetTarget(this)
            .OnComplete(() => gameObject.SetActive(false));
    }

    private void LateUpdate() => Apply();

    private void OnDestroy()
    {
        _tween?.Kill();
        if (_mat != null) Destroy(_mat);
    }

    private void Ensure()
    {
        if (_image == null) _image = GetComponent<Image>();
        if (_canvas == null) { _canvas = _image.canvas.rootCanvas; _canvasRect = (RectTransform)_canvas.transform; }
        if (_mat == null && _image.material != null)
        {
            _mat = new Material(_image.material);
            _image.material = _mat;
        }
    }

    private void Apply()
    {
        if (_mat == null || _screenRect == null) return;
        Rect s = _screenRect();
        Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, s.min, cam, out Vector2 a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, s.max, cam, out Vector2 b);
        Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

        Vector2 target = r.size + padding * 2f;
        // Lỗ "mở hết": đủ to để phủ cả canvas tính từ tâm lỗ.
        Rect c = _canvasRect.rect;
        float full = 2f * Mathf.Max(Mathf.Abs(c.xMin - r.center.x), Mathf.Abs(c.xMax - r.center.x),
                                    Mathf.Abs(c.yMin - r.center.y), Mathf.Abs(c.yMax - r.center.y)) + 8f;
        Vector2 size = Vector2.Lerp(new Vector2(full, full) * 1.5f, target, _p);

        _mat.SetVector(HoleCenterId, r.center);
        _mat.SetVector(HoleSizeId, size);
        _mat.SetFloat(HoleRadiusId, cornerRadius);

        if (aboveHole != null)
        {
            float top = r.yMax + padding.y + aboveGap;
            float maxY = c.yMax - aboveHole.rect.height - 20f;
            aboveHole.anchoredPosition = new Vector2(r.center.x, Mathf.Min(top, maxY));
        }
    }
}
