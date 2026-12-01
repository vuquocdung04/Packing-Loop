using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Màn nhận quà mốc mở khoá (giữa màn hình, trên nền tối):
/// rương bật ra từ ô quà → bay lên rồi rơi xuống giữa màn hình (nén/nảy) → rung lấy đà → mở nắp
/// (chớp + tia sáng xoay) → phần thưởng (coin / booster + số lượng) bật ra xếp hàng → "Tap to continue".
/// Chạm → trả về các ô thưởng (<see cref="View"/>) cho WinBox lo bay coin lên top bar / booster xuống nút Next,
/// màn này mờ đi.
/// </summary>
public class WinGiftReveal : MonoBehaviour, IPointerClickHandler
{
    public class View
    {
        public RectTransform Card;
        public RectTransform Icon;
        public bool IsCoin;
        public BoosterType Booster;
        public int Amount;
    }

    [Header("Refs")]
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image dim;
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.8f;
    [SerializeField] private RectTransform chest;
    [SerializeField] private Image chestImage;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private float chestScale = 1.1f;
    [SerializeField] private RectTransform rays;
    [SerializeField] private Image glow;
    [SerializeField] private RectTransform rewardsRoot;
    [SerializeField] private RectTransform rewardTemplate;
    [SerializeField] private TMP_Text tapText;
    [SerializeField] private UIConfettiBurst confetti;

    [Header("Sprites")]
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private Sprite boosterExtraSlot;
    [SerializeField] private Sprite boosterShuffle;
    [SerializeField] private Sprite boosterPick;

    [Header("Timing")]
    [SerializeField] private float flyDuration = 0.55f;
    [SerializeField] private float flyJump = 320f;
    [SerializeField] private int shakes = 3;
    [SerializeField] private float shakeGap = 0.26f;
    [SerializeField] private float shakeAngle = 7f;
    [SerializeField] private float rewardStagger = 0.12f;
    [SerializeField] private float tapDelay = 0.35f;

    [Header("Sound")]
    [SerializeField] private string soundDrop = AudioKeys.SFX_CAR_PARK;
    [SerializeField] private string soundShake = AudioKeys.SFX_KEY_UNLOCK;
    [SerializeField] private string soundOpen = AudioKeys.SFX_REWARD_GIFTBOX;
    [SerializeField] private string soundReward = AudioKeys.COINS;

    private readonly List<View> views = new();
    private readonly List<Tween> loops = new();
    private Sequence sequence;
    private Action<List<View>> onTap;
    private bool canTap;
    private Vector2 chestHome;
    private bool cached;

    public bool IsOpen => gameObject.activeSelf;

    private void OnDisable() => Kill();

