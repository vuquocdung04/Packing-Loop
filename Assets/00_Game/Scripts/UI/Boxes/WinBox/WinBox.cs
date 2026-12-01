using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Popup thắng (flow DemoWin của DrinkPacking):
/// rương rơi → rung → bật nắp (tia sáng, title, confetti) → đếm coin → thanh mở khoá → thanh x-hệ số + nút.
/// Continue = nhận coin gốc; nút x-hệ số = nhận coin × hệ số mũi tên đang chỉ (không quảng cáo).
/// Nhận xong coin bay từ miệng rương lên thanh coin trên cùng rồi mới gọi next.
/// Độ tối nền chỉnh ở Modules/Popup Catalog (backdropAlpha).
/// </summary>
public class WinBox : BaseBox
{
    public Button btnNext;

    [Header("Total")]
    [SerializeField] private RectTransform totalRoot;
    [SerializeField] private TMP_Text textTotal;
    [Tooltip("Miệng rương — coin bay lên top bar từ đây.")]
    [SerializeField] private Transform totalCoin;
    [SerializeField] private float totalRiseDuration = 0.5f;

    [Header("Title")]
    [SerializeField] private TMP_Text txtDay;
    [SerializeField] private RectTransform ribbon;
    [SerializeField] private Transform title;

    [Header("Chest")]
    [SerializeField] private WinChest chest;
    [SerializeField] private WinCelebration celebration;

    [Header("Juice")]
    [SerializeField] private RectTransform[] shines;
    [SerializeField] private Transform[] decorStars;
    [SerializeField] private RectTransform buttonsRoot;
    [SerializeField] private UIConfettiBurst confetti;
    [SerializeField] private UIBurstEffect sparkle;
    [SerializeField] private float hitPunch = 0.15f;
    [SerializeField] private int totalConfetti = 22;
    [SerializeField] private float buttonBreath = 1.04f;

    [Header("Unlock")]
    [SerializeField] private WinUnlock unlock;
    [Tooltip("Màn nhận quà mốc giữa màn hình (rương bay ra, mở, bung coin / booster, Tap to continue).")]
    [SerializeField] private WinGiftReveal giftReveal;
    [Tooltip("Booster thưởng: bay từ giữa màn hình xuống nút này (Next).")]
    [SerializeField] private float boosterFlyDuration = 0.65f;
    [SerializeField] private float boosterFlyStagger = 0.12f;
    [SerializeField] private string soundBooster = AudioKeys.SFX_BOOSTER_EXTRA;

    [Header("Multiplier")]
    [SerializeField] private WinMultiplier multiplier;
    [SerializeField] private Button btnMulti;
    [SerializeField] private TMP_Text txtMulti;
    [SerializeField] private float multiCountDuration = 0.6f;
    [SerializeField] private float multiNextDelay = 0.5f;

    [Header("Coin → Top Bar")]
    [SerializeField] private WinCoinItem itemPrefab;
    [SerializeField] private Transform itemParent;
    [SerializeField] private Sprite spriteCoin;
    [Tooltip("Số coin bay lên thanh coin trên cùng (tối đa).")]
    [SerializeField] private int barCoinCount = 10;
    [SerializeField] private float barSpawnRadius = 40f;
    [SerializeField] private float barDelayStep = 0.06f;
    [Tooltip("Chờ sau khi coin cuối chạm thanh rồi mới sang level.")]
    [SerializeField] private float barNextDelay = 0.4f;
    [Tooltip("Số coin bay lên top bar khi nhận quà mốc mở khoá (tối đa).")]
    [SerializeField] private int giftCoinCount = 8;
    [Tooltip("Coin quà ra lần lượt, mỗi đồng cách nhau (s).")]
    [SerializeField] private float giftCoinStep = 0.1f;
    [Tooltip("Dự phòng: chạm mốc quà mà quá thời gian này coin chưa về top bar vẫn hiện nút.")]
    [SerializeField] private float giftButtonsTimeout = 4f;

