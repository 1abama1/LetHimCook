using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Screen-space type keeps the same proportions in the menu, the kitchen and the ledger.
public static class TrattoriaUI
{
    public static readonly Color Ink = new Color32(23, 18, 19, 255);
    public static readonly Color Panel = new Color32(39, 31, 30, 255);
    public static readonly Color Raised = new Color32(61, 48, 42, 255);
    public static readonly Color Rule = new Color32(119, 92, 64, 255);
    public static readonly Color Cream = new Color32(255, 239, 206, 255);
    public static readonly Color Muted = new Color32(206, 181, 151, 255);
    public static readonly Color Gold = new Color32(246, 184, 89, 255);
    public static readonly Color Tomato = new Color32(255, 133, 102, 255);
    public static readonly Color Sage = new Color32(169, 206, 149, 255);

    public static ColorBlock ButtonColors(bool primary)
    {
        var idle = primary ? Gold : Raised;
        var focus = primary ? Color.Lerp(Gold, Cream, .38f) : Color.Lerp(Raised, Rule, .66f);
        return new ColorBlock
        {
            normalColor = idle, selectedColor = focus, highlightedColor = focus,
            pressedColor = Color.Lerp(idle, Ink, .22f), disabledColor = Raised,
            colorMultiplier = 1f, fadeDuration = .08f
        };
    }

    static TMP_FontAsset _font;
    public static TMP_FontAsset Font
    {
        get
        {
            if (_font == null)
                _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Electronic Highway Sign SDF");
            return _font != null ? _font : TMP_Settings.defaultFontAsset;
        }
    }
}
