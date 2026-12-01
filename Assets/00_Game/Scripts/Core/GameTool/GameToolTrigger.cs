using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Gắn vào 1 UI bất kỳ (vd chữ "Level N" trên top bar): bấm liên tiếp 10 lần → hỏi mật khẩu mở GameTool.
/// Không cần Button, chỉ cần Graphic có Raycast Target.
/// </summary>
public class GameToolTrigger : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData) => GameTool.Click();
}
