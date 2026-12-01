using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh tiến độ tới mốc mở khoá tiếp theo trong WinBox (port DemoWinUnlock của DrinkPacking):
/// pop → fill chạy từ before → after → chạm mốc thì khoá rung, vỡ, icon sáng + nhận coin thưởng.
/// </summary>
public class WinUnlock : MonoBehaviour
{
    private class Milestone
    {
        public int level;
        public Sprite icon;
        public int coin;
        public bool gift;
    }

    private const string GiftKey = "WinUnlockGift_";

    [SerializeField] private WinUnlockData data;

    [Header("View")]
    [SerializeField] private TMP_Text txtCount;
    [SerializeField] private RectTransform fill;
    [SerializeField] private RectTransform fillSweep;
    [SerializeField] private Image imgIcon;
    [SerializeField] private RectTransform lockIcon;
    [SerializeField] private UIShakeLoop lockWiggle;
    [SerializeField] private RectTransform unlockShine;
    [SerializeField] private Image unlockFlash;
    [SerializeField] private RectTransform reward;
    [SerializeField] private TMP_Text txtReward;
    [SerializeField] private GameObject newBadge;
    [SerializeField] private Sprite giftCoinIcon;
    [Tooltip("Chữ số coin quà (vd 100) — chỉ dùng làm mẫu cho chữ \"+100\" nổi lên khi nhận.")]
    [SerializeField] private TMP_Text txtGiftCoin;
    [Tooltip("Hiện số coin quà trên ô khi chưa mở khoá.")]
    [SerializeField] private bool showGiftAmount;

    [Header("Look")]
    [SerializeField] private Color iconLocked = new(1f, 1f, 1f, 0f);
    [SerializeField] private float minFillWidth = 64f;

    [Header("Motion")]
    [SerializeField] private float popDuration = 0.3f;
    [SerializeField] private float fillDelay = 0.15f;
    [SerializeField] private float fillDuration = 0.6f;
    [SerializeField] private float unlockHold = 0.5f;

    [Header("Sound")]
    [SerializeField] private string soundUnlock = AudioKeys.SFX_REWARD_GIFTBOX;

    private Milestone next;
    private int total;
    private int before;
    private int after;
    private bool lockCached;
    private Vector3 lockScale = Vector3.one;

    public bool IsShown => next != null;
    public bool IsReached => next != null && after >= total;

    public event Action<Transform> OnUnlockBurst;

    /// <summary>
    /// Nhận coin quà của mốc (vị trí bay ra, số coin). Có người nghe (WinBox) → coin đã được LƯU,
    /// người nghe lo cho coin bay lên thanh coin + cập nhật số. Không ai nghe → cộng + báo đổi coin ngay.
    /// </summary>
    public event Action<Transform, int> GiftClaimed;

    [Header("Gift Fx")]
    [Tooltip("Chữ \"+100\" nổi lên khi nhận quà: bay cao (px) / thời gian.")]
    [SerializeField] private Vector2 floatText = new(150f, 0.9f);

    /// <param name="playedLevel">Level vừa thắng (1-based).</param>
    public void Setup(int playedLevel)
    {
        int prev = 1;
        next = data != null ? FindNext(playedLevel, out prev) : null;
        gameObject.SetActive(next != null);
        if (next == null) return;

        prev = Mathf.Max(1, prev);
        total = Mathf.Max(1, next.level - prev);
        before = Mathf.Clamp(playedLevel - prev, 0, total);
        after = Mathf.Clamp(playedLevel + 1 - prev, 0, total);

        bool coinGift = next.gift && giftCoinIcon != null;
        Sprite icon = coinGift ? giftCoinIcon : next.icon;

        if (imgIcon != null)
        {
            imgIcon.sprite = icon;
            imgIcon.enabled = icon != null;
            imgIcon.color = iconLocked;
            imgIcon.preserveAspect = true;
            imgIcon.transform.localScale = Vector3.one;
        }

        if (lockIcon != null)
        {
            lockIcon.DOKill();
            if (!lockCached)
            {
                lockCached = true;
                lockScale = lockIcon.localScale;
            }
            lockIcon.localScale = lockScale;
            lockIcon.localRotation = Quaternion.identity;
            lockIcon.gameObject.SetActive(true);
        }

        if (lockWiggle != null) lockWiggle.enabled = true;
        if (fillSweep != null) fillSweep.gameObject.SetActive(false);

        if (unlockShine != null)
        {
            unlockShine.localScale = Vector3.zero;
            unlockShine.localRotation = Quaternion.identity;
        }

        if (unlockFlash != null) SetAlpha(unlockFlash, 0f);

        if (reward != null)
        {
            reward.gameObject.SetActive(next.coin > 0 && !coinGift);
            reward.localScale = Vector3.one;
        }

        if (txtReward != null) txtReward.text = "+" + next.coin;

        if (newBadge != null)
        {
            newBadge.SetActive(!next.gift);
            newBadge.transform.localScale = Vector3.one;
            newBadge.transform.localRotation = Quaternion.identity;
        }

        if (txtGiftCoin != null)
        {
            txtGiftCoin.gameObject.SetActive(coinGift && showGiftAmount);
            txtGiftCoin.text = next.coin.ToString();
            txtGiftCoin.transform.localScale = Vector3.one;
        }

        SetProgress(before);
        transform.localScale = Vector3.zero;
    }

