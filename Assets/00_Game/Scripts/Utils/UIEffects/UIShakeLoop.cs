using DG.Tweening;
using UnityEngine;

/// <summary>Lắc nhẹ định kỳ (ổ khoá trên thanh mở khoá của WinBox).</summary>
public class UIShakeLoop : MonoBehaviour
{
    [SerializeField] private float angle = 8f;
    [SerializeField] private float duration = 0.45f;
    [SerializeField] private float punch = 0.06f;
    [SerializeField] private int vibrato = 6;
    [SerializeField] private float elasticity = 0.8f;
    [SerializeField] private float hold = 3.5f;
    [SerializeField] private float maxStartDelay = 0.6f;

    private Vector3 _scale;
    private Quaternion _rotation;
    private Sequence _shake;

    private void Awake()
    {
        _scale = transform.localScale;
        _rotation = transform.localRotation;
    }

    private void OnEnable()
    {
        _shake = DOTween.Sequence()
            .Append(transform.DOPunchRotation(new Vector3(0f, 0f, angle), duration, vibrato, elasticity))
            .Join(transform.DOPunchScale(_scale * punch, duration, vibrato, elasticity))
            .AppendInterval(hold)
            .SetLoops(-1)
            .SetDelay(Random.Range(0f, maxStartDelay))
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void OnDisable()
    {
        _shake?.Kill();
        _shake = null;

        transform.localScale = _scale;
        transform.localRotation = _rotation;
    }
}
