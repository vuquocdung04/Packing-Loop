using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn chuyển scene giống màn Loading: ảnh splash phủ kín + thanh loading chạy theo tiến độ load + chữ "Loading..." nhảy chấm.
/// Che / mở màn bằng mờ dần (CanvasGroup). Chạy theo thời gian thực (không phụ thuộc Time.timeScale).
/// </summary>
public class SplashTransition : SceneTransitionView
{
    private const int MaxDot = 3;

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text txtLoading;
    [SerializeField] private float dotInterval = 0.35f;
    [SerializeField] private Ease coverEase = Ease.OutQuad;
    [SerializeField] private Ease revealEase = Ease.InQuad;

    private string _label;
    private int _dots;
    private Tween _dotTween;

    private void OnDestroy() => DOTween.Kill(this);

    public override void Prepare()
    {
        DOTween.Kill(this);
        gameObject.SetActive(true);
        canvasGroup.blocksRaycasts = true;
        SetProgress(0f);
        StartDots();
    }

    public override void Hide()
    {
        DOTween.Kill(this);
        _dotTween = null;
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
    }

    public override void SetCovered() => canvasGroup.alpha = 1f;

    public override Awaitable Cover(float duration) => Fade(1f, duration, coverEase);

    public override Awaitable Reveal(float duration) => Fade(0f, duration, revealEase);

    public override void SetProgress(float value)
    {
        if (fill != null) fill.fillAmount = Mathf.Clamp01(value);
    }

    private Awaitable Fade(float to, float duration, Ease ease)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            return AwaitableEx.CompletedAwaitable();
        }
        return canvasGroup.DOFade(to, duration).SetEase(ease).SetUpdate(true).SetTarget(this).ToAwaitable(destroyCancellationToken);
    }

    private void StartDots()
    {
        if (txtLoading == null) return;
        if (_label == null)
            _label = LocalizationManager.HasKey(LocalizationKeys.UI_LOADING)
                ? LocalizationManager.Get(LocalizationKeys.UI_LOADING).TrimEnd('.')
                : txtLoading.text.TrimEnd('.');
        _dots = 0;
        txtLoading.text = _label;
        _dotTween = DOVirtual.DelayedCall(dotInterval, () =>
        {
            _dots = (_dots + 1) % (MaxDot + 1);
            txtLoading.text = _label + new string('.', _dots);
        }).SetLoops(-1).SetUpdate(true).SetTarget(this);
    }
}