    [Header("Sound")]
    [SerializeField] private string soundReveal = AudioKeys.SFX_WIN;
    [SerializeField] private string soundConfetti;
    [SerializeField] private string soundTick = AudioKeys.COINS;
    [SerializeField] private string soundTotal = AudioKeys.COINS;

    private readonly List<WinCoinItem> items = new();
    private readonly List<Tween> loops = new();
    private Sequence sequence;
    private bool cached;
    private int runningTotal;
    private int coin;
    private int level = -1;
    private float lastTick;
    private Vector3 ribbonScale = Vector3.one;
    private bool granted;
    private bool waitingGift;
    private Action onNext;

    /// <param name="rewardCoin">Coin thắng level (chưa nhân).</param>
    /// <param name="playedLevel">Level vừa thắng (1-based).</param>
    /// <param name="next">Gọi sau khi nhận coin và coin đã bay lên top bar. Null = đóng popup.</param>
    public void Setup(int rewardCoin, int playedLevel = -1, Action next = null)
    {
        coin = Mathf.Max(0, rewardCoin);
        level = playedLevel;
        onNext = next;
    }

    /// <summary>Cộng coin ngay (qua RewardManager nếu có → CoinView tự đếm). Dùng cho quà mốc mở khoá.</summary>
    public static void GrantCoin(int amount)
    {
        if (amount <= 0) return;

        RewardManager reward = GameManager.Instance != null ? GameManager.Instance.rewardManager : null;
        if (reward != null && reward.IsBound(RewardKeys.Coin))
        {
            reward.Grant(RewardKeys.Coin, amount);
            return;
        }

        UseProfile.Coin += amount;
        PostCoinChanged();
    }

    protected override void Init()
    {
        if (btnNext != null) btnNext.onClick.AddListener(OnNext);
        if (btnMulti != null) btnMulti.onClick.AddListener(OnMulti);
        if (multiplier != null) multiplier.Changed += ShowMulti;
        if (unlock != null)
        {
            unlock.OnUnlockBurst += OnUnlockBurst;
            unlock.GiftClaimed += OnGiftClaimed;
        }
    }

    protected override void InitState() => Play();

    protected override void OnDestroy()
    {
        Kill();
        base.OnDestroy();
    }

    // ========== FLOW ==========

    private void Play()
    {
        Cache();
        Kill();
        ResetState();

        sequence = DOTween.Sequence().SetTarget(this).SetUpdate(true).SetLink(gameObject);

        float openAt = 0f;
        if (chest != null)
        {
            chest.ResetState();
            sequence.Insert(0f, chest.CreateIntro());
            openAt = chest.OpenAt;
        }

        sequence.InsertCallback(openAt, Reveal);
        sequence.Insert(openAt, CreateReveal());
        AppendTotal();
        if (unlock != null && unlock.IsShown) sequence.Append(unlock.Build());

        // Chạm mốc quà: nút chỉ hiện khi coin quà đã về top bar (OnGiftClaimed), để không cắt ngang khoảnh khắc nhận quà.
        waitingGift = unlock != null && unlock.IsShown && unlock.WillClaim;
        if (!waitingGift)
        {
            sequence.AppendCallback(ShowButtons);
            return;
        }

        sequence.AppendInterval(giftButtonsTimeout);   // dự phòng: quà không bay vì lý do gì đó vẫn hiện nút
        sequence.AppendCallback(() =>
        {
            if (giftReveal != null && giftReveal.IsOpen) return;   // đang chờ người chơi chạm "Tap to continue"
            ShowButtonsAfterGift();
        });
    }

    private void ShowButtonsAfterGift()
    {
        if (!waitingGift) return;
        waitingGift = false;
        ShowButtons();
    }

    private void Cache()
    {
        if (cached) return;
        cached = true;
        if (ribbon != null) ribbonScale = ribbon.localScale;
    }