    /// <param name="from">Ô quà (rương nhỏ trong ô) — rương to bay ra từ đây.</param>
    /// <param name="onTapped">Người chơi chạm "Tap to continue": nhận danh sách ô thưởng để bay đi.</param>
    public void Play(Transform from, WinGift gift, Action<List<View>> onTapped)
    {
        Cache();
        Kill();
        onTap = onTapped;
        canTap = false;
        gameObject.SetActive(true);   // thứ tự trong prefab: trên Holder, DƯỚI lớp coin bay (Holder Item)
        BuildRewards(gift);

        // Trạng thái đầu
        group.alpha = 1f;
        group.blocksRaycasts = true;
        SetAlpha(dim, 0f);
        SetChest(closedSprite);
        chest.localRotation = Quaternion.identity;
        Vector2 start = LocalOf(from != null ? from.position : chest.position);
        chest.anchoredPosition = start;
        chest.localScale = Vector3.one * 0.35f;
        if (rays != null) rays.localScale = Vector3.zero;
        if (glow != null) glow.rectTransform.localScale = Vector3.zero;
        if (tapText != null)
        {
            tapText.gameObject.SetActive(true);
            SetAlpha(tapText, 0f);
        }

        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        s.Insert(0f, dim.DOFade(dimAlpha, 0.3f));

        // Bay ra giữa màn hình: vồng lên rồi rơi xuống, to dần
        s.Insert(0f, chest.DOJumpAnchorPos(chestHome, flyJump, 1, flyDuration).SetEase(Ease.Linear));
        s.Insert(0f, chest.DOScale(Vector3.one, flyDuration).SetEase(Ease.OutQuad));
        s.Insert(0f, chest.DOLocalRotate(new Vector3(0f, 0f, 360f), flyDuration, RotateMode.LocalAxisAdd).SetEase(Ease.OutQuad));

        // Chạm đất: nén / nảy
        float land = flyDuration;
        s.InsertCallback(land, () => PlaySound(soundDrop));
        s.Insert(land, chest.DOScale(new Vector3(1.2f, 0.8f, 1f), 0.07f).SetEase(Ease.OutQuad));
        s.Insert(land + 0.07f, chest.DOScale(Vector3.one, 0.4f).SetEase(Ease.OutElastic, 1.1f, 0.35f));

        // Rung lấy đà, mạnh dần
        float shakeAt = land + 0.45f;
        for (int i = 0; i < shakes; i++)
        {
            float at = shakeAt + i * shakeGap;
            float k = 1f + i * 0.6f;
            s.InsertCallback(at, () => PlaySound(soundShake));
            s.Insert(at, chest.DOPunchRotation(new Vector3(0f, 0f, shakeAngle * k), 0.22f, 10, 0.5f));
        }

        // Mở nắp
        float open = shakeAt + shakes * shakeGap + 0.1f;
        s.Insert(open - 0.1f, chest.DOScale(new Vector3(0.9f, 1.1f, 1f), 0.1f).SetEase(Ease.OutQuad));
        s.InsertCallback(open, Open);
        s.Insert(open, chest.DOScale(new Vector3(1.15f, 0.9f, 1f), 0.08f).SetEase(Ease.OutQuad));
        s.Insert(open + 0.08f, chest.DOScale(Vector3.one, 0.45f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
        if (rays != null) s.Insert(open, rays.DOScale(1f, 0.4f).SetEase(Ease.OutBack));
        if (glow != null)
        {
            s.Insert(open, glow.rectTransform.DOScale(1.3f, 0.2f).SetEase(Ease.OutQuad));
            s.Insert(open + 0.2f, glow.rectTransform.DOScale(1f, 0.3f).SetEase(Ease.InOutSine));
        }

        // Phần thưởng bật ra khỏi miệng rương, xếp hàng phía trên
        Vector2 mouth = chestHome + new Vector2(0f, ChestHeight() * 0.5f);
        for (int i = 0; i < views.Count; i++)
        {
            RectTransform card = views[i].Card;
            Vector2 slot = card.anchoredPosition;
            float at = open + 0.15f + i * rewardStagger;
            s.InsertCallback(at, () =>
            {
                card.gameObject.SetActive(true);
                card.anchoredPosition = mouth;
                card.localScale = Vector3.zero;
                PlaySound(soundReward);
            });
            s.Insert(at, card.DOJumpAnchorPos(slot, 140f, 1, 0.4f).SetEase(Ease.OutQuad));
            s.Insert(at, card.DOScale(1f, 0.4f).SetEase(Ease.OutBack, 2f));
        }

        float end = open + 0.15f + views.Count * rewardStagger + 0.4f;
        s.InsertCallback(end + tapDelay, ShowTap);
        sequence = s;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!canTap) return;
        canTap = false;

        Action<List<View>> callback = onTap;
        onTap = null;
        var list = new List<View>(views);
        callback?.Invoke(list);   // WinBox tách icon ra bay đi trước khi màn này mờ
        Hide();
    }

    // ================= NỘI BỘ =================

    private void Cache()
    {
        if (cached) return;
        cached = true;
        chestHome = chest.anchoredPosition;
        if (rewardTemplate != null) rewardTemplate.gameObject.SetActive(false);
    }

    private void Open()
    {
        SetChest(openSprite);
        PlaySound(soundOpen);
        if (confetti != null) confetti.BurstAt(chest.position, 24, 90f, 140f, 0.7f);
        if (rays != null)
            loops.Add(rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 12f, RotateMode.LocalAxisAdd)
                .SetEase(Ease.Linear).SetLoops(-1, LoopType.Incremental).SetUpdate(true).SetLink(rays.gameObject));
    }

