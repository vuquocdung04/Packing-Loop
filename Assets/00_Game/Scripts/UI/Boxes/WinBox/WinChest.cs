using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rương thưởng giữa WinBox (thay cọc vàng + logo intro):
/// rơi xuống, nén/nảy → hạt sáng hút vào, rung lấy đà → bật nắp (sóng + tia + phun coin) → bồng bềnh.
/// Nhận x-hệ số → rương NÂNG CẤP tại chỗ từng bậc (nhảy lên, chớp trắng che, đổi rương bậc kế, phun coin).
/// Object này (pivot đáy) là phần rơi/rung/nén; bóng nằm ngoài, đứng yên dưới đất.
/// </summary>
public class WinChest : MonoBehaviour
{
    [Serializable]
    public struct Tier
    {
        public Sprite closed;
        public Sprite open;
    }

    [Header("Art")]
    [SerializeField] private Image chest;
    [Tooltip("Các bậc rương, 0 = rương khi thắng (cùi nhất). Cùng hình dáng → đổi tại chỗ không giật.")]
    [SerializeField] private Tier[] tiers = new Tier[0];
    [SerializeField] private float artScale = 1.2f;
    [SerializeField] private Image shadow;
    [SerializeField, Range(0f, 1f)] private float shadowAlpha = 0.35f;
    [Tooltip("Điểm miệng rương — coin phun ra / bay lên top bar từ đây.")]
    [SerializeField] private RectTransform mouth;
    [Tooltip("Quầng sáng vàng toả từ miệng rương khi mở (lòng rương trống → trông như đầy vàng).")]
    [SerializeField] private Image mouthGlow;

    [Header("Fx")]
    [SerializeField] private RectTransform fxLayer;
    [SerializeField] private Image shockwave;
    [SerializeField] private float shockwaveScale = 3.2f;
    [SerializeField] private Sprite gatherSprite;
    [SerializeField] private int gatherCount = 14;
    [SerializeField] private Vector2 gatherRadius = new(360f, 620f);
    [SerializeField] private Sprite streakSprite;
    [SerializeField] private int streakCount = 12;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private int fountainCount = 14;

    [Header("Upgrade")]
    [Tooltip("Chớp sáng che rương lúc đổi bậc (ảnh glow trắng, nằm trên rương).")]
    [SerializeField] private Image upgradeFlash;
    [SerializeField] private float upgradeStep = 0.55f;
    [SerializeField] private float upgradeHop = 70f;
    [Tooltip("Coin phun thêm mỗi bậc nâng cấp (cộng dồn theo bậc).")]
    [SerializeField] private int upgradeFountain = 6;

    [Header("Timing")]
    [SerializeField] private float dropHeight = 900f;
    [SerializeField] private float dropDuration = 0.38f;
    [SerializeField] private float shakeAt = 0.75f;
    [SerializeField] private int shakes = 3;
    [SerializeField] private float shakeGap = 0.26f;
    [SerializeField] private float shakeAngle = 6f;
    [SerializeField] private float idleBob = 10f;

    [Header("Sound")]
    [SerializeField] private string soundDrop = AudioKeys.SFX_CAR_PARK;
    [SerializeField] private string soundShake = AudioKeys.SFX_KEY_UNLOCK;
    [SerializeField] private string soundOpen = AudioKeys.SFX_REWARD_GIFTBOX;

    private readonly List<Image> pool = new();
    private readonly List<Tween> loops = new();
    private RectTransform rt;
    private Vector2 basePos;
    private bool cached;
    private int tier;

    /// <summary>Thời điểm bật nắp (tính từ đầu CreateIntro).</summary>
    public float OpenAt => shakeAt + Mathf.Max(0, shakes) * shakeGap + 0.12f;

    public int TierCount => Mathf.Max(1, tiers.Length);
    public int CurrentTier => tier;

    public Transform Mouth => mouth != null ? mouth : transform;

    public event Action Opened;

    private void OnDisable() => KillLoops();

    private void Cache()
    {
        if (cached) return;
        cached = true;
        rt = (RectTransform)transform;
        basePos = rt.anchoredPosition;
    }

