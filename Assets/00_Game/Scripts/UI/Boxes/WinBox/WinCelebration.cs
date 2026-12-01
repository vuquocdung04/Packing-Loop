using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>Hiệu ứng nền của WinBox khi rương bật nắp: tia sáng xoay, pháo hoa, lấp lánh trên rương.</summary>
public class WinCelebration : MonoBehaviour
{
    [SerializeField] private RectTransform[] rays;
    [SerializeField] private float raySpinSeconds = 14f;
    [SerializeField] private UIFireworks fireworks;
    [SerializeField] private RectTransform[] glints;
    [SerializeField] private Vector2 glintGap = new(1.2f, 2.4f);

    private readonly List<Tween> loops = new();

    private void OnDisable() => Stop();

    public void Stop()
    {
        KillLoops();
        if (fireworks != null) fireworks.Clear();
    }

    public void ResetState() => Stop();

    public void Reveal()
    {
        KillLoops();

        if (rays != null)
        {
            for (int i = 0; i < rays.Length; i++)
            {
                RectTransform ray = rays[i];
                if (ray == null) continue;

                float dir = i % 2 == 0 ? -1f : 1f;
                float seconds = raySpinSeconds * (1f + i * 0.35f);

                loops.Add(ray.DOLocalRotate(new Vector3(0f, 0f, 360f * dir), seconds, RotateMode.LocalAxisAdd)
                    .SetEase(Ease.Linear).SetLoops(-1, LoopType.Incremental).SetUpdate(true).SetLink(ray.gameObject));
            }
        }

        if (fireworks != null) fireworks.Play();
        TwinkleGlints();
    }

    private void TwinkleGlints()
    {
        if (glints == null) return;

        for (int i = 0; i < glints.Length; i++)
        {
            RectTransform glint = glints[i];
            if (glint == null) continue;

            glint.localScale = Vector3.zero;

            Sequence flash = DOTween.Sequence()
                .Append(glint.DOScale(1f, 0.18f).SetEase(Ease.OutBack, 2f))
                .Join(glint.DOLocalRotate(new Vector3(0f, 0f, 45f), 0.45f, RotateMode.LocalAxisAdd).SetEase(Ease.OutQuad))
                .Append(glint.DOScale(0f, 0.27f).SetEase(Ease.InQuad))
                .AppendInterval(Random.Range(glintGap.x, glintGap.y))
                .SetDelay(0.5f + i * 0.55f)
                .SetLoops(-1)
                .SetUpdate(true)
                .SetLink(glint.gameObject);

            loops.Add(flash);
        }
    }

    private void KillLoops()
    {
        for (int i = 0; i < loops.Count; i++) loops[i]?.Kill();
        loops.Clear();

        if (rays != null)
            foreach (RectTransform r in rays)
                if (r != null) r.localRotation = Quaternion.identity;

        if (glints != null)
            foreach (RectTransform g in glints)
                if (g != null) g.localScale = Vector3.zero;
    }
}