    private void ResetState()
    {
        if (txtDay != null) txtDay.text = LocalizationManager.Get(LocalizationKeys.UI_LEVEL, level > 0 ? level : UseProfile.Level);
        if (celebration != null) celebration.ResetState();

        if (ribbon != null)
        {
            ribbon.DOKill();
            ribbon.localScale = Vector3.zero;
        }

        if (textTotal != null) textTotal.text = "0";
        runningTotal = 0;

        if (shines != null)
        {
            foreach (RectTransform s in shines)
                if (s != null) s.localScale = Vector3.zero;
        }

        if (decorStars != null)
        {
            foreach (Transform s in decorStars)
            {
                if (s == null) continue;
                s.DOKill();
                s.localScale = Vector3.zero;
                s.localRotation = Quaternion.identity;
            }
        }

        SetScale(totalRoot, Vector3.zero);
        SetScale(buttonsRoot, Vector3.zero);

        if (btnNext != null) btnNext.interactable = false;
        if (confetti != null) confetti.Clear();

        granted = false;
        if (unlock != null) unlock.Setup(level > 0 ? level : UseProfile.Level);
        if (btnMulti != null) btnMulti.interactable = false;
        if (multiplier != null) multiplier.Kill();
        SetScale(multiplier != null ? multiplier.transform : null, Vector3.zero);
        ShowMulti(multiplier != null ? multiplier.Value : 2);
    }

    /// <summary>Lúc rương bật nắp: âm thắng + tia sáng xoay, pháo hoa, lấp lánh.</summary>
    private void Reveal()
    {
        PlaySound(soundReveal);
        if (celebration != null) celebration.Reveal();
    }

    private Sequence CreateReveal()
    {
        Sequence intro = DOTween.Sequence();

        if (shines != null)
        {
            for (int i = 0; i < shines.Length; i++)
                if (shines[i] != null) intro.Insert(0.1f + i * 0.08f, shines[i].DOScale(1f, 0.6f).SetEase(Ease.OutCubic));
        }

        if (decorStars != null)
        {
            for (int i = 0; i < decorStars.Length; i++)
                if (decorStars[i] != null) intro.Insert(0.3f + i * 0.06f, decorStars[i].DOScale(1f, 0.28f).SetEase(Ease.OutBack));
        }

        if (ribbon != null) intro.Insert(0.22f, ribbon.DOScale(ribbonScale, 0.32f).SetEase(Ease.OutBack, 2.6f));
        if (title != null) intro.Insert(0.4f, title.DOPunchScale(Vector3.one * 0.18f, 0.3f, 6, 0.5f));

        intro.InsertCallback(0.4f, () =>
        {
            if (confetti != null) confetti.Play();
            PlaySound(soundConfetti);
        });

        if (totalRoot != null) intro.Insert(0.45f, totalRoot.DOScale(1f, 0.3f).SetEase(Ease.OutBack));

        return intro;
    }

    private void AppendTotal()
    {
        if (textTotal != null && coin > 0)
        {
            int last = 0;
            float shown = 0f;
            sequence.Append(DOTween.To(() => shown, x =>
            {
                shown = x;
                int value = Mathf.RoundToInt(x);
                if (value == last) return;
                last = value;
                SetTotal(value);
            }, coin, totalRiseDuration).SetEase(Ease.OutCubic));
        }

        runningTotal = coin;
        sequence.AppendCallback(() =>
        {
            SetTotal(runningTotal);
            PlaySound(soundTotal);
            PunchTotal();
            Sparkle(totalCoin);
        });
        sequence.AppendInterval(0.1f);
    }

    private void SetTotal(int value)
    {
        if (textTotal == null) return;

        textTotal.text = value.ToString();
        if (!DOTween.IsTweening(textTotal.transform)) Hit(textTotal.transform);
        TickSound();
    }

    private void PunchTotal()
    {
        if (totalRoot == null) return;

        totalRoot.DOKill(true);
        totalRoot.DOPunchScale(Vector3.one * 0.18f, 0.45f, 6, 0.5f).SetUpdate(true);
        if (confetti != null) confetti.BurstAt(totalRoot.position, totalConfetti);
    }

