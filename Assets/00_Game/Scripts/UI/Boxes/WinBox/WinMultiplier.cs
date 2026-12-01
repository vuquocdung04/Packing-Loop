using System;
using DG.Tweening;
using UnityEngine;

/// <summary>Thanh x2..x5 của WinBox: mũi tên chạy qua lại, bấm nút thì dừng lại ở hệ số đang chỉ.</summary>
public class WinMultiplier : MonoBehaviour
{
    [SerializeField] private RectTransform track;
    [SerializeField] private RectTransform arrow;
    [SerializeField] private float from = 0.05f;
    [SerializeField] private float to = 0.95f;
    [Tooltip("Ranh giới các ô (tỉ lệ 0..1 theo bề ngang track). Rỗng = chia đều.")]
    [SerializeField] private float[] edges = { 0.232f, 0.375f, 0.461f, 0.539f, 0.625f, 0.768f };
    [SerializeField] private int[] values = { 2, 3, 4, 5, 4, 3, 2 };
    [SerializeField] private float sweepDuration = 1.1f;
    [SerializeField] private float stopPunch = 0.3f;

    private Tween sweep;
    private float position;
    private int current = -1;

    public int Value => ValueAt(position);

    public event Action<int> Changed;

    private void OnDisable() => Kill();

    public void Begin()
    {
        Kill();
        current = -1;
        SetPosition(from);
        sweep = DOVirtual.Float(from, to, sweepDuration, SetPosition)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
    }

    public int Stop()
    {
        if (sweep != null && sweep.IsActive()) sweep.Pause();

        if (arrow != null && stopPunch > 0f)
        {
            arrow.DOKill(true);
            arrow.DOPunchScale(Vector3.one * stopPunch, 0.3f, 6, 0.5f).SetUpdate(true);
        }

        return Value;
    }

    public void Kill()
    {
        sweep?.Kill();
        sweep = null;
    }

    private void SetPosition(float t)
    {
        position = t;

        if (arrow != null && track != null)
        {
            Vector2 p = arrow.anchoredPosition;
            p.x = (t - track.pivot.x) * track.rect.width;
            arrow.anchoredPosition = p;
        }

        int v = ValueAt(t);
        if (v == current) return;

        current = v;
        Changed?.Invoke(v);
    }

    private int ValueAt(float t)
    {
        if (values == null || values.Length == 0) return 1;

        int i = 0;
        if (edges != null && edges.Length > 0)
        {
            while (i < edges.Length && t >= edges[i]) i++;
        }
        else
        {
            float span = Mathf.Max(0.0001f, to - from);
            i = Mathf.FloorToInt((t - from) / span * values.Length);
        }

        return values[Mathf.Clamp(i, 0, values.Length - 1)];
    }
}
