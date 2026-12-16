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

    private static readonly Color Panel = new Color32(17, 28, 36, 255);
    private static readonly Color ListBackground = new Color32(25, 39, 49, 255);
    private static readonly Color Ink = new Color32(245, 238, 219, 255);
    private static readonly Color Muted = new Color32(181, 198, 205, 255);
    private static readonly Color Gold = new Color32(242, 192, 106, 255);

    private GameObject _root;
    private TMP_Text _title;
    private TMP_Text _summary;
    private TMP_Text _content;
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
        if (_isOpen && PlayerController.ActionPressed("Pause"))
        {
            Close();
            return;
        }

        if (PlayerController.ActionPressed("Inventory")) TogglePage(true);
        else if (PlayerController.ActionPressed("RecipeBook")) TogglePage(false);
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
            else StoryManager.ApplyFont(label);
        }

        RefreshData();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
        _scroll.StopMovement();
        _scroll.content.anchoredPosition = Vector2.zero;
        AudioManager.Instance?.Play("ui_open");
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
        string debt = story == null ? "" : $"    /    Debt ${story.totalDebt}    /    Day {story.CurrentDay} of {story.totalDays}";
        _summary.text = $"Cash ${cash}{debt}";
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
            string tone = portion.IsUnsafe ? "#F4A29B" : "#B5C6CD";
            string ready = portion.processed == IngredientData.ProcessType.None ? "" : "  /  Ready";
            list.AppendLine($"<b>{stack.ingredient.ingredientName} ×{stack.amount}</b>")
                .AppendLine($"<color={tone}>{portion.QualityLabel} {portion.freshness}%{ready}</color>")
                .AppendLine();
        }

        if (list.Length == 0) list.AppendLine("No ingredients in stock.").AppendLine();
        return list.Append($"<color=#F2C06A>Salvage ×{economy.JunkLoot}</color>").ToString();
    }

    private static string RecipeText()
    {
        var manager = RecipeManager.Instance;
        if (manager == null) return "No recipes available.";

        var definitions = Resources.LoadAll<IngredientData>("Ingredients");
        var list = new StringBuilder();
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
            list.AppendLine($"<b>{recipe.recipeName}</b>    <color=#F2C06A>${recipe.basePayment}</color>    <color=#B5C6CD>Day {recipe.firstDay}+</color>")
                .Append($"<color=#B5C6CD>{string.Join(" + ", requirements)}</color>");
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
        shade.gameObject.AddComponent<Image>().color = new Color32(0, 0, 0, 155);
        _root = shade.gameObject;

        var panel = CreateRect("NotebookPanel", shade, Vector2.one * 0.5f, Vector2.one * 0.5f,
            new Vector2(-520, -390), new Vector2(520, 390));
        panel.gameObject.AddComponent<Image>().color = Panel;
        var rule = CreateRect("HeaderAccent", panel, new Vector2(0f, 1f), Vector2.one,
            new Vector2(0, -4), Vector2.zero);
        rule.gameObject.AddComponent<Image>().color = Gold;

        _title = CreateLabel("Title", panel, new Vector2(0, 1), Vector2.one,
            new Vector2(36, -76), new Vector2(-36, -24), 38, Ink);
        _summary = CreateLabel("CampaignSummary", panel, new Vector2(0, 1), Vector2.one,
            new Vector2(36, -124), new Vector2(-36, -80), 24, Gold);

        var scrollArea = CreateRect("NotebookScroll", panel, Vector2.zero, Vector2.one,
            new Vector2(36, 69), new Vector2(-36, -138));
        scrollArea.gameObject.AddComponent<Image>().color = ListBackground;
        _scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 48f;

        var viewport = CreateRect("Viewport", scrollArea, Vector2.zero, Vector2.one,
            new Vector2(22, 14), new Vector2(-33, -14));
        viewport.gameObject.AddComponent<RectMask2D>();
        _scroll.viewport = viewport;

        _content = CreateLabel("Entries", viewport, new Vector2(0, 1), Vector2.one,
            new Vector2(0, -24), Vector2.zero, 25, Ink);
        _content.rectTransform.pivot = new Vector2(0.5f, 1f);
        _content.rectTransform.anchoredPosition = Vector2.zero;
        _content.alignment = TextAlignmentOptions.TopLeft;
        var fit = _content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _scroll.content = _content.rectTransform;

        var track = CreateRect("Scrollbar", scrollArea, Vector2.right, Vector2.one,
            new Vector2(-18, 14), new Vector2(-8, -14));
        track.gameObject.AddComponent<Image>().color = Panel;
        var handleSpace = CreateRect("HandleSpace", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var handle = CreateRect("Handle", handleSpace, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Gold;
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.targetGraphic = handleImage;
        scrollbar.handleRect = handle;
        _scroll.verticalScrollbar = scrollbar;
        _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var hints = CreateLabel("Controls", panel, Vector2.zero, Vector2.right,
            new Vector2(36, 14), new Vector2(-36, 56), 22, Muted);
        hints.text = "TAB  Inventory     R  Recipes     ESC  Close";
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
