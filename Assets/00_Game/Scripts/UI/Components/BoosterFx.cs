using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hiệu ứng UI của booster (phỏng theo BoosterItemFeedBack* bên DrinkPacking), nằm trên BoosterFocusCanvas.
/// Mọi thứ diễn ra ở GIỮA màn hình:
/// - ExtraSlot: icon +1 bật ra giữa màn hình (chớp sáng + sóng), lắc nhẹ, rồi nhảy vồng xuống biển → (onImpact).
/// - Shuffle: icon shuffle bật ra giữa màn hình, nghiêng lấy đà, xoay tít + thu nhỏ kèm sóng hút vào; biến mất →
///   sóng toả + chớp sáng + rung → (onBurst). Gameplay sau đó zoom vào khu dưới và đổi chỗ xe.
/// - Pick: bàn tay bay vào ấn lên xe (HandPress), bám theo xe khi xe nhảy (HandTo), rồi rút đi (HandRelease).
/// Toạ độ truyền vào là toạ độ MÀN HÌNH (pixel); tự đổi sang canvas.
/// </summary>
public class BoosterFx : MonoBehaviour
{
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int SizeFromId = Shader.PropertyToID("_SizeFrom");
    private static readonly int SizeToId = Shader.PropertyToID("_SizeTo");
    private static readonly int RingCountId = Shader.PropertyToID("_RingCount");
    private static readonly int RingDelayId = Shader.PropertyToID("_RingDelay");
    private static readonly int EaseId = Shader.PropertyToID("_Ease");

    [Header("Refs")]
    [Tooltip("Nền đen toàn màn hình: tối dần khi bấm booster, tan đi lúc chạm (như backdrop bên DrinkPacking).")]
    [SerializeField] private Image backdrop;
    [SerializeField] private float backdropAlpha = 0.75f;
    [SerializeField] private float backdropIn = 0.2f;
    [SerializeField] private float backdropOut = 0.3f;
    [SerializeField] private Image flyIcon;
    [SerializeField] private RectTransform hand;
    [SerializeField] private Image wave;
    [SerializeField] private Sprite extraSprite;
    [SerializeField] private Sprite shuffleSprite;

    [Header("Particle UI (bông tuyết nhiều màu)")]
    [SerializeField] private GameObject burstFx;       // FxSnowBurst: văng toả
    [SerializeField] private GameObject suckFx;        // FxSnowSuck: xoáy hút vào tâm
    [SerializeField] private string fxSortingLayer = "UI";
    [SerializeField] private int fxSortingOrder = 60;

    [Header("Vị trí giữa màn hình (canvas, so với tâm)")]
    [SerializeField] private Vector2 centerOffset = new(0f, 120f);

    [Header("+1")]
    [SerializeField] private float extraIconSize = 230f;
    [SerializeField] private float extraPop = 0.3f;
    [SerializeField] private float extraHold = 0.45f;
    [SerializeField] private float extraJump = 0.55f;
    [SerializeField] private float extraArc = 320f;
    [SerializeField] private float extraEndScale = 0.45f;

    [Header("Shuffle")]
    [SerializeField] private float shuffleIconSize = 280f;
    [SerializeField] private float shufflePop = 0.3f;
    [SerializeField] private float shuffleAnticipate = 0.1f;
    [SerializeField] private float shuffleSpin = 0.6f;
    [SerializeField] private float shuffleSpinAngle = 900f;

    [Header("Hand")]
    [SerializeField] private Vector2 handEnterFrom = new(380f, -460f);
    [SerializeField] private float handEnter = 0.3f;
    [SerializeField] private float handPress = 0.1f;
    [SerializeField] private float handExit = 0.25f;

    [Header("Tụ lực (icon rung lắc tăng dần trước khi bung)")]
    [SerializeField] private float chargeShake = 16f;
    [SerializeField] private float chargeTilt = 9f;