    private void ShowButtons()
    {
        if (btnNext != null) btnNext.interactable = true;
        if (btnMulti != null) btnMulti.interactable = coin > 0;

        if (multiplier != null)
        {
            multiplier.transform.DOKill();
            multiplier.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack, 2f).SetUpdate(true);
            multiplier.Begin();
        }

        if (buttonsRoot == null) return;

        buttonsRoot.DOKill();
        buttonsRoot.localScale = Vector3.zero;
        buttonsRoot.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f).SetUpdate(true).OnComplete(() =>
        {
            loops.Add(buttonsRoot.DOScale(buttonBreath, 0.7f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true));
        });
    }

    private void ShowMulti(int value)
    {
        if (txtMulti != null) txtMulti.text = "x" + value;
    }

    private void OnUnlockBurst(Transform at)
    {
        Sparkle(at);
        if (confetti != null && at != null) confetti.BurstAt(at.position, 16);
    }

    // ========== NHẬN THƯỞNG ==========

    /// <summary>Bấm nút x-hệ số: dừng mũi tên, nhận luôn coin × hệ số (không cần xem quảng cáo).</summary>
    private void OnMulti()
    {
        if (granted || multiplier == null) return;

        int value = multiplier.Stop();
        ShowMulti(value);
        ClaimMulti(value);
    }

    private void ClaimMulti(int value)
    {
        int target = coin * Mathf.Max(1, value);
        Grant(target);
        Kill();

        Sequence seq = DOTween.Sequence().SetTarget(this).SetUpdate(true).SetLink(gameObject);

        // x2 → rương bậc 2, x3 → bậc 3, x4/x5 → bậc 4 (bậc cao nhất có): nâng cấp tại chỗ từng bậc,
        // số dưới rương nhảy theo từng bậc (coin × 2, × 3, … bậc cuối = đúng hệ số).
        int toTier = chest != null ? Mathf.Clamp(value - 1, 0, chest.TierCount - 1) : 0;
        if (chest != null && toTier > chest.CurrentTier)
        {
            seq.Append(chest.CreateUpgrade(toTier, step =>
            {
                CountTotal(step == toTier ? target : coin * (step + 1), 0.3f);
                PunchTotal();
            }));
            seq.AppendInterval(0.35f);
        }
        else
        {
            seq.AppendCallback(() => CountTotal(target, multiCountDuration));
            seq.AppendInterval(multiCountDuration);
        }

        seq.AppendCallback(() =>
        {
            runningTotal = target;
            SetTotal(target);
            PlaySound(soundTotal);
            Sparkle(totalCoin);
            PunchTotal();
        });
        seq.AppendInterval(multiNextDelay);
        seq.AppendCallback(() => FlyToBar(target));
        sequence = seq;
    }

    /// <summary>Số dưới rương đếm từ giá trị đang hiện tới <paramref name="to"/>.</summary>
    private void CountTotal(int to, float duration)
    {
        float shown = runningTotal;
        int last = runningTotal;
        runningTotal = to;

        loops.Add(DOTween.To(() => shown, x =>
        {
            shown = x;
            int v = Mathf.RoundToInt(x);
            if (v == last) return;
            last = v;
            SetTotal(v);
        }, to, duration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject));
    }

    private void OnNext()
    {
        if (granted) return;

        Grant(coin);
        FlyToBar(coin);
    }

    /// <summary>Lưu coin ngay (an toàn nếu thoát giữa chừng), thanh coin chỉ cập nhật khi coin bay tới.</summary>
    private void Grant(int amount)
    {
        if (granted) return;

        granted = true;
        if (btnNext != null) btnNext.interactable = false;
        if (btnMulti != null) btnMulti.interactable = false;
        if (amount > 0) UseProfile.Coin += amount;
    }

    // ========== COIN BAY LÊN TOP BAR ==========

    /// <summary>Thưởng chính: coin bay từ miệng rương lên top bar, số dưới rương giảm dần. Bay xong → Next.</summary>
    private void FlyToBar(int amount)
    {
        Kill();
        Hit(totalCoin);
        FlyCoins(totalCoin, amount, barCoinCount, barSpawnRadius, barDelayStep, false,
            left => { if (textTotal != null) textTotal.text = left.ToString(); },
            () => NextAfter(barNextDelay));
    }

    /// <summary>
    /// Quà mốc mở khoá (coin đã lưu): coin lần lượt từng đồng rời ô quà bay lên top bar.
    /// Đồng cuối tới → báo WinUnlock sang mốc mới + hiện nút. Không ảnh hưởng thưởng chính.
    /// </summary>
    private void OnGiftClaimed(Transform from, WinGift gift, Action done)
    {
        RefreshBoosterBar();

        if (giftReveal == null)
        {
            // Không có màn nhận thưởng → chỉ cho coin bay từ ô quà.
            FlyCoins(from, gift.coin, giftCoinCount, 0f, giftCoinStep, true, null, () =>
            {
                done?.Invoke();
                ShowButtonsAfterGift();
            });
            return;
        }

        giftReveal.Play(from, gift, views => CollectGift(views, done));
    }

    /// <summary>
    /// Người chơi chạm "Tap to continue": hiện nút, coin bay lên top bar, icon booster bay xuống nút Next.
    /// Tất cả về đích → <paramref name="done"/> (WinUnlock sang mốc mới).
    /// </summary>
    private void CollectGift(List<WinGiftReveal.View> views, Action done)
    {
        ShowButtonsAfterGift();

        int pending = views.Count;
        if (pending == 0)
        {
            done?.Invoke();
            return;
        }

        Action finish = () =>
        {
            if (--pending == 0) done?.Invoke();
        };

        int booster = 0;
        foreach (WinGiftReveal.View v in views)
        {
            if (v.IsCoin) FlyCoins(v.Icon, v.Amount, giftCoinCount, 0f, giftCoinStep, true, null, finish);
            else FlyBooster(v.Icon, 0.25f + booster++ * boosterFlyStagger, finish);
        }
    }

    /// <summary>Icon booster tách khỏi màn nhận thưởng, bay vòng cung xuống nút Next, chạm thì nút nảy.</summary>
    private void FlyBooster(RectTransform icon, float delay, Action onArrived)
    {
        Transform target = btnNext != null ? btnNext.transform : null;
        Transform layer = itemParent != null ? itemParent : transform;
        if (icon == null || target == null)
        {
            onArrived?.Invoke();
            return;
        }

        icon.SetParent(layer, true);
        icon.SetAsLastSibling();

        Vector3 start = icon.localPosition;
        Vector3 end = layer.InverseTransformPoint(target.position);
        start.z = end.z = 0f;
        Vector3 hook = Vector3.Lerp(start, end, 0.4f) + new Vector3(180f, 120f, 0f);

        DOTween.Sequence().SetUpdate(true).SetLink(icon.gameObject)
            .AppendInterval(delay)
            .Append(icon.DOScale(icon.localScale * 1.15f, 0.12f).SetEase(Ease.OutQuad))
            .Append(icon.DOLocalPath(new[] { start, hook, end }, boosterFlyDuration, PathType.CatmullRom).SetEase(Ease.InQuad))
            .Join(icon.DOScale(icon.localScale * 0.55f, boosterFlyDuration).SetEase(Ease.InQuad))
            .OnComplete(() =>
            {
                Destroy(icon.gameObject);
                target.DOKill(true);
                target.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.6f).SetUpdate(true);
                Sparkle(target);
                PlaySound(soundBooster);
                onArrived?.Invoke();
            });
    }

    private static void RefreshBoosterBar()
    {
        BoosterBar bar = FindAnyObjectByType<BoosterBar>(FindObjectsInactive.Include);
        if (bar != null) bar.LoadAmounts();
    }

    /// <summary>
    /// Coin (đã cộng vào UseProfile) bay từ <paramref name="from"/> lên icon coin trên cùng;
    /// mỗi đồng chạm → số trên thanh tăng dần + icon nảy + tiếng coin. <paramref name="onLeft"/> = số còn lại chưa bay tới.
    /// <paramref name="oneByOne"/> = đồng chưa tới lượt thì ẩn (ra lần lượt, không bung cả cục).
    /// </summary>
    private void FlyCoins(Transform from, int amount, int maxCount, float radius, float step, bool oneByOne,
        Action<int> onLeft, Action onDone)
    {
        CoinView bar = FindCoinBar();
        Transform target = bar != null ? bar.Icon : null;
        int count = itemPrefab != null && target != null && from != null && amount > 0 ? Mathf.Clamp(amount, 1, maxCount) : 0;

        if (count == 0)
        {
            PostCoinChanged();
            onDone?.Invoke();
            return;
        }

        Transform parent = itemParent != null ? itemParent : transform;
        int before = bar.Displayed;
        int arrived = 0;

        for (int i = 0; i < count; i++)
        {
            WinCoinItem item = Instantiate(itemPrefab, parent);
            items.Add(item);
            item.SetSprite(spriteCoin);
            item.SetSpawn(from, radius);
            item.FlyTo(target, i * step, oneByOne, done =>
            {
                arrived++;
                items.Remove(done);
                if (done != null) Destroy(done.gameObject);

                bar.SetDisplayed(before + amount * arrived / count);
                bar.Punch();
                onLeft?.Invoke(amount - amount * arrived / count);
                TickSound();

                if (arrived < count) return;

                PostCoinChanged();
                Sparkle(target);
                onDone?.Invoke();
            });
        }
    }

    private static CoinView FindCoinBar()
    {
        CoinView fallback = null;

        foreach (CoinView view in FindObjectsByType<CoinView>(FindObjectsSortMode.None))
        {
            if (!view.isActiveAndEnabled) continue;
            if (view.GetComponentInParent<PopupTopBar>() != null) return view; // thanh coin nổi trên popup
            if (fallback == null) fallback = view;
        }

        return fallback;
    }

    private static void PostCoinChanged()
    {
        if (EventDispatcher.EventDispatcher.HasInstance()) EventDispatcher.EventDispatcher.Instance.PostEvent(EventID.CHANGE_COIN);
    }

    private void NextAfter(float delay)
    {
        sequence?.Kill();
        sequence = DOTween.Sequence().SetTarget(this).SetUpdate(true).SetLink(gameObject)
            .AppendInterval(delay)
            .AppendCallback(Next);
    }

    private void Next()
    {
        if (btnNext != null) btnNext.interactable = false;
        if (btnMulti != null) btnMulti.interactable = false;

        Action next = onNext;
        onNext = null;

        if (next != null) next();
        else Close();
    }

    // ========== HELPERS ==========

    private void TickSound()
    {
        if (Time.unscaledTime - lastTick < 0.05f) return;
        lastTick = Time.unscaledTime;
        PlaySound(soundTick);
    }

    private void Hit(Transform target)
    {
        if (target == null) return;

        target.DOKill(true);
        target.DOPunchScale(Vector3.one * hitPunch, 0.2f, 1, 0f).SetUpdate(true);
    }

    private void Sparkle(Transform at)
    {
        if (sparkle != null && at != null) sparkle.Play(at.position);
    }

    private static void SetScale(Transform target, Vector3 scale)
    {
        if (target == null) return;

        target.DOKill();
        target.localScale = scale;
    }

    private static void PlaySound(string key)
    {
        if (!string.IsNullOrEmpty(key) && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(key);
    }

    private void Kill()
    {
        sequence?.Kill();
        sequence = null;

        foreach (Tween l in loops) l?.Kill();
        loops.Clear();

        foreach (WinCoinItem item in items)
        {
            if (item == null) continue;
            item.Stop();
            Destroy(item.gameObject);
        }

        items.Clear();
    }
}
