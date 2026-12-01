using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thanh tiến độ tới mốc mở khoá tiếp theo trong WinBox (port DemoWinUnlock của DrinkPacking):
/// pop → fill chạy từ before → after → chạm mốc: rương quà nhỏ trong ô rung → bay ra màn nhận thưởng giữa
/// màn hình (WinGiftReveal, qua WinBox) → nhận coin / booster → thanh rút về 0, rương mới bật vào ô.
/// </summary>
public class WinUnlock : MonoBehaviour
{
    private class Milestone
    {
        public int level;
        public Sprite icon;
        public int coin;
        public bool gift;
        public List<WinUnlockData.BoosterReward> boosters = new();

        public bool HasReward => coin > 0 || boosters.Count > 0;
    }

    public const string GiftKey = "WinUnlockGift_";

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
    [Tooltip("Nhận quà xong (coin / booster đã về đích) chờ bao lâu thì thanh rút về 0 sang mốc kế.")]
    [SerializeField] private float rolloverAfterCoins = 0.3f;
    [Tooltip("Dự phòng khi không có ai lo cho coin bay (WinBox): nhận quà xong chờ bao lâu thì sang mốc kế.")]
    [SerializeField] private float rolloverDelay = 0.9f;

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

    /// <summary>Lần này chạm mốc và có quà chưa nhận → sẽ mở màn nhận thưởng (WinBox chờ xong mới hiện nút).</summary>
    public bool WillClaim => IsReached && next.HasReward && !GamePrefs.Get(GiftKey + next.level, false);

    public event Action<Transform> OnUnlockBurst;

    /// <summary>
    /// Nhận quà của mốc (rương nhỏ trong ô = điểm bay ra, phần thưởng ĐÃ LƯU, gọi khi nhận xong).
    /// Có người nghe (WinBox) → mở màn nhận thưởng + cho coin / booster bay rồi gọi callback.
    /// Không ai nghe → chỉ báo đổi coin.
    /// </summary>
    public event Action<Transform, WinGift, Action> GiftClaimed;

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

        ApplyMilestone();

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

