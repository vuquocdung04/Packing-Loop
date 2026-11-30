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

    public void Open(float popTime, float shrinkTime, Action onRevealed)
    {
        StartCoroutine(OpenRoutine(popTime, shrinkTime, onRevealed));
    }

    private IEnumerator OpenRoutine(float popTime, float shrinkTime, Action onRevealed)
    {
        Vector3 s0 = transform.localScale;
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float u = t / popTime;
            transform.localScale = s0 * (1f + 0.08f * Mathf.Sin(u * Mathf.PI * 0.5f));
            yield return null;
        }
        onRevealed?.Invoke();
        Vector3 s1 = transform.localScale;
        for (float t = 0f; t < shrinkTime; t += Time.deltaTime)
        {
            float u = t / shrinkTime;
            transform.localScale = new Vector3(s1.x * (1f + 0.15f * u), s1.y * (1f - u * u), s1.z * (1f + 0.05f * u));
            yield return null;
        }
        Destroy(gameObject);
    }
}
