using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Nút nổi "TOOL": kéo được (nhớ vị trí), chạm để mở / đóng tool.</summary>
public class GameToolFab : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private const string PrefX = "gametool_fab_x";
    private const string PrefY = "gametool_fab_y";
    private const float DragThreshold = 12f;

    public Action Clicked;

    private RectTransform rect;
    private Vector2 pressPos;
    private bool dragged;

    private void Awake()
    {
        rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(PlayerPrefs.GetFloat(PrefX, 440f), PlayerPrefs.GetFloat(PrefY, 200f));
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressPos = eventData.position;
        dragged = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragged && Vector2.Distance(eventData.position, pressPos) < DragThreshold) return;

        dragged = true;
        var parent = (RectTransform)rect.parent;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;

        Vector2 size = parent.rect.size;
        local.x = Mathf.Clamp(local.x, -size.x * 0.5f + rect.rect.width * 0.5f, size.x * 0.5f - rect.rect.width * 0.5f);
        local.y = Mathf.Clamp(local.y, -size.y * 0.5f + rect.rect.height * 0.5f, size.y * 0.5f - rect.rect.height * 0.5f);
        rect.anchoredPosition = local;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (dragged)
        {
            PlayerPrefs.SetFloat(PrefX, rect.anchoredPosition.x);
            PlayerPrefs.SetFloat(PrefY, rect.anchoredPosition.y);
            PlayerPrefs.Save();
            return;
        }

        Clicked?.Invoke();
    }
}
