using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialPointer : MonoBehaviour
{
    public Transform Target { get; private set; }

    RectTransform _marker;
    RectTransform _canvas;

    public static TutorialPointer Create(Canvas canvas)
    {
        var marker = new GameObject("Next action", typeof(RectTransform)).AddComponent<TutorialPointer>();
        marker._canvas = (RectTransform)canvas.transform;
        marker._marker = (RectTransform)marker.transform;
        marker._marker.SetParent(marker._canvas, false);
        marker._marker.SetAsFirstSibling();
        marker._marker.sizeDelta = new Vector2(32f, 20f);
        marker._marker.localScale = Vector3.one * 1.35f;
        marker.AddStroke(-1, 9f, Color.black);
        marker.AddStroke(1, 9f, Color.black);
        marker.AddStroke(-1, 5f, TrattoriaUI.Gold);
        marker.AddStroke(1, 5f, TrattoriaUI.Gold);
        marker.gameObject.SetActive(false);
        return marker;
    }

    void AddStroke(int side, float width, Color color)
    {
        var stroke = new GameObject("Chevron", typeof(RectTransform)).AddComponent<Image>();
        stroke.raycastTarget = false;
        stroke.color = color;
        var rect = stroke.rectTransform;
        rect.SetParent(_marker, false);
        rect.sizeDelta = new Vector2(17f, width);
        rect.localRotation = Quaternion.Euler(0f, 0f, side * 36f);
        rect.anchoredPosition = new Vector2(side * 6f, 0f);
    }

    void OnRectTransformDimensionsChange()
    {
        if (Target != null && isActiveAndEnabled) PointAt(Target);
    }

    public void PointAt(Transform target)
    {
        Target = target;
        var camera = target != null ? Camera.main : null;
        var view = camera != null ? camera.WorldToViewportPoint(target.position) : Vector3.back;
        var size = _canvas.rect.size;
        var point = Vector2.Scale(new Vector2(view.x - .5f, view.y - .5f), size);
        point.y += 29f + 3f * Mathf.Sin(Time.time * 4f);
        bool visible = view.z > 0f && view.y >= 0f
            && Mathf.Abs(point.x) + 22f < size.x * .5f && point.y + 14f < size.y * .5f;
        if (visible) _marker.anchoredPosition = point;
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
    }
}
