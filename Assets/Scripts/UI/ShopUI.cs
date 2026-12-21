using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance { get; private set; }
    public bool IsShopping => _isShopping;

    private const int MaxQuantity = 5;

    private GameObject _root;
    private CanvasGroup _rootGroup;
    private RectTransform _windowRT;
    private ScrollRect _marketScroll;
    private ScrollRect _stockScroll;
    private TMP_Text _cashLabel;
    private TMP_Text _salvageLabel;
    private TMP_Text _sellLabel;
    private TMP_Text _quantityLabel;
    private TMP_Text _usableTabLabel;
    private TMP_Text _unsafeTabLabel;
    private TMP_Text _emptyMarketLabel;
    private TMP_Text _emptyStockLabel;
    private TMP_Text _status;
    private TMP_Text _marketNotice;
    private TMP_Text _sharpenLabel;
    private Button _sharpenButton;
    private Button _sellButton;
    private Button _continueButton;
    private Button _decreaseButton;
    private Button _increaseButton;
    private Button _usableTab;
    private Button _unsafeTab;

    private bool _isShopping;
    private bool _shopRoutineRunning;
    private bool _showUnsafe;
    private int _quantity = 1;
    private GameObject _lastSelection;

    private readonly List<IngredientData> _purchasableIngredients = new();
    private readonly HashSet<string> _scannedNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _usableByName = new(StringComparer.Ordinal);
    private readonly List<MarketCardView> _marketCards = new();
    private readonly List<StockCardView> _stockCards = new();

    private sealed class MarketCardView
    {
        public GameObject row;
        public Image icon;
        public TMP_Text name;
        public TMP_Text stock;
        public TMP_Text unitPrice;
        public Button buy;
        public TMP_Text buyLabel;
        public IngredientData ingredient;
    }

    private sealed class StockCardView
    {
        public GameObject row;
        public Image icon;
        public TMP_Text name;
        public TMP_Text condition;
        public TMP_Text freshness;
        public TMP_Text quantity;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildUI();
        _root.SetActive(false);
    }

    private void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (_isShopping && PlayerController.CancelPressed())
        {
            OnContinuePressed();
            return;
        }
        if (!_shopRoutineRunning && PlayerController.ActionPressed("Shop") && !ModalPause.WasBlockedThisFrame
            && GameManager.Instance?.IsWorldAvailable == true && GameManager.Instance.currentPhase == GamePhase.Day)
            StartCoroutine(ShowShopCoroutine());
    }

    private void LateUpdate()
    {
        if (!_isShopping || _root == null || !_root.activeInHierarchy) return;
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == _lastSelection) return;
        _lastSelection = selected;
        if (selected == null) return;
        ScrollIntoView(_marketScroll, selected.transform);
        ScrollIntoView(_stockScroll, selected.transform);
    }

    private static void ScrollIntoView(ScrollRect scroll, Transform item)
    {
        if (scroll == null || scroll.viewport == null || scroll.content == null || !item.IsChildOf(scroll.content)) return;
        var content = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, scroll.content);
        float scrollableHeight = content.size.y - scroll.viewport.rect.height;
        if (scrollableHeight <= 0f) return;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, item);
        float above = bounds.max.y - scroll.viewport.rect.yMax;
        float below = bounds.min.y - scroll.viewport.rect.yMin;
        float offset = above > 0f ? above : Mathf.Min(0f, below);
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + offset / scrollableHeight);
    }

    private void ScanForIngredients()
    {
        _purchasableIngredients.Clear();
        _scannedNames.Clear();
        foreach (var ingredient in CampaignConfig.Active.StartingInventory)
        {
            if (ingredient != null && !string.IsNullOrWhiteSpace(ingredient.ingredientName)
                && !new IngredientPortion(ingredient).IsUnsafe
                && _scannedNames.Add(ingredient.ingredientName))
                _purchasableIngredients.Add(ingredient);
        }

        _purchasableIngredients.Sort((a, b) => StringComparer.Ordinal.Compare(a.ingredientName, b.ingredientName));
    }

    public IEnumerator ShowShopCoroutine()
    {
        if (_shopRoutineRunning) yield break;
        _shopRoutineRunning = true;
        _isShopping = true;
        _quantity = 1;
        _showUnsafe = false;
        SetStatus(StoryManager.Instance != null && StoryManager.Instance.TutorialActive
            ? "Check your stock. Buy only what you need." : "", TrattoriaUI.Muted);
        ModalPause.Acquire(this);

        EnsureEventSystem();
        ScanForIngredients();

        _root.SetActive(true);
        _rootGroup.interactable = true;
        RefreshUI();
        ScrollToTop(_marketScroll);
        ScrollToTop(_stockScroll);
        EventSystem.current?.SetSelectedGameObject(_continueButton.gameObject);

        yield return AnimateShop(true);
        yield return new WaitForSecondsRealtime(0.08f);

        while (_isShopping)
            yield return null;

        _rootGroup.interactable = false;
        yield return AnimateShop(false);
        _root.SetActive(false);
        _shopRoutineRunning = false;
        ModalPause.Release(this);
    }

    public void OnContinuePressed()
    {
        if (!_isShopping) return;
        _isShopping = false;
        AudioManager.Instance?.Play("buy_ingredients");
    }

    public void OnSellJunkPressed()
    {
        var economy = PlayerEconomy.Instance;
        if (!_isShopping || economy == null || economy.JunkLoot <= 0) return;

        int quantity = economy.JunkLoot;
        int before = economy.Money;
        economy.SellJunkLoot();
        SetStatus($"Sold {quantity} junk for ${economy.Money - before}.", TrattoriaUI.Sage);
        AudioManager.Instance?.Play("buy_ingredients");
        RefreshUI();
    }

    public void BuyIngredient(IngredientData ingredient)
    {
        var economy = PlayerEconomy.Instance;
        if (!_isShopping || economy == null || ingredient == null || !_purchasableIngredients.Contains(ingredient))
            return;

        int unitPrice = KitchenSupplies.UnitPrice(ingredient, CurrentDay);
        long total = (long)_quantity * unitPrice;
        if (!economy.BuyIngredient(ingredient, _quantity, unitPrice))
        {
            SetStatus(total > economy.Money ? $"You need ${total - economy.Money} more." : "Purchase unavailable.", TrattoriaUI.Tomato);
            AudioManager.Instance?.Play("error");
            RefreshUI();
            return;
        }

        SetStatus($"Bought {_quantity} x {ingredient.ingredientName} for ${total}.", TrattoriaUI.Sage);
        AudioManager.Instance?.Play("buy_ingredients");
        RefreshUI();
    }

    private void SharpenKnife()
    {
        if (!_isShopping || !KitchenSupplies.TrySharpen(PlayerEconomy.Instance, CurrentDay)) return;

        SetStatus("Knife sharpened for the rest of the week.", TrattoriaUI.Sage);
        AudioManager.Instance?.Play("buy_ingredients");
        RefreshUI();
    }

    private static int CurrentDay => GameManager.Instance?.Day ?? 1;

    private void SetStatus(string message, Color color)
    {
        _status.text = message;
        _status.color = color;
    }

    private void ChangeQuantity(int change)
    {
        if (!_isShopping) return;
        _quantity = Mathf.Clamp(_quantity + change, 1, MaxQuantity);
        RefreshUI();
    }

    private void ShowStock(bool unsafeStock)
    {
        if (!_isShopping || _showUnsafe == unsafeStock) return;
        _showUnsafe = unsafeStock;
        RefreshUI();
        ScrollToTop(_stockScroll);
    }

    private TMP_Text _forecast;

    private void RefreshUI()
    {
        var economy = PlayerEconomy.Instance;
        if (economy == null) return;

        var config = CampaignConfig.Active;
        int day = CurrentDay;
        int shortfall = economy.DebtSettled ? 0 : Mathf.Max(0, config.TotalDebt - economy.Money);
        int pace = Mathf.CeilToInt(shortfall / (float)Mathf.Max(1, config.TotalDays - day + 1));
        var game = GameManager.Instance;
        int seconds = Mathf.CeilToInt(game?.phaseTimer ?? config.PreparationDuration);
        string phase = game?.State == CampaignState.RestaurantOpen ? "Service" : "Prep";
        _forecast.text = $"Day {day}/{config.TotalDays}    {phase} {seconds}s    Shift goal +${pace} net    Closing cost ${config.OperatingExpense}";
        _marketNotice.text = KitchenSupplies.MarketNotice(day);
        _sharpenButton.interactable = _isShopping && KitchenSupplies.CanSharpen(economy, day);
        _sharpenLabel.text = KitchenSupplies.SharpenedKnife ? "Sharpened"
            : day == 1 ? "From day 2"
            : day > 6 ? "Closed"
            : $"Pay ${KitchenSupplies.SharpeningPrice}";
        _cashLabel.text = $"${economy.Money}";
        _quantityLabel.text = _quantity.ToString();
        _decreaseButton.interactable = _isShopping && _quantity > 1;
        _increaseButton.interactable = _isShopping && _quantity < MaxQuantity;

        int junkCount = economy.JunkLoot;
        _salvageLabel.text = $"Salvage ×{junkCount}";
        _sellButton.interactable = _isShopping && junkCount > 0;
        long salvageValue = (long)junkCount * CampaignConfig.Active.JunkSalePrice;
        _sellLabel.text = junkCount > 0 ? $"Sell all  +${salvageValue}" : "Sell all";

        RefreshStock((IReadOnlyList<IngredientStack>)economy.inventory ?? Array.Empty<IngredientStack>());
        RefreshMarket(economy.Money);
    }

    private void RefreshStock(IReadOnlyList<IngredientStack> inventory)
    {
        _usableByName.Clear();
        long usableUnits = 0;
        long unsafeUnits = 0;
        int rowIndex = 0;
        foreach (var stack in inventory)
        {
            if (stack?.ingredient == null || stack.amount <= 0) continue;

            var portion = stack.Portion;
            if (portion.IsUnsafe)
                unsafeUnits += stack.amount;
            else
            {
                usableUnits += stack.amount;
                string name = stack.ingredient.ingredientName ?? "";
                _usableByName.TryGetValue(name, out long count);
                _usableByName[name] = count + stack.amount;
            }

            if (portion.IsUnsafe != _showUnsafe) continue;
            if (rowIndex == _stockCards.Count) _stockCards.Add(CreateStockCard());
            BindStockCard(_stockCards[rowIndex++], stack, portion);
        }

        for (int i = rowIndex; i < _stockCards.Count; i++)
            _stockCards[i].row.SetActive(false);

        SetTab(_usableTab, _usableTabLabel, $"Usable  ({usableUnits})", !_showUnsafe, TrattoriaUI.Gold);
        SetTab(_unsafeTab, _unsafeTabLabel, $"Unsafe  ({unsafeUnits})", _showUnsafe, TrattoriaUI.Tomato);

        _emptyStockLabel.text = _showUnsafe ? "No unsafe food in stock" : "No usable food in stock";
        _emptyStockLabel.gameObject.SetActive(rowIndex == 0);
    }

    private void RefreshMarket(int cash)
    {
        for (int i = 0; i < _purchasableIngredients.Count; i++)
        {
            if (i == _marketCards.Count) _marketCards.Add(CreateMarketCard());
            var view = _marketCards[i];
            var ingredient = _purchasableIngredients[i];
            int unitPrice = KitchenSupplies.UnitPrice(ingredient, CurrentDay);
            long cost = (long)_quantity * unitPrice;
            _usableByName.TryGetValue(ingredient.ingredientName, out long inStock);
            bool canAfford = cash >= cost;
            view.ingredient = ingredient;
            view.row.name = "MarketCard_" + ingredient.ingredientName;
            view.name.text = ingredient.ingredientName;
            view.stock.text = $"Usable in stock: {inStock}";
            view.unitPrice.text = $"${unitPrice} each";
            view.buy.interactable = _isShopping && canAfford;
            view.buyLabel.text = canAfford ? $"Buy {_quantity} / ${cost}" : $"${cost} / short ${cost - cash}";
            view.buyLabel.color = canAfford ? TrattoriaUI.Cream : TrattoriaUI.Muted;
            SetIcon(view.icon, ingredient.sprite);
            view.row.SetActive(true);
        }

        for (int i = _purchasableIngredients.Count; i < _marketCards.Count; i++)
            _marketCards[i].row.SetActive(false);

        _emptyMarketLabel.gameObject.SetActive(_purchasableIngredients.Count == 0);
    }

    private MarketCardView CreateMarketCard()
    {
        var row = CreateRow(_marketScroll.content, "MarketCard", 60f);
        var view = new MarketCardView
        {
            row = row,
            icon = CreateIcon(row.transform),
            name = CreateText("Name", row.transform, "", 21f, TrattoriaUI.Cream, TextAlignmentOptions.Left, 0.115f, 0.43f, 0.51f, 0.94f, true),
            stock = CreateText("Stock", row.transform, "", 15f, TrattoriaUI.Muted, TextAlignmentOptions.Left, 0.115f, 0.06f, 0.51f, 0.46f),
            unitPrice = CreateText("UnitPrice", row.transform, "", 16f, TrattoriaUI.Gold, TextAlignmentOptions.Right, 0.51f, 0.14f, 0.67f, 0.86f)
        };

        view.buy = CreateButton("Buy", row.transform, "", 16f, TrattoriaUI.Raised,
            0.708f, 0.15f, 0.99f, 0.85f, () => BuyIngredient(view.ingredient), out view.buyLabel);
        return view;
    }

    private StockCardView CreateStockCard()
    {
        var row = CreateRow(_stockScroll.content, "StockCard", 53f);
        return new StockCardView
        {
            row = row,
            icon = CreateIcon(row.transform),
            name = CreateText("Name", row.transform, "", 19f, TrattoriaUI.Cream, TextAlignmentOptions.Left, 0.13f, 0.46f, 0.72f, 0.94f, true),
            condition = CreateText("Condition", row.transform, "", 15f, TrattoriaUI.Muted, TextAlignmentOptions.Left,
                0.13f, 0.08f, 0.72f, 0.47f),
            quantity = CreateText("Quantity", row.transform, "", 19f, TrattoriaUI.Cream, TextAlignmentOptions.Right,
                0.74f, 0.46f, 0.965f, 0.94f, true),
            freshness = CreateText("Freshness", row.transform, "", 14f, TrattoriaUI.Muted, TextAlignmentOptions.Right,
                0.74f, 0.08f, 0.965f, 0.47f)
        };
    }

    private static void BindStockCard(StockCardView view, IngredientStack stack, IngredientPortion portion)
    {
        string freshness = portion.FreshnessLabel;
        Color stateColor = portion.IsUnsafe ? TrattoriaUI.Tomato : freshness == "Fresh" ? TrattoriaUI.Sage : TrattoriaUI.Gold;
        view.row.name = "StockCard_" + stack.ingredient.ingredientName;
        view.name.text = stack.ingredient.ingredientName;
        view.condition.text = portion.IsContaminated && (freshness is "Spoiled" or "Rotten")
            ? $"{freshness} + Contaminated"
            : portion.QualityLabel;
        view.condition.color = stateColor;
        view.freshness.text = $"{portion.freshness}% fresh";
        view.quantity.text = $"x{stack.amount}";
        SetIcon(view.icon, stack.ingredient.sprite);
        view.row.SetActive(true);
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("[ShopCanvas]");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 995;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasGo.AddComponent<GraphicRaycaster>();

        _root = CreateRect("ShopUI_Root", canvasGo.transform, 0f, 0f, 1f, 1f);
        _rootGroup = _root.AddComponent<CanvasGroup>();
        var overlay = CreateRect("Overlay", _root.transform, 0f, 0f, 1f, 1f).AddComponent<Image>();
        overlay.color = new Color(0.055f, 0.038f, 0.028f, 0.74f);

        var window = CreatePanel("Window", _root.transform, TrattoriaUI.Panel, 0.055f, 0.065f, 0.945f, 0.935f);
        _windowRT = window.GetComponent<RectTransform>();
        BuildHeader(window.transform);
        BuildMarketPanel(window.transform);
        BuildStockPanel(window.transform);
        BuildFooter(window.transform);
    }

    private void BuildHeader(Transform window)
    {
        var header = CreateRect("Header", window, 0.034f, 0.837f, 0.966f, 0.98f).transform;
        CreateRule(header, 0f, 0f, 1f, 0.02f, TrattoriaUI.Rule);
        CreateText("Title", header, "Kitchen Market", 43f, TrattoriaUI.Cream, TextAlignmentOptions.Left,
            0f, 0.40f, 0.74f, 0.99f, true);
        _forecast = CreateText("Shift forecast", header, "", 20f, TrattoriaUI.Muted, TextAlignmentOptions.Left,
            0f, 0.06f, 0.80f, 0.40f);

        CreateText("Caption", header, "Cash on hand", 15f, TrattoriaUI.Muted, TextAlignmentOptions.Right,
            0.8f, 0.69f, 1f, 0.95f);
        _cashLabel = CreateText("MoneyValue", header, "", 34f, TrattoriaUI.Gold, TextAlignmentOptions.Right,
            0.8f, 0.09f, 1f, 0.68f, true);
    }

    private void BuildMarketPanel(Transform window)
    {
        var panel = CreateRect("Market", window, 0.034f, 0.152f, 0.579f, 0.81f).transform;
        CreateText("Title", panel, "Buy ingredients", 25f, TrattoriaUI.Cream, TextAlignmentOptions.Left,
            0f, 0.888f, 0.54f, 1f, true);
        _marketNotice = CreateText("Market notice", panel, "", 15f, TrattoriaUI.Muted, TextAlignmentOptions.Left,
            0f, 0.805f, 0.97f, 0.889f);

        CreateText("QuantityCaption", panel, "Quantity", 15f, TrattoriaUI.Muted, TextAlignmentOptions.Right,
            0.52f, 0.89f, 0.682f, 0.975f);
        _decreaseButton = CreateButton("DecreaseQuantity", panel, "-", 23f, TrattoriaUI.Raised,
            0.702f, 0.89f, 0.778f, 0.975f, () => ChangeQuantity(-1), out _);
        _quantityLabel = CreateText("QuantityValue", panel, "", 20f, TrattoriaUI.Cream, TextAlignmentOptions.Center,
            0.778f, 0.89f, 0.894f, 0.975f, true);
        _increaseButton = CreateButton("IncreaseQuantity", panel, "+", 23f, TrattoriaUI.Raised,
            0.894f, 0.89f, 0.97f, 0.975f, () => ChangeQuantity(1), out _);

        _marketScroll = CreateScrollArea(panel, "MarketScroll", 0f, 0.023f, 0.995f, 0.804f);
        _emptyMarketLabel = CreateText("EmptyMarket", panel, "No ingredients for sale", 17f, TrattoriaUI.Muted,
            TextAlignmentOptions.Center, 0.10f, 0.28f, 0.90f, 0.62f);
    }

    private void BuildStockPanel(Transform window)
    {
        CreateRule(window, 0.596f, 0.155f, 0.597f, 0.79f, TrattoriaUI.Rule);
        var panel = CreateRect("Stock", window, 0.615f, 0.152f, 0.966f, 0.81f).transform;
        CreateText("Title", panel, "Kitchen stock", 25f, TrattoriaUI.Cream, TextAlignmentOptions.Left,
            0f, 0.888f, 1f, 1f, true);

        _usableTab = CreateButton("UsableStock", panel, "", 19f, TrattoriaUI.Raised,
            0f, 0.779f, 0.486f, 0.873f, () => ShowStock(false), out _usableTabLabel);
        _unsafeTab = CreateButton("UnsafeStock", panel, "", 19f, TrattoriaUI.Raised,
            0.514f, 0.779f, 1f, 0.873f, () => ShowStock(true), out _unsafeTabLabel);

        _stockScroll = CreateScrollArea(panel, "StockScroll", 0f, 0.158f, 1f, 0.756f);
        CreateRule(panel, 0f, 0.15f, 1f, 0.153f, TrattoriaUI.Rule);
        var service = CreateRect("Knife service", panel, 0f, 0.01f, 1f, 0.134f).transform;
        CreateText("Title", service, "Knife sharpening", 18f, TrattoriaUI.Cream, TextAlignmentOptions.Left,
            0f, 0.50f, 0.62f, 0.95f, true);
        CreateText("Effect", service, $"-{KitchenSupplies.ChopTimeReduction}% chopping time", 14f, TrattoriaUI.Muted,
            TextAlignmentOptions.Left, 0f, 0.08f, 0.62f, 0.50f);
        _sharpenButton = CreateButton("SharpenKnife", service, "", 16f, TrattoriaUI.Raised,
            0.64f, 0.15f, 1f, 0.85f, SharpenKnife, out _sharpenLabel);
        _emptyStockLabel = CreateText("EmptyStock", panel, "", 17f, TrattoriaUI.Muted, TextAlignmentOptions.Center,
            0.10f, 0.25f, 0.90f, 0.56f);
    }

    private void BuildFooter(Transform window)
    {
        var footer = CreateRect("Footer", window, 0.034f, 0f, 0.966f, 0.13f).transform;
        CreateRule(footer, 0f, 0.985f, 1f, 1f, TrattoriaUI.Rule);
        _salvageLabel = CreateText("SalvageCount", footer, "", 17f, TrattoriaUI.Muted, TextAlignmentOptions.Left,
            0f, 0.24f, 0.161f, 0.76f, true);
        _sellButton = CreateButton("SellSalvage", footer, "", 17f, TrattoriaUI.Raised,
            0.164f, 0.26f, 0.325f, 0.74f, OnSellJunkPressed, out _sellLabel);
        _status = CreateText("PurchaseStatus", footer, "", 16f, TrattoriaUI.Muted, TextAlignmentOptions.Left,
            0.356f, 0.2f, 0.735f, 0.8f);
        _continueButton = CreateButton("ContinueBtn", footer, "Back to kitchen", 22f, TrattoriaUI.Gold,
            0.747f, 0.19f, 1f, 0.81f, OnContinuePressed, out _);
    }

    private IEnumerator AnimateShop(bool opening)
    {
        const float duration = 0.16f;
        float elapsed = 0f;
        float fromAlpha = opening ? 0f : 1f;
        float toAlpha = opening ? 1f : 0f;
        Vector3 fromScale = opening ? Vector3.one * 0.965f : Vector3.one;
        Vector3 toScale = opening ? Vector3.one : Vector3.one * 0.985f;

        _rootGroup.alpha = fromAlpha;
        _windowRT.localScale = fromScale;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            _rootGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, eased);
            _windowRT.localScale = Vector3.LerpUnclamped(fromScale, toScale, eased);
            yield return null;
        }

        _rootGroup.alpha = toAlpha;
        _windowRT.localScale = toScale;
    }

    private static GameObject CreateRow(Transform content, string name, float height)
    {
        var row = CreateRect(name, content, 0f, 0f, 1f, 1f);
        CreateRule(row.transform, 0f, 0f, 1f, 0.02f, TrattoriaUI.Rule);
        row.AddComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    private static Image CreateIcon(Transform row)
    {
        var icon = CreateRect("Icon", row, 0.016f, 0.21f, 0.095f, 0.79f).AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }

    private static void SetIcon(Image image, Sprite sprite)
    {
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    private static ScrollRect CreateScrollArea(Transform parent, string name, float x0, float y0, float x1, float y1)
    {
        var scroll = CreatePanel(name, parent, Color.clear, x0, y0, x1, y1);
        scroll.GetComponent<Image>().raycastTarget = true;
        var viewport = CreateRect("Viewport", scroll.transform, 0f, 0f, 1f, 1f);
        var viewportRT = viewport.GetComponent<RectTransform>();
        viewportRT.offsetMax = new Vector2(-17f, 0f);
        viewport.AddComponent<RectMask2D>();

        var content = new GameObject("Content", typeof(RectTransform));
        var contentRT = content.GetComponent<RectTransform>();
        contentRT.SetParent(viewportRT, false);
        contentRT.anchorMin = new Vector2(0f, 1f);
        contentRT.anchorMax = new Vector2(1f, 1f);
        contentRT.pivot = new Vector2(0.5f, 1f);
        contentRT.anchoredPosition = Vector2.zero;
        contentRT.sizeDelta = Vector2.zero;

        var layout = content.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 4, 0, 0);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var barGo = CreateRect("Scrollbar", scroll.transform, 1f, 0f, 1f, 1f);
        var barRT = barGo.GetComponent<RectTransform>();
        barRT.offsetMin = new Vector2(-14f, 7f);
        barRT.offsetMax = new Vector2(-6f, -7f);
        barGo.AddComponent<Image>().color = TrattoriaUI.Rule;
        var slidingArea = CreateRect("SlidingArea", barGo.transform, 0f, 0f, 1f, 1f);
        var handle = CreateRect("Handle", slidingArea.transform, 0f, 0f, 1f, 1f).AddComponent<Image>();
        handle.color = TrattoriaUI.Gold;
        var scrollbar = barGo.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle.rectTransform;
        scrollbar.targetGraphic = handle;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

        var scrollRect = scroll.AddComponent<ScrollRect>();
        scrollRect.viewport = viewportRT;
        scrollRect.content = contentRT;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 38f;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return scrollRect;
    }

    private static void ScrollToTop(ScrollRect scroll)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private static GameObject CreatePanel(string name, Transform parent, Color color, float x0, float y0, float x1, float y1)
    {
        var panel = CreateRect(name, parent, x0, y0, x1, y1);
        var image = panel.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return panel;
    }

    private static Button CreateButton(string name, Transform parent, string text, float size, Color fill,
        float x0, float y0, float x1, float y1, Action action, out TMP_Text label)
    {
        var buttonGo = CreateRect(name, parent, x0, y0, x1, y1);
        var image = buttonGo.AddComponent<Image>();
        var button = buttonGo.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        SetButtonColors(button, fill);
        label = CreateText("Label", buttonGo.transform, text, size, fill == TrattoriaUI.Gold ? TrattoriaUI.Ink : TrattoriaUI.Cream,
            TextAlignmentOptions.Center,
            0.06f, 0.05f, 0.94f, 0.95f, true);
        return button;
    }

    private static void SetTab(Button button, TMP_Text label, string text, bool active, Color accent)
    {
        SetButtonColors(button, active ? TrattoriaUI.Raised : TrattoriaUI.Panel);
        label.text = text;
        label.color = active ? accent : TrattoriaUI.Muted;
    }

    private static void SetButtonColors(Button button, Color fill)
    {
        float hoverAmount = 0.14f;
        var colors = button.colors;
        colors.normalColor = fill;
        colors.highlightedColor = Color.Lerp(fill, Color.white, hoverAmount);
        colors.selectedColor = Color.Lerp(fill, TrattoriaUI.Gold, 0.3f);
        colors.pressedColor = Color.Lerp(fill, Color.black, 0.22f);
        colors.disabledColor = TrattoriaUI.Panel;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    private static TMP_Text CreateText(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions alignment, float x0, float y0, float x1, float y1, bool bold = false)
    {
        var tmp = CreateRect(name, parent, x0, y0, x1, y1).AddComponent<TextMeshProUGUI>();
        tmp.font = TrattoriaUI.Font;
        tmp.text = text;
        tmp.color = color;
        tmp.fontSize = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = size * 0.75f;
        tmp.fontSizeMax = size;
        tmp.alignment = alignment;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        return tmp;
    }

    private static GameObject CreateRect(string name, Transform parent, float x0, float y0, float x1, float y1)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    private static void EnsureEventSystem()
    {
        var eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
        else if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            var old = eventSystem.GetComponent<StandaloneInputModule>();
            if (old != null)
            {
                old.enabled = false;
                Destroy(old);
            }
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private static void CreateRule(Transform parent, float x0, float y0, float x1, float y1, Color color)
    {
        var line = CreateRect("Rule", parent, x0, y0, x1, y1).AddComponent<Image>();
        line.color = color;
        line.raycastTarget = false;
    }
}
