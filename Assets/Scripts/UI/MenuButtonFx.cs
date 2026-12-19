using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    public enum Variant { Standard, Primary, Danger }

    private Button button;
    private Image background;
    private TMP_Text label;
    private Variant variant;
    private bool hovered, pressed, selected;

    public static void Apply(Button target, Variant variant,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        if (target == null) return;
        if (!target.TryGetComponent(out MenuButtonFx fx))
            fx = target.gameObject.AddComponent<MenuButtonFx>();
        fx.Configure(target, variant, alignment);
    }

    private void Configure(Button target, Variant style, TextAlignmentOptions alignment)
    {
        button = target;
        variant = style;
        background = target.targetGraphic as Image ?? target.GetComponent<Image>();
        label = target.GetComponentInChildren<TMP_Text>(true);
        target.transition = Selectable.Transition.None;
        if (background != null)
        {
            background.sprite = null;
            background.raycastTarget = true;
        }
        if (label != null)
        {
            if (TrattoriaUI.Font != null) label.font = TrattoriaUI.Font;
            label.text = label.text.Trim().ToUpperInvariant();
            label.fontStyle = FontStyles.Normal;
            label.enableAutoSizing = true;
            label.fontSizeMin = 13f;
            label.fontSizeMax = alignment == TextAlignmentOptions.Center ? 22f : 27f;
            label.characterSpacing = 2f;
            label.alignment = alignment;
            label.margin = alignment == TextAlignmentOptions.Center
                ? new Vector4(4f, 0f, 4f, 0f)
                : new Vector4(18f, 0f, 8f, 0f);
            label.raycastTarget = false;

            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        selected = EventSystem.current?.currentSelectedGameObject == gameObject;
        Refresh();
    }

    private void Refresh()
    {
        if (button == null || background == null) return;
        bool enabled = button.interactable;
        bool focus = enabled && (selected || pressed);
        var resting = variant == Variant.Primary && enabled ? TrattoriaUI.Raised : TrattoriaUI.Panel;
        if (focus)
            background.color = pressed ? Color.Lerp(TrattoriaUI.Gold, TrattoriaUI.Ink, .16f) : TrattoriaUI.Gold;
        else
            background.color = enabled && hovered ? Color.Lerp(TrattoriaUI.Raised, TrattoriaUI.Gold, .22f) : resting;
        if (label != null)
        {
            label.color = !enabled ? TrattoriaUI.Muted
                : focus ? TrattoriaUI.Ink
                : variant == Variant.Danger ? TrattoriaUI.Tomato : TrattoriaUI.Cream;
        }
    }

    public void OnPointerEnter(PointerEventData _) { hovered = true; Refresh(); }
    public void OnPointerExit(PointerEventData _) { hovered = pressed = false; Refresh(); }
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        pressed = true;
        Refresh();
    }
    public void OnPointerUp(PointerEventData _) { pressed = false; Refresh(); }
    public void OnSelect(BaseEventData _) { selected = true; Refresh(); }
    public void OnDeselect(BaseEventData _) { selected = false; Refresh(); }

    private void OnDisable()
    {
        selected = pressed = hovered = false;
        Refresh();
    }
}