        SetProgress(before);
        transform.localScale = Vector3.zero;
    }

    /// <summary>Icon / nhãn "+coin" / NEW UNLOCK / số quà theo mốc <see cref="next"/> (icon đang khoá = ẩn).</summary>
    private void ApplyMilestone()
    {
        bool coinGift = next.gift && giftCoinIcon != null;
        Sprite icon = coinGift ? giftCoinIcon : next.icon;

        if (imgIcon != null)
        {
            imgIcon.DOKill();
            imgIcon.transform.DOKill();
            imgIcon.sprite = icon;
            imgIcon.enabled = icon != null;
            imgIcon.color = iconLocked;
            imgIcon.preserveAspect = true;
            imgIcon.transform.localScale = Vector3.one;
        }

        if (reward != null)
        {
            reward.DOKill();
            reward.gameObject.SetActive(next.coin > 0 && !coinGift);
            reward.localScale = Vector3.one;
        }

        if (txtReward != null) txtReward.text = "+" + next.coin;

        if (newBadge != null)
        {
            newBadge.transform.DOKill();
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

        var gift = new Milestone { level = level, coin = data.giftCoin, gift = true };
        if (data.giftBoosters != null) gift.boosters.AddRange(data.giftBoosters);
        return gift;
    }

    private List<Milestone> BuildMilestones()
    {
        var list = new List<Milestone>();

        foreach (WinUnlockData.Entry e in data.entries)
        {
            if (e == null || e.level <= 1) continue;
            if (list.Exists(m => m.level == e.level)) continue;
            var m = new Milestone { level = e.level, icon = e.icon, coin = e.coin };
            if (e.boosters != null) m.boosters.AddRange(e.boosters);
            list.Add(m);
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
        if (IsReached)
        {
            AppendFull(seq);     // 1. đầy thanh
            AppendUnlock(seq);   // 2. mở khoá → 3. khoe quà (dừng) → 4. thu về (Collect) → 5. sang mốc mới
        }

        return seq;
    }

    /// <summary>Thanh vừa đầy: cả thanh + chữ "5/5" nảy lên như vừa nạp đầy.</summary>
    private void AppendFull(Sequence seq)
    {
        Transform bar = fill != null && fill.parent != null ? fill.parent.parent : null;
        if (bar != null) seq.Append(bar.DOPunchScale(new Vector3(0.06f, 0.22f, 0f), 0.35f, 6, 0.6f));
        if (txtCount != null) seq.Join(txtCount.transform.DOPunchScale(Vector3.one * 0.3f, 0.35f, 6, 0.6f));
    }

    /// <summary>
    /// Đã nhận quà → sang mốc kế: coin trong ô thu nhỏ biến mất, tia sáng tắt, thanh rút về 0,
    /// chữ "0/N", ổ khoá mới bật vào ô rồi lắc như cũ.
    /// </summary>
    private void PlayRollover(float delay)
    {
        if (next == null) return;

        Milestone upcoming = FindNext(next.level, out int prev);
        if (upcoming == null) return;

        int nextTotal = Mathf.Max(1, upcoming.level - Mathf.Max(1, prev));
        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        s.AppendInterval(delay);

        if (imgIcon != null) s.Append(imgIcon.transform.DOScale(0f, 0.25f).SetEase(Ease.InBack));
        if (unlockShine != null) s.Join(unlockShine.DOScale(0f, 0.3f).SetEase(Ease.InQuad));
        if (newBadge != null && newBadge.activeSelf) s.Join(newBadge.transform.DOScale(0f, 0.25f).SetEase(Ease.InBack));
        if (reward != null && reward.gameObject.activeSelf) s.Join(reward.DOScale(0f, 0.25f).SetEase(Ease.InBack));

        // Thanh rút về 0 (chỉ fill, chữ giữ "N/N" tới khi đổi mốc)
        s.Append(DOVirtual.Float(1f, 0f, 0.4f, r => SetFill(r)).SetEase(Ease.InOutCubic));

        s.AppendCallback(() =>
        {
            next = upcoming;
            total = nextTotal;
            before = after = 0;
            ApplyMilestone();
            if (newBadge != null && newBadge.activeSelf) newBadge.transform.localScale = Vector3.zero;
            if (reward != null && reward.gameObject.activeSelf) reward.localScale = Vector3.zero;
            SetProgress(0f);
            if (txtCount != null) txtCount.transform.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6, 0.6f).SetUpdate(true);

            if (lockIcon == null) return;
            lockIcon.DOKill();
            lockIcon.localRotation = Quaternion.identity;
            lockIcon.localScale = Vector3.zero;
            lockIcon.gameObject.SetActive(true);
        });

        if (lockIcon != null) s.Append(lockIcon.DOScale(lockScale, 0.35f).SetEase(Ease.OutBack, 2.5f));
        if (newBadge != null) s.Join(newBadge.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f));
        if (reward != null) s.Join(reward.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f));
        s.AppendCallback(() =>
        {
            if (lockWiggle != null) lockWiggle.enabled = true;
        });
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

    /// <summary>
    /// 2. Rương quà nhỏ trong ô rung mạnh dần lấy đà → ô chớp sáng, rương nhỏ biến khỏi ô đúng lúc rương to
    /// bay ra màn nhận thưởng giữa màn hình (WinBox / WinGiftReveal).
    /// </summary>
    private void AppendUnlock(Sequence seq)
    {
        if (lockWiggle != null) seq.AppendCallback(() => lockWiggle.enabled = false);

        if (lockIcon != null)
        {
            for (int i = 0; i < 3; i++)
                seq.Append(lockIcon.DOPunchRotation(new Vector3(0f, 0f, 10f + i * 6f), 0.2f, 10, 0.5f));
            seq.Append(lockIcon.DOScale(lockIcon.localScale * 1.25f, 0.12f).SetEase(Ease.OutQuad));
        }

        seq.AppendCallback(() => PlaySound(soundUnlock));

        if (unlockFlash != null)
        {
            float at = seq.Duration(false);
            seq.Insert(at, unlockFlash.DOFade(1f, 0.06f));
            seq.Insert(at + 0.06f, unlockFlash.DOFade(0f, 0.35f));
        }

        seq.AppendCallback(Collect);
    }

    /// <summary>
    /// Nhận quà: lưu coin + booster, rương nhỏ rời ô → WinBox mở màn nhận thưởng.
    /// Nhận xong (coin / booster bay về đích) → sang mốc mới (thanh rút về 0, rương mới).
    /// </summary>
    private void Collect()
    {
        Transform from = lockIcon != null ? lockIcon : transform;
        bool shown = Claim(from, () => PlayRollover(rolloverAfterCoins));
        if (lockIcon != null) lockIcon.localScale = Vector3.zero;   // rương to đã thay chỗ rương nhỏ
        if (!shown) PlayRollover(rolloverDelay);
    }

    /// <summary>Quà của mốc — chỉ nhận 1 lần mỗi mốc. true = WinBox đang diễn nhận thưởng (sẽ gọi <paramref name="onDone"/>).</summary>
    private bool Claim(Transform from, Action onDone)
    {
        if (next == null || !next.HasReward) return false;

        string key = GiftKey + next.level;
        if (GamePrefs.Get(key, false)) return false;

        GamePrefs.Set(key, true);

        var gift = new WinGift { coin = Mathf.Max(0, next.coin) };
        gift.boosters.AddRange(next.boosters);

        // Lưu ngay (an toàn nếu thoát giữa chừng); số trên thanh coin tăng khi coin bay tới.
        if (gift.coin > 0) UseProfile.Coin += gift.coin;
        foreach (WinUnlockData.BoosterReward b in gift.boosters)
            if (b != null && b.amount > 0) UseProfile.AddBooster(b.type, b.amount);

        if (GiftClaimed == null)
        {
            if (EventDispatcher.EventDispatcher.HasInstance()) EventDispatcher.EventDispatcher.Instance.PostEvent(EventID.CHANGE_COIN);
            return false;
        }

        GiftClaimed(from, gift, onDone);
        return true;
    }

    /// <summary>
    /// Fill giữ nguyên kích thước đầy đủ (không co giãn sprite 9-slice → không méo đầu bo),
    /// chỉ TRƯỢT từ trái sang trong khung cắt (RectMask2D trên cha): ratio 0 = khuất hẳn, 1 = đầy.
    /// </summary>
    private void SetProgress(float value)
    {
        SetCount(Mathf.RoundToInt(value));
        SetFill(Mathf.Clamp01(value / total));
    }

    private void SetFill(float ratio)
    {
        if (fill == null) return;

        var track = fill.parent as RectTransform;
        float width = track != null ? track.rect.width : 0f;
        ratio = Mathf.Clamp01(ratio);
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
