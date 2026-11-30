using TMPro;
using UnityEngine;

/// <summary>Top bar gameplay: coin (CoinView riêng) bên trái + chữ "Level N" ở giữa.</summary>
public class GameTopBar : MonoBehaviour
{
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private string format = "Level {0}";

    /// <param name="level">Số level hiển thị (bắt đầu từ 1).</param>
    public void SetLevel(int level)
    {
        if (levelText != null) levelText.text = string.Format(format, level);
    }
}