    [Header("Rung")]
    [SerializeField] private float shake = 0.25f;
    [SerializeField] private float shakeTime = 0.25f;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private Material _waveMat;

    private Vector2 Center => centerOffset;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>().rootCanvas;
        _canvasRect = (RectTransform)_canvas.transform;
        if (wave != null && wave.material != null)
        {
            _waveMat = new Material(wave.material);
            wave.material = _waveMat;
        }
        ResetAll();
    }

    private void OnDestroy()
    {
        if (_waveMat != null) Destroy(_waveMat);
    }

    public void ResetAll()
    {
        DOTween.Kill(this);
        if (flyIcon != null) { flyIcon.rectTransform.DOKill(); flyIcon.gameObject.SetActive(false); }
        if (hand != null) { hand.DOKill(); hand.gameObject.SetActive(false); }
        if (wave != null) wave.gameObject.SetActive(false);
        if (backdrop != null)
        {
            backdrop.DOKill();
            backdrop.color = new Color(backdrop.color.r, backdrop.color.g, backdrop.color.b, 0f);
            backdrop.gameObject.SetActive(false);
        }
    }

    /// <summary>Nền đen tối dần (on) / tan đi rồi tắt (off).</summary>
    private void Backdrop(bool on)
    {
        if (backdrop == null) return;
        backdrop.DOKill();
        if (on)
        {
            backdrop.gameObject.SetActive(true);
            backdrop.transform.SetAsFirstSibling();
            backdrop.DOFade(backdropAlpha, backdropIn).SetEase(Ease.OutQuad).SetTarget(this);
        }
        else if (backdrop.gameObject.activeSelf)
            backdrop.DOFade(0f, backdropOut).SetEase(Ease.OutQuad).SetTarget(this).OnComplete(() => backdrop.gameObject.SetActive(false));
    }

    // ================= +1 =================

    /// <summary>Icon +1 bật ra giữa màn hình, lắc nhẹ, rồi nhảy vồng xuống biển. onImpact gọi lúc chạm biển.</summary>
    public IEnumerator ExtraSlot(Func<Vector2> signScreen, Action onImpact)
    {
        Vector2 c = Center;
        Backdrop(true);
        RectTransform icon = ShowIcon(extraSprite, extraIconSize, c);
        icon.localScale = Vector3.zero;
        PlayBurst(c, 1f);
        yield return icon.DOScale(1.4f, extraPop).SetEase(Ease.OutBack).SetTarget(this).WaitForCompletion();

        // Tụ lực: phồng lên, rung lắc mạnh dần.
        for (float t = 0f; t < extraHold; t += Time.deltaTime)
        {
            float u = t / extraHold;
            icon.localEulerAngles = new Vector3(0f, 0f, Charge(icon, c, u * u));
            icon.localScale = Vector3.one * Mathf.Lerp(1.4f, 1.65f, u);
            yield return null;
        }
        icon.anchoredPosition = c;
        icon.localEulerAngles = Vector3.zero;

        // Lao xuống biển: vồng lên chút rồi TĂNG TỐC dần, đập vào biển (đích đọc lại mỗi frame).
        Vector2 a = icon.anchoredPosition;
        for (float t = 0f; t < extraJump; t += Time.deltaTime)
        {
            float u = t / extraJump, e = u * u;
            Vector2 b = Local(signScreen());
            Vector2 mid = new Vector2((a.x + b.x) * 0.5f, Mathf.Max(a.y, b.y) + extraArc);
            icon.anchoredPosition = Bezier(a, mid, b, e);
            icon.localScale = Vector3.one * Mathf.Lerp(1.65f, extraEndScale, e);
            icon.localEulerAngles = new Vector3(0f, 0f, -540f * e);
            yield return null;
        }
        Vector2 hit = Local(signScreen());
        icon.anchoredPosition = hit;
        icon.localEulerAngles = Vector3.zero;

        // Chạm biển: icon bẹp rồi biến mất.
        icon.DOScale(new Vector3(extraEndScale * 1.3f, extraEndScale * 0.45f, 1f), 0.06f).SetTarget(this)
            .OnComplete(() => icon.DOScale(0f, 0.12f).SetEase(Ease.InBack).SetTarget(this).OnComplete(() => icon.gameObject.SetActive(false)));
        PlayBurst(hit, 0.75f);
        Backdrop(false);
        Shake(1.2f);
        onImpact?.Invoke();
        yield return new WaitForSeconds(0.3f);
    }

    // ================= SHUFFLE =================

    /// <summary>Icon shuffle giữa màn hình: bật ra, lấy đà, xoay tít + hút vào, rồi bùng. onBurst gọi lúc bùng.</summary>
    public IEnumerator Shuffle(Action onBurst)
    {
        Vector2 c = Center;
        Backdrop(true);
        RectTransform icon = ShowIcon(shuffleSprite, shuffleIconSize, c);
        icon.localScale = Vector3.zero;
        PlayBurst(c, 0.8f);
        yield return icon.DOScale(1.4f, shufflePop).SetEase(Ease.OutBack).SetTarget(this).WaitForCompletion();
        yield return new WaitForSeconds(0.12f);
        yield return icon.DOLocalRotate(new Vector3(0f, 0f, 15f), shuffleAnticipate).SetEase(Ease.OutQuad).SetTarget(this).WaitForCompletion();

        // Xoay tít + tụ lực: bông tuyết xoáy hút vào; icon phồng lên, rung lắc mạnh dần (65% đầu),
        // rồi sụp nhanh vào tâm (35% cuối) → bùng.
        PlayFx(suckFx, c, 1f);
        const float grow = 0.65f;
        for (float t = 0f; t < shuffleSpin; t += Time.deltaTime)
        {
            float u = t / shuffleSpin;
            float tilt = Charge(icon, c, u * u);
            icon.localEulerAngles = new Vector3(0f, 0f, 15f - shuffleSpinAngle * u * u * u + tilt);
            float k = u < grow
                ? Mathf.Lerp(1.4f, 1.7f, u / grow)
                : Mathf.Lerp(1.7f, 0f, EaseInBack((u - grow) / (1f - grow)));
            icon.localScale = Vector3.one * Mathf.Max(0f, k);
            yield return null;
        }
        icon.gameObject.SetActive(false);

        PlayBurst(c, 1.4f);
        Backdrop(false);
        Shake(1.8f);
        onBurst?.Invoke();
    }

    // ================= PICK (bàn tay) =================

    /// <summary>Bàn tay bay vào từ góc dưới phải, đầu ngón trỏ tới xe, ấn xuống.</summary>
    public IEnumerator HandPress(Func<Vector2> targetScreen)
    {
        if (hand == null) yield break;
        hand.DOKill();
        hand.gameObject.SetActive(true);
        hand.SetAsLastSibling();
        hand.localScale = Vector3.one;
        hand.localEulerAngles = Vector3.zero;
        Vector2 start = Local(targetScreen()) + handEnterFrom;
        for (float t = 0f; t < handEnter; t += Time.deltaTime)
        {
            float u = 1f - Mathf.Pow(1f - t / handEnter, 3f);
            hand.anchoredPosition = Vector2.LerpUnclamped(start, Local(targetScreen()), u);
            hand.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-20f, 0f, u));
            yield return null;
        }
        hand.anchoredPosition = Local(targetScreen());
        yield return hand.DOScale(new Vector3(1.08f, 0.86f, 1f), handPress).SetEase(Ease.OutQuad).SetTarget(this).WaitForCompletion();
        PlayBurst(hand.anchoredPosition, 0.5f);
        hand.DOScale(1f, handPress).SetEase(Ease.OutBack).SetTarget(this);
    }

    /// <summary>Đặt đầu ngón tay tới điểm màn hình (bám xe đang bay).</summary>
    public void HandTo(Vector2 screen)
    {
        if (hand != null && hand.gameObject.activeSelf) hand.anchoredPosition = Local(screen);
    }

    public IEnumerator HandRelease()
    {
        if (hand == null || !hand.gameObject.activeSelf) yield break;
        hand.DOKill();
        hand.DOAnchorPos(hand.anchoredPosition + handEnterFrom * 0.6f, handExit).SetEase(Ease.InCubic).SetTarget(this);
        hand.DOLocalRotate(new Vector3(0f, 0f, -20f), handExit).SetTarget(this);
        yield return hand.DOScale(0.6f, handExit).SetEase(Ease.InCubic).SetTarget(this).WaitForCompletion();
        hand.gameObject.SetActive(false);
    }

    // ================= CHUNG =================

    private RectTransform ShowIcon(Sprite sprite, float size, Vector2 pos)
    {
        RectTransform rt = flyIcon.rectTransform;
        rt.DOKill();
        flyIcon.sprite = sprite;
        flyIcon.preserveAspect = true;
        rt.sizeDelta = Vector2.one * size;
        rt.anchoredPosition = pos;
        rt.localEulerAngles = Vector3.zero;
        flyIcon.gameObject.SetActive(true);
        rt.SetAsLastSibling();
        return rt;
    }

    private void PlayWave(Vector2 pos, float size, float from, float to, int rings, float ease, float duration)
    {
        if (wave == null || _waveMat == null) return;
        RectTransform rt = wave.rectTransform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = Vector2.one * size;
        _waveMat.SetFloat(SizeFromId, from);
        _waveMat.SetFloat(SizeToId, to);
        _waveMat.SetFloat(RingCountId, rings);
        _waveMat.SetFloat(EaseId, ease);
        _waveMat.SetFloat(ProgressId, 0f);
        wave.gameObject.SetActive(true);
        float end = 1f + (rings - 1) * _waveMat.GetFloat(RingDelayId);
        DOTween.To(() => 0f, v => _waveMat.SetFloat(ProgressId, v), end, duration).SetEase(Ease.Linear).SetTarget(this)
            .OnComplete(() => wave.gameObject.SetActive(false));
    }

    /// <summary>Bông tuyết nhiều màu văng toả tại 1 điểm canvas.</summary>
    private void PlayBurst(Vector2 pos, float scale) => PlayFx(burstFx, pos, scale);

    /// <summary>Particle cỡ UI (con của canvas) tại 1 điểm canvas, vẽ trên lớp tối.</summary>
    private void PlayFx(GameObject prefab, Vector2 pos, float scale)
    {
        if (prefab == null) return;
        GameObject g = Instantiate(prefab, _canvasRect);
        g.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = Vector3.one * scale;
        foreach (ParticleSystemRenderer r in g.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            r.sortingLayerName = fxSortingLayer;
            r.sortingOrder = fxSortingOrder;
        }
        foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
        Destroy(g, 2.5f);
    }

    private void Shake(float k)
    {
        Camera cam = Camera.main;
        if (cam == null || shake <= 0f) return;
        cam.transform.DOKill(true);
        cam.transform.DOShakePosition(shakeTime, shake * k, 25, 90f, false, true).SetTarget(cam.transform);
    }

    private Vector2 Local(Vector2 screen)
    {
        Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, cam, out Vector2 p);
        return p;
    }

    /// <summary>Rung vị trí quanh tâm theo độ mạnh (0..1); trả về góc nghiêng ngẫu nhiên để cộng vào góc xoay.</summary>
    private float Charge(RectTransform icon, Vector2 center, float strength)
    {
        icon.anchoredPosition = center + UnityEngine.Random.insideUnitCircle * (chargeShake * strength);
        return UnityEngine.Random.Range(-1f, 1f) * chargeTilt * strength;
    }

    private static float EaseInBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        x = Mathf.Clamp01(x);
        return c3 * x * x * x - c1 * x * x;
    }

    private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