    private Milestone FindNext(int playedLevel, out int prev)
    {
        prev = 1;
        foreach (Milestone m in BuildMilestones())
        {
            if (m.level > playedLevel) return m;
            prev = m.level;
        }

        int step = Mathf.Max(1, data.giftEvery);
        int last = prev;
        int k = Mathf.Max(1, (playedLevel - last) / step + 1);
        int level = last + k * step;
        prev = level - step;

        return new Milestone { level = level, coin = data.giftCoin, gift = true };
    }

    private List<Milestone> BuildMilestones()
    {
        var list = new List<Milestone>();

        foreach (WinUnlockData.Entry e in data.entries)
        {
            if (e == null || e.level <= 1) continue;
            if (list.Exists(m => m.level == e.level)) continue;
            list.Add(new Milestone { level = e.level, icon = e.icon, coin = e.coin });
        }

        list.Sort((a, b) => a.level.CompareTo(b.level));
        return list;
    }

    public Sequence Build()
    {
        Sequence seq = DOTween.Sequence();
        if (next == null) return seq;

        seq.Append(transform.DOScale(1f, popDuration).SetEase(Ease.OutBack, 2f));
        seq.AppendInterval(fillDelay);
        seq.Append(DOVirtual.Float(before, after, fillDuration, SetProgress).SetEase(Ease.OutCubic));
        if (fillSweep != null && fill != null && after > before) seq.Join(BuildSweep());
        seq.AppendCallback(() => SetCount(after));
        if (IsReached) AppendUnlock(seq);

        return seq;
    }

    private Tween BuildSweep()
    {
        return DOVirtual.Float(0f, 1f, fillDuration + 0.2f, t =>
            {
                // Vệt sáng chỉ quét phần fill đang lộ (fill trượt: phần lộ = mép phải của fill).
                float w = fillSweep.rect.width;
                float full = fill.rect.width;
                float visible = full + fill.anchoredPosition.x;
                fillSweep.anchoredPosition = new Vector2(Mathf.Lerp(full - visible - w, full + w, t), 0f);
            })
            .SetEase(Ease.InOutSine)
            .OnStart(() => fillSweep.gameObject.SetActive(true))
            .OnComplete(() => fillSweep.gameObject.SetActive(false));
    }

