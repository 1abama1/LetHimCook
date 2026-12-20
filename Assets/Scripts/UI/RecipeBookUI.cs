using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RecipeBookUI : MonoBehaviour
{
    public static RecipeBookUI Instance { get; private set; }

    public TMP_FontAsset customFont;

    private GameObject _root;
    private TMP_Text _title;
    private TMP_Text _summary;
    private TMP_Text _content;
    private TMP_Text _hints;
    private ScrollRect _scroll;
    private bool _inventory;
    private bool _isOpen;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
        Close();
    }

    void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (_isOpen && PlayerController.CancelPressed())
        {
            Close();
            return;
        }

        if (PlayerController.ActionPressed("Inventory")) TogglePage(true);
        else if (PlayerController.ActionPressed("RecipeBook")) TogglePage(false);

        if (!_isOpen) return;
        RefreshHints();
        if (_scroll == null) return;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad == null) return;
        float axis = pad.rightStick.y.ReadValue();
        if (Mathf.Abs(axis) < 0.15f) axis = pad.leftStick.y.ReadValue();
        if (Mathf.Abs(axis) < 0.15f) axis = pad.dpad.y.ReadValue();
        if (Mathf.Abs(axis) < 0.15f) return;
        float maxScroll = Mathf.Max(0f, _scroll.content.rect.height - _scroll.viewport.rect.height);
        if (maxScroll <= 0f) return;
        _scroll.verticalNormalizedPosition = Mathf.Clamp01(
            _scroll.verticalNormalizedPosition + (axis * 720f * Time.unscaledDeltaTime) / maxScroll);
    }

    private void TogglePage(bool inventory)
    {
        if (_isOpen && _inventory == inventory) { Close(); return; }
        if (!_isOpen && (ModalPause.WasBlockedThisFrame || GameManager.Instance?.IsWorldAvailable != true)) return;

        _inventory = inventory;
        if (inventory) StoryManager.Instance?.RecordInventoryOpened();
        Open();
    }

    public void Toggle() => TogglePage(false);

    public void Open()
    {
        _isOpen = true;
        ModalPause.Acquire(this);
        _root.SetActive(true);

        foreach (var label in _root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (customFont != null) label.font = customFont;
            else label.font = TrattoriaUI.Font;
        }

        RefreshData();
        RefreshHints();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
        _scroll.StopMovement();
        _scroll.content.anchoredPosition = Vector2.zero;
        AudioManager.Instance?.Play("ui_open");
    }

    private void RefreshHints()
    {
        if (_hints == null) return;
        _hints.text = PlayerController.ActiveUsesGamepad()
            ? "VIEW  Inventory     D-UP  Recipes     STICK  Scroll     B  Close"
            : "TAB  Inventory     R  Recipes     ESC  Close";
    }

    public void Close()
    {
        _isOpen = false;
        ModalPause.Release(this);
        if (_root != null) _root.SetActive(false);
    }

    private void RefreshData()
    {
        var story = StoryManager.Instance;
        var economy = PlayerEconomy.Instance;
        int cash = economy?.Money ?? 0;
        _title.text = _inventory ? "INVENTORY" : "RECIPE BOOK";
        _summary.text = story == null ? $"Cash ${cash}" : $"Day {story.CurrentDay}/{story.totalDays}    Cash ${cash}";
        _content.text = _inventory ? InventoryText(economy) : RecipeText();
    }

    private static string InventoryText(PlayerEconomy economy)
    {
        if (economy == null) return "No ingredients in stock.";

        var list = new StringBuilder();
        foreach (var stack in economy.inventory)
        {
            if (stack?.ingredient == null || stack.amount <= 0) continue;
            var portion = stack.Portion;
            string tone = ColorUtility.ToHtmlStringRGB(portion.IsUnsafe ? TrattoriaUI.Tomato : TrattoriaUI.Muted);
            string ready = portion.processed == IngredientData.ProcessType.None ? "" : " · Ready";
            list.AppendLine($"<b>{stack.ingredient.ingredientName} ×{stack.amount}</b>"
                + $"<pos=49%><color=#{tone}>{portion.QualityLabel} {portion.freshness}%{ready}</color>");
        }

        if (list.Length == 0) list.AppendLine("No ingredients in stock.").AppendLine();
        return list.AppendLine().Append($"<color=#{ColorUtility.ToHtmlStringRGB(TrattoriaUI.Gold)}>Salvage ×{economy.JunkLoot}</color>").ToString();
    }

    private static string RecipeText()
    {
        var manager = RecipeManager.Instance;
        if (manager == null) return "No recipes available.";

        var definitions = Resources.LoadAll<IngredientData>("Ingredients");
        var list = new StringBuilder();
        string gold = ColorUtility.ToHtmlStringRGB(TrattoriaUI.Gold);
        string muted = ColorUtility.ToHtmlStringRGB(TrattoriaUI.Muted);
        foreach (var recipe in manager.allRecipes)
        {
            if (recipe?.requiredIngredientNames == null) continue;

            var requirements = new List<string>();
            foreach (string name in recipe.requiredIngredientNames)
            {
                var definition = Array.Find(definitions, item => item.ingredientName == name);
                string process = definition != null && definition.requiredProcess != IngredientData.ProcessType.None
                    ? $" ({definition.requiredProcess})" : "";
                requirements.Add(name + process);
            }

            if (list.Length > 0) list.AppendLine().AppendLine();
            list.AppendLine($"<b>{recipe.recipeName}</b><pos=66%><color=#{gold}>${recipe.basePayment}</color>"
                + $"<pos=83%><color=#{muted}>Day {recipe.firstDay}+</color>")
                .Append($"<color=#{muted}>{string.Join(" + ", requirements)}</color>");
        }

        return list.Length == 0 ? "No recipes available." : list.ToString();
    }

    private void BuildUI()
    {
        var canvasRect = CreateRect("RecipeBookCanvas", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRect.gameObject.AddComponent<GraphicRaycaster>();

        var shade = CreateRect("Shade", canvasRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        shade.gameObject.AddComponent<Image>().color = new Color(0.055f, 0.038f, 0.028f, 0.74f);
        _root = shade.gameObject;

        var panel = CreateRect("NotebookPanel", shade, Vector2.one * 0.5f, Vector2.one * 0.5f,
            new Vector2(-520, -390), new Vector2(520, 390));
        panel.gameObject.AddComponent<Image>().color = TrattoriaUI.Panel;
        AddRule("HeaderRule", panel, 1f, new Vector2(36, -109), new Vector2(-36, -107));
        AddRule("FooterRule", panel, 0f, new Vector2(36, 63), new Vector2(-36, 65));

        _title = CreateLabel("Title", panel, new Vector2(0, 1), new Vector2(0.61f, 1),
            new Vector2(36, -93), new Vector2(0, -24), 43, TrattoriaUI.Cream);
        _summary = CreateLabel("CampaignSummary", panel, new Vector2(0.61f, 1), Vector2.one,
            new Vector2(0, -93), new Vector2(-36, -24), 20, TrattoriaUI.Muted);
        _summary.alignment = TextAlignmentOptions.Right;

        var scrollArea = CreateRect("NotebookScroll", panel, Vector2.zero, Vector2.one,
            new Vector2(36, 69), new Vector2(-36, -125));
        scrollArea.gameObject.AddComponent<Image>().color = Color.clear;
        _scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 48f;

        var viewport = CreateRect("Viewport", scrollArea, Vector2.zero, Vector2.one,
            new Vector2(0, 12), new Vector2(-25, -8));
        viewport.gameObject.AddComponent<RectMask2D>();
        _scroll.viewport = viewport;

        _content = CreateLabel("Entries", viewport, new Vector2(0, 1), Vector2.one,
            new Vector2(0, -25), Vector2.zero, 25, TrattoriaUI.Cream);
        _content.rectTransform.pivot = new Vector2(0.5f, 1f);
        _content.rectTransform.anchoredPosition = Vector2.zero;
        _content.alignment = TextAlignmentOptions.TopLeft;
        _content.lineSpacing = 12f;
        var fit = _content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _scroll.content = _content.rectTransform;

        var track = CreateRect("Scrollbar", scrollArea, Vector2.right, Vector2.one,
            new Vector2(-18, 14), new Vector2(-8, -14));
        track.gameObject.AddComponent<Image>().color = TrattoriaUI.Rule;
        var handleSpace = CreateRect("HandleSpace", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var handle = CreateRect("Handle", handleSpace, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = TrattoriaUI.Gold;
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.targetGraphic = handleImage;
        scrollbar.handleRect = handle;
        _scroll.verticalScrollbar = scrollbar;
        _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var hints = CreateLabel("Controls", panel, Vector2.zero, Vector2.right,
            new Vector2(36, 14), new Vector2(-36, 56), 22, TrattoriaUI.Muted);
        hints.text = "TAB  Inventory     R  Recipes     ESC  Close";
        _hints = hints;
    }

    private static void AddRule(string name, Transform parent, float anchorY, Vector2 insetMin, Vector2 insetMax)
    {
        var rule = CreateRect(name, parent, new Vector2(0f, anchorY), new Vector2(1f, anchorY), insetMin, insetMax);
        var image = rule.gameObject.AddComponent<Image>();
        image.color = TrattoriaUI.Rule;
        image.raycastTarget = false;
    }

    private static TMP_Text CreateLabel(string name, Transform parent, Vector2 min, Vector2 max,
        Vector2 insetMin, Vector2 insetMax, float size, Color color)
    {
        var rect = CreateRect(name, parent, min, max, insetMin, insetMax);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max,
        Vector2 insetMin, Vector2 insetMax)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = insetMin;
        rect.offsetMax = insetMax;
        return rect;
    }
}