    private void ShowTap()
    {
        canTap = true;
        if (tapText == null) return;

        tapText.DOFade(1f, 0.25f).SetUpdate(true).SetLink(tapText.gameObject);
        loops.Add(tapText.transform.DOScale(1.08f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true).SetLink(tapText.gameObject));
    }

    private void Hide()
    {
        Kill();
        group.blocksRaycasts = false;

        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        s.Insert(0f, group.DOFade(0f, 0.3f));
        s.Insert(0f, chest.DOScale(0.6f, 0.3f).SetEase(Ease.InBack));
        s.OnComplete(() =>
        {
            ClearRewards();
            gameObject.SetActive(false);
        });
        sequence = s;
    }

    private void BuildRewards(WinGift gift)
    {
        ClearRewards();
        if (gift == null || rewardTemplate == null || rewardsRoot == null) return;

        if (gift.coin > 0) AddReward(coinSprite, "+" + gift.coin, true, default, gift.coin);
        foreach (WinUnlockData.BoosterReward b in gift.boosters)
            if (b != null && b.amount > 0) AddReward(BoosterSprite(b.type), "x" + b.amount, false, b.type, b.amount);

        // Xếp hàng ngang giữa rewardsRoot
        float w = rewardTemplate.rect.width;
        float gap = 30f;
        float total = views.Count * w + (views.Count - 1) * gap;
        for (int i = 0; i < views.Count; i++)
        {
            RectTransform card = views[i].Card;
            card.anchoredPosition = rewardsRoot.anchoredPosition + new Vector2(-total * 0.5f + w * 0.5f + i * (w + gap), 0f);
        }
    }

    private void AddReward(Sprite sprite, string label, bool isCoin, BoosterType type, int amount)
    {
        RectTransform card = Instantiate(rewardTemplate, rewardTemplate.parent);
        card.name = "Reward";
        card.gameObject.SetActive(false);

        var icon = (RectTransform)card.Find("Icon");
        Image img = icon.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        TMP_Text txt = card.GetComponentInChildren<TMP_Text>(true);
        if (txt != null) txt.text = label;

        views.Add(new View { Card = card, Icon = icon, IsCoin = isCoin, Booster = type, Amount = amount });
    }

    /// <summary>Xoá các ô thưởng (chỉ card — icon booster đã được WinBox tách ra bay đi thì không đụng).</summary>
    private void ClearRewards()
    {
        foreach (View v in views)
            if (v.Card != null) Destroy(v.Card.gameObject);
        views.Clear();
    }

    private Sprite BoosterSprite(BoosterType type)
    {
        switch (type)
        {
            case BoosterType.ExtraSlot: return boosterExtraSlot;
            case BoosterType.Shuffle: return boosterShuffle;
            default: return boosterPick;
        }
    }

    private void SetChest(Sprite sprite)
    {
        if (chestImage == null || sprite == null) return;
        chestImage.sprite = sprite;
        chestImage.rectTransform.sizeDelta = sprite.rect.size * chestScale;
    }

    private float ChestHeight() => chestImage != null ? chestImage.rectTransform.rect.height : 300f;

    private Vector2 LocalOf(Vector3 world)
    {
        var parent = (RectTransform)chest.parent;
        Vector3 local = parent.InverseTransformPoint(world);
        return new Vector2(local.x, local.y);
    }

    private void Kill()
    {
        sequence?.Kill();
        sequence = null;
        foreach (Tween t in loops) t?.Kill();
        loops.Clear();
    }

    private static void SetAlpha(Graphic g, float a)
    {
        if (g == null) return;
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    private static void PlaySound(string key)
    {
        if (!string.IsNullOrEmpty(key) && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(key);
    }
}