    private void AppendUnlock(Sequence seq)
    {
        if (lockWiggle != null) seq.AppendCallback(() => lockWiggle.enabled = false);

        if (lockIcon != null)
        {
            seq.Append(lockIcon.DOShakeRotation(0.4f, new Vector3(0f, 0f, 25f), 12, 0f));
            seq.AppendCallback(() => PlaySound(soundUnlock));
            seq.Append(lockIcon.DOScale(lockIcon.localScale * 1.3f, 0.12f).SetEase(Ease.OutQuad));
            seq.Append(lockIcon.DOScale(0f, 0.2f).SetEase(Ease.InBack));
        }
        else
        {
            seq.AppendCallback(() => PlaySound(soundUnlock));
        }

        Transform burstAt = imgIcon != null ? imgIcon.transform : transform;
        float burst = seq.Duration(false);

        seq.InsertCallback(burst, () =>
        {
            Claim();
            OnUnlockBurst?.Invoke(burstAt);
        });

        if (unlockShine != null)
        {
            seq.Insert(burst, unlockShine.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
            seq.Insert(burst, unlockShine.DOLocalRotate(new Vector3(0f, 0f, 90f), unlockHold + 0.35f, RotateMode.LocalAxisAdd));
        }

        if (unlockFlash != null)
        {
            seq.Insert(burst, unlockFlash.DOFade(1f, 0.06f));
            seq.Insert(burst + 0.06f, unlockFlash.DOFade(0f, 0.35f));
        }

        if (newBadge != null && newBadge.activeSelf)
            seq.Insert(burst + 0.15f, newBadge.transform.DOPunchScale(Vector3.one * 0.3f, 0.45f, 7, 0.5f));

        if (imgIcon != null)
        {
            seq.Insert(burst, imgIcon.DOColor(Color.white, 0.3f));
            seq.Insert(burst, imgIcon.transform.DOPunchScale(Vector3.one * 0.22f, 0.45f, 7, 0.5f));
        }

        if (reward != null && reward.gameObject.activeSelf)
            seq.Insert(burst + 0.1f, reward.DOPunchScale(Vector3.one * 0.35f, 0.45f, 7, 0.5f));

        if (txtGiftCoin != null && txtGiftCoin.gameObject.activeSelf)
            seq.Insert(burst + 0.1f, txtGiftCoin.transform.DOPunchScale(Vector3.one * 0.35f, 0.45f, 7, 0.5f));

        seq.AppendInterval(unlockHold);
    }

    /// <summary>Coin thưởng của mốc — chỉ nhận 1 lần mỗi mốc.</summary>
    private void Claim()
    {
        if (next == null || next.coin <= 0) return;

        string key = GiftKey + next.level;
        if (GamePrefs.Get(key, false)) return;

        GamePrefs.Set(key, true);
        Transform from = imgIcon != null ? imgIcon.transform : transform;
        FloatText("+" + next.coin, from);

        if (GiftClaimed == null)
        {
            WinBox.GrantCoin(next.coin);
            return;
        }

        UseProfile.Coin += next.coin;   // lưu ngay; số trên thanh coin tăng dần khi coin bay tới
        GiftClaimed(from, next.coin);
    }

    /// <summary>Chữ "+100" nổi lên từ ô quà rồi mờ dần (nhân bản chữ coin sẵn có để cùng font / viền).</summary>
    private void FloatText(string text, Transform from)
    {
        TMP_Text source = txtGiftCoin != null ? txtGiftCoin : txtReward;
        if (source == null || from == null) return;

        TMP_Text t = Instantiate(source, transform);
        t.gameObject.SetActive(true);
        t.text = text;
        t.raycastTarget = false;
        t.transform.position = from.position;
        t.transform.localScale = Vector3.one * 0.6f;
        t.transform.localRotation = Quaternion.identity;

        var rt = (RectTransform)t.transform;
        Color c = t.color;
        Vector2 start = rt.anchoredPosition;

        DOTween.Sequence().SetUpdate(true).SetLink(t.gameObject)
            .Append(rt.DOScale(1.25f, 0.18f).SetEase(Ease.OutBack, 2.5f))
            .Join(rt.DOAnchorPos(start + new Vector2(0f, floatText.x), floatText.y).SetEase(Ease.OutCubic))
            .Insert(0.18f, rt.DOScale(1f, 0.2f))
            .Insert(floatText.y * 0.55f, DOVirtual.Float(1f, 0f, floatText.y * 0.45f, a => t.color = new Color(c.r, c.g, c.b, a)))
            .OnComplete(() => Destroy(t.gameObject));
    }

    /// <summary>
    /// Fill giữ nguyên kích thước đầy đủ (không co giãn sprite 9-slice → không méo đầu bo),
    /// chỉ TRƯỢT từ trái sang trong khung cắt (RectMask2D trên cha): ratio 0 = khuất hẳn, 1 = đầy.
    /// </summary>
    private void SetProgress(float value)
    {
        SetCount(Mathf.RoundToInt(value));
        if (fill == null) return;

        var track = fill.parent as RectTransform;
        float width = track != null ? track.rect.width : 0f;
        float ratio = Mathf.Clamp01(value / total);
        float shown = ratio <= 0f ? 0f : Mathf.Lerp(Mathf.Min(minFillWidth, width), width, ratio);

        fill.gameObject.SetActive(ratio > 0f);
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(1f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.sizeDelta = Vector2.zero;
        fill.anchoredPosition = new Vector2(shown - width, 0f);
    }

    private void SetCount(int value)
    {
        if (txtCount != null) txtCount.text = value + "/" + total;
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
