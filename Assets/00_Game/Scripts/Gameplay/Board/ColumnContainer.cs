using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Container (Garage Obstacle gốc) phủ kín 1 cột trên road, nóc dán sticker xe 1 màu.
/// Fit: kéo dài theo cột (đầu/đuôi ra 2 miệng, vách bên giãn theo, thêm/bớt thanh nắp), rộng theo ô.
/// Open: phình nhẹ rồi thu về 0 (khi có cột cùng màu sticker được clear).
/// </summary>
public class ColumnContainer : MonoBehaviour
{
    [SerializeField] private Transform front, back, leftWing, rightWing, panel;
    [SerializeField] private SpriteRenderer sticker;
    [SerializeField, Tooltip("Dài vách bên khi scale z = 1 (mesh gốc).")] private float wingBaseLength = 1.063f;
    [SerializeField, Tooltip("Bề ngang gốc của container.")] private float baseWidth = 1.15f;
    [SerializeField] private float slatStep = 0.34f;
    [SerializeField, Tooltip("Đầu/đuôi lùi vào trong so với mép cột.")] private float capInset = 0.06f;
    [SerializeField] private float stickerHeight = 0.58f;
    [SerializeField] private float stickerScale = 0.14f;

    public void Fit(float length, float width, Sprite stickerSprite)
    {
        float sx = width / baseWidth;
        transform.localScale = new Vector3(sx, 1f, 1f);

        float half = length * 0.5f - capInset;
        if (front != null) front.localPosition = new Vector3(front.localPosition.x, front.localPosition.y, half);
        if (back != null) back.localPosition = new Vector3(back.localPosition.x, back.localPosition.y, -half);

        float s = Mathf.Max(0.1f, (length - 2f * capInset) / wingBaseLength);
        foreach (Transform w in new[] { leftWing, rightWing })
        {
            if (w == null) continue;
            w.localScale = new Vector3(w.localScale.x, w.localScale.y, s);
            Transform child = w.childCount > 0 ? w.GetChild(0) : null;
            float cz = child != null ? child.localPosition.z : -0.53f;
            w.localPosition = new Vector3(w.localPosition.x, w.localPosition.y, -cz * s); // tâm vách = tâm container
        }

        if (panel != null && panel.childCount > 0)
        {
            panel.localPosition = new Vector3(panel.localPosition.x, panel.localPosition.y, 0f);
            int n = Mathf.Max(1, Mathf.RoundToInt((length - 2f * capInset - 0.2f) / slatStep));
            Transform proto = panel.GetChild(0);
            while (panel.childCount < n) Instantiate(proto, panel).name = proto.name;
            for (int i = 0; i < panel.childCount; i++)
            {
                Transform slat = panel.GetChild(i);
                slat.gameObject.SetActive(i < n);
                slat.localPosition = new Vector3(slat.localPosition.x, slat.localPosition.y, ((n - 1) * 0.5f - i) * slatStep);
            }
        }

        if (sticker != null)
        {
            sticker.sprite = stickerSprite;
            sticker.enabled = stickerSprite != null;
            Transform st = sticker.transform.parent != transform && sticker.transform.parent != null ? sticker.transform.parent : sticker.transform;
            st.localPosition = new Vector3(0f, stickerHeight, 0f);
            Camera cam = Camera.main;
            st.rotation = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
            st.localScale = Vector3.one; // reset rồi bù scale không đều của root
            Vector3 l = st.lossyScale;
            st.localScale = new Vector3(stickerScale / Mathf.Max(1e-4f, l.x), stickerScale / Mathf.Max(1e-4f, l.y), stickerScale / Mathf.Max(1e-4f, l.z));
            if (sticker.transform != st) sticker.transform.localScale = Vector3.one;
        }
    }

    [Header("Mở")]
    [SerializeField, Tooltip("Độ cao nhấc lên (world).")] private float liftHeight = 3.2f;
    [SerializeField, Tooltip("Nghiêng khi nhấc (độ).")] private float liftTilt = 14f;

    /// <param name="popTime">Lấy đà (nén xuống).</param>
    /// <param name="liftTime">Nhấc bay lên + thu nhỏ biến mất.</param>
    /// <param name="onRevealed">Gọi lúc bắt đầu nhấc lên (xe bên dưới bắt đầu hiện).</param>
    public void Open(float popTime, float liftTime, Action onRevealed)
    {
        StartCoroutine(OpenRoutine(popTime, liftTime, onRevealed));
    }

    private IEnumerator OpenRoutine(float popTime, float liftTime, Action onRevealed)
    {
        Vector3 s0 = transform.localScale, p0 = transform.position;
        Quaternion r0 = transform.rotation;

        // 1) Lấy đà: thấp xuống, bè ra.
        var squash = new Vector3(s0.x * 1.07f, s0.y * 0.84f, s0.z * 1.03f);
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float u = Mathf.Sin(t / popTime * Mathf.PI * 0.5f);
            transform.localScale = Vector3.Lerp(s0, squash, u);
            yield return null;
        }

        // 2) Bật lên: xe bên dưới bắt đầu hiện; container nhấc cao, nghiêng, phồng rồi thu về 0.
        onRevealed?.Invoke();
        float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        Vector3 stretch = new Vector3(s0.x * 0.95f, s0.y * 1.2f, s0.z * 0.97f);
        for (float t = 0f; t < liftTime; t += Time.deltaTime)
        {
            float u = t / liftTime;
            float up = 1f - (1f - u) * (1f - u);                      // bật nhanh rồi chậm dần
            transform.position = p0 + Vector3.up * (liftHeight * up);
            transform.rotation = r0 * Quaternion.Euler(0f, 0f, side * liftTilt * up);
            // 0–35%: kéo dãn theo đà bật; 35–100%: thu nhỏ biến mất (InBack nhẹ).
            Vector3 s = u < 0.35f
                ? Vector3.Lerp(squash, stretch, u / 0.35f)
                : stretch * Mathf.Max(0f, 1f - EaseIn((u - 0.35f) / 0.65f));
            transform.localScale = s;
            yield return null;
        }
        Destroy(gameObject);
    }

    private static float EaseIn(float x)
    {
        const float c1 = 1.3f, c3 = c1 + 1f;
        x = Mathf.Clamp01(x);
        return c3 * x * x * x - c1 * x * x;
    }
}
