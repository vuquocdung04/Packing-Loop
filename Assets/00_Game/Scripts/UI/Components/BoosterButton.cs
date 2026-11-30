using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum BoosterType
{
    ExtraSlot, // +1: thêm 1 chỗ
    Shuffle,   // xáo xe
    Pick,      // bàn tay: chọn 1 xe bất kỳ
}

/// <summary>1 nút booster ở thanh dưới: nền tròn xanh + icon + badge đỏ số lượng.</summary>
[RequireComponent(typeof(Button))]
public class BoosterButton : MonoBehaviour
{
    [SerializeField] private BoosterType type;
    [SerializeField] private GameObject badge;
    [SerializeField] private TMP_Text amountText;

    public BoosterType Type => type;
    public RectTransform Icon => transform.Find("Icon") as RectTransform;
    public event Action<BoosterButton> Clicked;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => Clicked?.Invoke(this));
    }

    public void SetAmount(int amount)
    {
        if (badge != null) badge.SetActive(amount > 0);
        if (amountText != null) amountText.text = amount.ToString();
    }
}
