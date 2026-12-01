using System.Threading;
using DG.Tweening;
using EventDispatcher;
using TMPro;
using UnityEngine;

public class CoinView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI txtCoin;
    [Tooltip("Icon coin — đích cho coin bay tới. Để trống = tự tìm con có tên chứa \"icon\".")]
    [SerializeField] private RectTransform icon;
    [SerializeField] private float punch = 0.25f;

    private int _displayed;
    private CancellationTokenSource _cts;

    /// <summary>Số coin đang hiện trên thanh (có thể chậm hơn UseProfile.Coin khi coin đang bay tới).</summary>
    public int Displayed => _displayed;

    /// <summary>Đích coin bay tới (icon coin, không có thì chính thanh).</summary>
    public Transform Icon
    {
        get
        {
            if (icon != null) return icon;

            foreach (Transform child in transform)
            {
                if (!child.name.ToLowerInvariant().Contains("icon")) continue;
                icon = child as RectTransform;
                break;
            }

            return icon != null ? icon : transform;
        }
    }

    private void OnEnable()
    {
        this.RegisterListener(EventID.CHANGE_COIN, OnCoinChanged);

        _displayed = UseProfile.Coin;
        txtCoin.text = NumberFormatter.Format(_displayed);
    }

    private void OnDisable()
    {
        this.RemoveListener(EventID.CHANGE_COIN, OnCoinChanged);
        CancelCurrent();
    }

    /// <summary>Hiện ngay 1 giá trị (coin bay tới từng đợt). Sau cùng vẫn post CHANGE_COIN để đồng bộ.</summary>
    public void SetDisplayed(int value)
    {
        CancelCurrent();
        _displayed = value;
        txtCoin.text = NumberFormatter.Format(value);
    }

    /// <summary>Icon nảy khi coin chạm.</summary>
    public void Punch()
    {
        Transform target = Icon;
        target.DOKill(true);
        target.DOPunchScale(Vector3.one * punch, 0.2f, 1, 0f).SetUpdate(true).SetLink(target.gameObject);
    }

    private void OnCoinChanged(object _)
    {
        int target = UseProfile.Coin;
        if (target == _displayed) return;

        CancelCurrent();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);

        int from = _displayed;
        _displayed = target;

        txtCoin.CountTo(target, from: from, format: NumberFormatter.Format, token: _cts.Token).Forget();
    }

    private void CancelCurrent()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }
}
