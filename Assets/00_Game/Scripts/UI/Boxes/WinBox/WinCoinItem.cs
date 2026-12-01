using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class WinCoinItem : MonoBehaviour
{
    [SerializeField] private Image image;

    [Header("Spawn")]
    [SerializeField] private float popDuration = 0.2f;
    [SerializeField] private float startScale = 0.4f;
    [SerializeField] private float holdDuration;

    [Header("Fly")]
    [SerializeField] private float flyDuration = 0.6f;
    [SerializeField] private Vector2 hookOffset = new Vector2(0f, 200f);
    [SerializeField] private float hookRatio = 0.45f;
    [SerializeField] private Ease flyEase = Ease.InQuad;

    private Sequence sequence;
    private Action<WinCoinItem> onArrived;
    private Transform target;

    public Transform Target => target;

    public float Duration => popDuration + holdDuration + flyDuration;

    public void SetSprite(Sprite sprite)
    {
        if (image == null) image = GetComponent<Image>();
        if (image != null && sprite != null) image.sprite = sprite;
    }

    public void SetSpawn(Transform start, float radius)
    {
        Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
        transform.localScale = Vector3.one * startScale;

        if (start == null)
        {
            transform.localPosition = offset;
            return;
        }

        transform.localPosition = LocalOf(start.position) + (Vector3)offset;
    }

    /// <summary>
    /// Bay theo toạ độ local của parent (mặt phẳng canvas) — canvas gameplay xoay 65° theo camera,
    /// cộng "hook" theo trục world sẽ làm coin bay chúi vào/ra camera.
    /// </summary>
    public void FlyTo(Transform target, float delay, Action<WinCoinItem> onArrived) => FlyTo(target, delay, false, onArrived);

    /// <param name="hideUntilTurn">true = chưa tới lượt (delay) thì ẩn → coin ra lần lượt từng đồng, không đứng thành cục.</param>
    public void FlyTo(Transform target, float delay, bool hideUntilTurn, Action<WinCoinItem> onArrived)
    {
        this.onArrived = onArrived;
        this.target = target;

        Kill();

        if (target == null)
        {
            Arrived();
            return;
        }

        Vector3 start = transform.localPosition;
        Vector3 end = LocalOf(target.position);
        Vector3 hook = Vector3.Lerp(start, end, hookRatio) + (Vector3)hookOffset;
        Vector3[] path = { start, hook, end };

        sequence = DOTween.Sequence().SetTarget(this).SetUpdate(true);

        if (delay > 0f)
        {
            if (hideUntilTurn)
            {
                Vector3 waitScale = transform.localScale;
                transform.localScale = Vector3.zero;
                sequence.AppendInterval(delay);
                sequence.AppendCallback(() => transform.localScale = waitScale);
            }
            else
            {
                sequence.AppendInterval(delay);
            }
        }

        sequence.Append(transform.DOScale(Vector3.one, popDuration).SetEase(Ease.OutBack));

        if (holdDuration > 0f) sequence.AppendInterval(holdDuration);

        sequence.Append(transform.DOLocalPath(path, flyDuration, PathType.CatmullRom).SetEase(flyEase));
        sequence.OnComplete(Arrived);
    }

    public void Stop()
    {
        onArrived = null;
        Kill();
    }

    private Vector3 LocalOf(Vector3 world)
    {
        Transform parent = transform.parent;
        Vector3 local = parent != null ? parent.InverseTransformPoint(world) : world;
        local.z = 0f;
        return local;
    }

    private void Arrived()
    {
        Action<WinCoinItem> callback = onArrived;
        onArrived = null;
        callback?.Invoke(this);
    }

    private void Kill()
    {
        sequence?.Kill();
        sequence = null;
    }

    private void OnDestroy()
    {
        onArrived = null;
        Kill();
    }
}