    public void ResetState()
    {
        Cache();
        KillLoops();

        rt.DOKill();
        rt.anchoredPosition = basePos + new Vector2(0f, dropHeight);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        tier = 0;
        SetSprite(TierSprite(0, false));

        if (upgradeFlash != null)
        {
            upgradeFlash.DOKill();
            upgradeFlash.rectTransform.DOKill();
            upgradeFlash.rectTransform.localScale = Vector3.zero;
            SetAlpha(upgradeFlash, 0f);
        }

        if (shadow != null)
        {
            shadow.DOKill();
            shadow.rectTransform.DOKill();
            shadow.rectTransform.localScale = Vector3.one * 0.3f;
            SetAlpha(shadow, 0f);
        }

        if (mouthGlow != null)
        {
            mouthGlow.rectTransform.DOKill();
            mouthGlow.rectTransform.localScale = Vector3.zero;
        }

        if (shockwave != null)
        {
            shockwave.DOKill();
            shockwave.rectTransform.DOKill();
            shockwave.rectTransform.localScale = Vector3.zero;
            SetAlpha(shockwave, 0f);
        }

        foreach (Image image in pool)
        {
            image.DOKill();
            image.rectTransform.DOKill();
            image.gameObject.SetActive(false);
        }
    }

    public Sequence CreateIntro()
    {
        Cache();
        Sequence s = DOTween.Sequence();

        // Rơi xuống
        s.Insert(0f, rt.DOAnchorPos(basePos, dropDuration).SetEase(Ease.InQuad));
        if (shadow != null)
        {
            s.Insert(0f, shadow.rectTransform.DOScale(1f, dropDuration).SetEase(Ease.InQuad));
            s.Insert(0f, shadow.DOFade(shadowAlpha, dropDuration));
        }

        // Chạm đất: nén rồi nảy như thạch
        float land = dropDuration;
        s.InsertCallback(land, () => PlaySound(soundDrop));
        s.Insert(land, rt.DOScale(new Vector3(1.2f, 0.78f, 1f), 0.07f).SetEase(Ease.OutQuad));
        s.Insert(land + 0.07f, rt.DOScale(Vector3.one, 0.45f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
        if (shadow != null) s.Insert(land, shadow.rectTransform.DOPunchScale(new Vector3(0.15f, 0f, 0f), 0.3f, 4, 0.5f));

        s.InsertCallback(land + 0.1f, Gather);

        // Rung lấy đà, mạnh dần
        for (int i = 0; i < shakes; i++)
        {
            float at = shakeAt + i * shakeGap;
            float k = 1f + i * 0.6f;
            s.InsertCallback(at, () => PlaySound(soundShake));
            s.Insert(at, rt.DOPunchRotation(new Vector3(0f, 0f, shakeAngle * k), 0.22f, 10, 0.5f));
            s.Insert(at, rt.DOPunchAnchorPos(new Vector2(0f, 10f * k), 0.22f, 2, 0.5f));
        }

        // Co lại lấy đà rồi BẬT NẮP
        float open = OpenAt;
        s.Insert(open - 0.12f, rt.DOScale(new Vector3(0.88f, 1.1f, 1f), 0.12f).SetEase(Ease.OutQuad));
        s.InsertCallback(open, Open);
        s.Insert(open, rt.DOScale(new Vector3(1.18f, 0.9f, 1f), 0.08f).SetEase(Ease.OutQuad));
        s.Insert(open + 0.08f, rt.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
        s.InsertCallback(open + 0.6f, StartIdle);

        return s;
    }

    // ================= NÂNG CẤP =================

    /// <summary>
    /// Nâng rương lên bậc <paramref name="toTier"/> lần lượt từng bậc. Mỗi bậc: nén lấy đà → bật nhảy →
    /// ở đỉnh chớp trắng che + đổi rương bậc kế + sóng/tia/phun coin → rơi xuống nảy. Bậc sau nhảy cao & phun nhiều hơn.
    /// <paramref name="onStep"/>(bậc vừa lên) gọi đúng lúc đổi rương.
    /// </summary>
    public Sequence CreateUpgrade(int toTier, Action<int> onStep)
    {
        Cache();
        KillLoops();
        rt.DOKill();
        rt.anchoredPosition = basePos;
        rt.localScale = Vector3.one;

        Sequence s = DOTween.Sequence();
        toTier = Mathf.Clamp(toTier, 0, TierCount - 1);
        int from = tier;
        float t = 0f;

        for (int k = from + 1; k <= toTier; k++)
        {
            int step = k;
            bool last = k == toTier;
            float power = 1f + (k - from - 1) * 0.3f;

            s.Insert(t, rt.DOScale(new Vector3(1.14f, 0.84f, 1f), 0.1f).SetEase(Ease.OutQuad));               // nén lấy đà
            s.Insert(t + 0.1f, rt.DOScale(new Vector3(0.9f, 1.12f, 1f), 0.12f).SetEase(Ease.OutQuad));        // vươn lên
            s.Insert(t + 0.1f, rt.DOAnchorPosY(basePos.y + upgradeHop * power, 0.16f).SetEase(Ease.OutQuad)); // bật nhảy
            s.InsertCallback(t + 0.22f, () => Upgrade(step, power, onStep));                                 // đỉnh: đổi rương
            s.Insert(t + 0.22f, rt.DOScale(Vector3.one * 1.12f, 0.08f).SetEase(Ease.OutQuad));
            s.Insert(t + 0.26f, rt.DOAnchorPosY(basePos.y, 0.14f).SetEase(Ease.InQuad));                      // rơi xuống
            s.Insert(t + 0.4f, rt.DOScale(new Vector3(1.16f, 0.84f, 1f), 0.06f).SetEase(Ease.OutQuad));       // chạm đất
            if (last) s.Insert(t + 0.46f, rt.DOScale(Vector3.one, 0.45f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
            else s.Insert(t + 0.46f, rt.DOScale(Vector3.one, 0.08f).SetEase(Ease.OutQuad));

            t += upgradeStep;
        }

        s.InsertCallback(Mathf.Max(0f, t - upgradeStep) + 0.9f, StartIdle);
        return s;
    }

    private void Upgrade(int step, float power, Action<int> onStep)
    {
        tier = step;
        SetSprite(TierSprite(step, true));
        PlaySound(soundOpen);

        if (upgradeFlash != null)
        {
            RectTransform f = upgradeFlash.rectTransform;
            f.DOKill();
            upgradeFlash.DOKill();
            f.localScale = Vector3.one * 0.6f;
            SetAlpha(upgradeFlash, 1f);
            f.DOScale(1.6f * power, 0.4f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(f.gameObject);
            upgradeFlash.DOFade(0f, 0.35f).SetDelay(0.08f).SetUpdate(true).SetLink(f.gameObject);
        }

        Shockwave();
        Streaks();
        Fountain(fountainCount / 2 + upgradeFountain * step);
        onStep?.Invoke(step);
    }

    private Sprite TierSprite(int index, bool open)
    {
        if (tiers == null || tiers.Length == 0) return null;
        Tier t = tiers[Mathf.Clamp(index, 0, tiers.Length - 1)];
        return open ? t.open : t.closed;
    }

    // ================= MỞ NẮP =================

    private void Open()
    {
        SetSprite(TierSprite(tier, true));
        PlaySound(soundOpen);

        if (mouthGlow != null)
        {
            RectTransform g = mouthGlow.rectTransform;
            g.DOScale(1.25f, 0.18f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(g.gameObject)
                .OnComplete(() =>
                {
                    g.DOScale(1f, 0.25f).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(g.gameObject);
                    loops.Add(g.DOScale(1.12f, 0.8f).SetDelay(0.25f).SetEase(Ease.InOutSine)
                        .SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(g.gameObject));
                });
        }
        Shockwave();
        Streaks();
        Fountain(fountainCount);
        Opened?.Invoke();
    }

    private void StartIdle()
    {
        if (idleBob <= 0f) return;
        loops.Add(rt.DOAnchorPosY(basePos.y + idleBob, 1.1f)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
    }

    private void SetSprite(Sprite sprite)
    {
        if (chest == null || sprite == null) return;
        chest.sprite = sprite;
        chest.rectTransform.sizeDelta = sprite.rect.size * artScale;
    }

    // ================= FX =================

    private Vector2 Center => fxLayer != null ? (Vector2)fxLayer.InverseTransformPoint(Mouth.position) : Vector2.zero;

    private void Shockwave()
    {
        if (shockwave == null) return;

        RectTransform ring = shockwave.rectTransform;
        if (fxLayer != null && ring.parent == fxLayer) ring.anchoredPosition = Center;
        ring.localScale = Vector3.one * 0.35f;
        SetAlpha(shockwave, 1f);
        ring.DOScale(shockwaveScale, 0.6f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(ring.gameObject);
        shockwave.DOFade(0f, 0.45f).SetDelay(0.15f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(ring.gameObject);
    }

    private void Gather()
    {
        if (gatherSprite == null || fxLayer == null) return;

        Vector2 center = Center;
        for (int i = 0; i < gatherCount; i++)
        {
            Image image = Get(gatherSprite);
            RectTransform r = image.rectTransform;

            float angle = (360f / gatherCount * i + UnityEngine.Random.Range(-10f, 10f)) * Mathf.Deg2Rad;
            Vector2 from = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * UnityEngine.Random.Range(gatherRadius.x, gatherRadius.y);
            float size = UnityEngine.Random.Range(40f, 74f);
            float delay = UnityEngine.Random.Range(0f, 0.35f);
            float duration = UnityEngine.Random.Range(0.45f, 0.6f);

            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = from;
            r.localScale = Vector3.zero;
            r.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 90f));
            image.color = new Color(1f, 0.9f, 0.45f, 1f);

            Sequence s = DOTween.Sequence().SetTarget(image).SetUpdate(true).SetLink(image.gameObject);
            s.Insert(delay, r.DOScale(1f, duration * 0.35f).SetEase(Ease.OutBack));
            s.Insert(delay, r.DOAnchorPos(center + (from - center) * 0.08f, duration).SetEase(Ease.InCubic));
            s.Insert(delay, r.DOLocalRotate(new Vector3(0f, 0f, 180f), duration, RotateMode.LocalAxisAdd));
            s.Insert(delay + duration * 0.7f, r.DOScale(0.2f, duration * 0.3f).SetEase(Ease.InQuad));
            s.Insert(delay + duration * 0.75f, image.DOFade(0f, duration * 0.25f));
            s.OnComplete(() => image.gameObject.SetActive(false));
        }
    }

    private void Streaks()
    {
        if (streakSprite == null || fxLayer == null) return;

        Vector2 center = Center;
        float offset = UnityEngine.Random.Range(0f, 360f);

        for (int i = 0; i < streakCount; i++)
        {
            Image image = Get(streakSprite);
            RectTransform r = image.rectTransform;

            float angle = offset + 360f / streakCount * i + UnityEngine.Random.Range(-8f, 8f);
            Vector2 dir = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            float length = UnityEngine.Random.Range(180f, 300f);
            float width = UnityEngine.Random.Range(22f, 34f);
            float duration = UnityEngine.Random.Range(0.38f, 0.5f);

            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(width, 10f);
            r.anchoredPosition = center + dir * 110f;
            r.localScale = Vector3.one;
            r.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            image.color = i % 3 == 0 ? new Color(1f, 0.95f, 0.6f, 1f) : Color.white;

            Sequence s = DOTween.Sequence().SetTarget(image).SetUpdate(true).SetLink(image.gameObject);
            s.Insert(0f, r.DOAnchorPos(center + dir * UnityEngine.Random.Range(500f, 620f), duration).SetEase(Ease.OutCubic));
            s.Insert(0f, r.DOSizeDelta(new Vector2(width, length), duration * 0.35f).SetEase(Ease.OutQuad));
            s.Insert(duration * 0.35f, r.DOSizeDelta(new Vector2(width * 0.5f, 20f), duration * 0.65f).SetEase(Ease.InQuad));
            s.Insert(duration * 0.5f, image.DOFade(0f, duration * 0.5f));
            s.OnComplete(() => image.gameObject.SetActive(false));
        }
    }

    /// <summary>Coin phun vồng lên khỏi miệng rương rồi rơi toả 2 bên, mờ dần.</summary>
    private void Fountain(int fountainCount)
    {
        if (coinSprite == null || fxLayer == null) return;

        Vector2 center = Center;
        for (int i = 0; i < fountainCount; i++)
        {
            Image image = Get(coinSprite);
            RectTransform r = image.rectTransform;

            float side = i % 2 == 0 ? -1f : 1f;
            float size = UnityEngine.Random.Range(62f, 92f);
            float delay = i * 0.025f;
            float duration = UnityEngine.Random.Range(0.7f, 0.95f);
            Vector2 end = center + new Vector2(side * UnityEngine.Random.Range(90f, 360f), UnityEngine.Random.Range(-320f, -170f));

            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = center;
            r.localScale = Vector3.zero;
            r.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-30f, 30f));
            image.color = Color.white;
            image.preserveAspect = true;

            Sequence s = DOTween.Sequence().SetTarget(image).SetUpdate(true).SetLink(image.gameObject);
            s.Insert(delay, r.DOScale(1f, 0.12f).SetEase(Ease.OutBack));
            s.Insert(delay, r.DOJumpAnchorPos(end, UnityEngine.Random.Range(260f, 460f), 1, duration).SetEase(Ease.Linear));
            s.Insert(delay, r.DOLocalRotate(new Vector3(0f, 0f, side * -UnityEngine.Random.Range(180f, 420f)), duration, RotateMode.LocalAxisAdd));
            s.Insert(delay + duration * 0.7f, image.DOFade(0f, duration * 0.3f));
            s.OnComplete(() => image.gameObject.SetActive(false));
        }
    }

    private Image Get(Sprite sprite)
    {
        Image image = null;
        foreach (Image p in pool)
        {
            if (p.gameObject.activeSelf) continue;
            image = p;
            break;
        }

        if (image == null)
        {
            var go = new GameObject("Fx", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(fxLayer, false);
            image = go.GetComponent<Image>();
            image.raycastTarget = false;
            pool.Add(image);
        }

        RectTransform r = image.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        image.sprite = sprite;
        image.preserveAspect = false;
        image.gameObject.SetActive(true);
        r.SetAsLastSibling();
        return image;
    }

    private void KillLoops()
    {
        foreach (Tween t in loops) t?.Kill();
        loops.Clear();
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private static void PlaySound(string key)
    {
        if (!string.IsNullOrEmpty(key) && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(key);
    }
}
