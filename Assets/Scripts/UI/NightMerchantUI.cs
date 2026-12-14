using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class NightMerchantUI : MonoBehaviour
{
    private static readonly Color Paper = new Color32(224, 213, 184, 255);
    private static readonly Color Muted = new Color32(172, 160, 135, 255);
    private static readonly Color Warning = new Color32(231, 153, 119, 255);
    private static readonly Color Panel = new Color32(34, 31, 26, 255);
    private static readonly Color Row = new Color32(47, 42, 34, 255);

    private HomelessNPC _merchant;
    private GameObject _canvas;
    private RectTransform _rows;
    private ScrollRect _scroll;
    private GameObject _lastSelection;
    private TMP_Text _cash;
    private TMP_Text _status;
    private Button _exit;
    private bool _selling;
    private int _openedFrame;

    public void Open(HomelessNPC merchant)
    {
        _merchant = merchant;
        if (_canvas == null) Build();
        _openedFrame = Time.frameCount;
        _selling = false;
        _status.text = merchant.Trust >= 75 ? "I've set a few things aside for you."
            : merchant.Trust < 45 ? "Keep your hands where I can see them." : "What are you looking for?";
        _status.color = Muted;
        _canvas.SetActive(true);
        ModalPause.Acquire(this);
        Refresh();
        EventSystem.current?.SetSelectedGameObject(_exit.gameObject);
        AudioManager.Instance?.Play("ui_open");
    }

    void Update()
    {
        if (_canvas != null && _canvas.activeSelf && PlayerController.ActionPressed("Pause")) Close();
    }

    void LateUpdate()
    {
        if (_canvas == null || !_canvas.activeInHierarchy) return;
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == _lastSelection) return;
        _lastSelection = selected;
        if (selected == null || !selected.transform.IsChildOf(_rows)) return;

        var view = _scroll.viewport;
        var content = RectTransformUtility.CalculateRelativeRectTransformBounds(view, _rows);
        float scrollableHeight = content.size.y - view.rect.height;
        if (scrollableHeight <= 0f) return;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view, selected.transform);
        float above = bounds.max.y - view.rect.yMax;
        float below = bounds.min.y - view.rect.yMin;
        float offset = above > 0f ? above : Mathf.Min(0f, below);
        _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + offset / scrollableHeight);
    }

    void OnDisable() => Close();

    public void Close()
    {
        if (_canvas == null || !_canvas.activeSelf) return;
        _canvas.SetActive(false);
        ModalPause.Release(this);
        _merchant?.CloseTrade();
    }

    private void Refresh()
    {
        if (_merchant == null) return;
        var economy = PlayerEconomy.Instance;
        _cash.text = $"Cash ${economy?.Money ?? 0}      Trust {_merchant.Trust}/100";
        for (int i = _rows.childCount - 1; i >= 0; i--)
        {
            var item = _rows.GetChild(i).gameObject;
            item.SetActive(false);
            Destroy(item);
        }

        if (!_selling)
        {
            foreach (var offer in _merchant.Offers)
            {
                var portion = offer.Portion;
                bool battery = offer.Product.battery;
                var name = battery ? "Flashlight battery" : portion.definition.ingredientName;
                string quality = battery ? "Adds charge immediately"
                    : $"Freshness {portion.freshness}% · Contamination {portion.contamination}% · {portion.QualityLabel}";
                AddRow($"{name}   ×{offer.Quantity}\n{quality}",
                    $"Buy ${_merchant.Price(offer)}", !battery && portion.IsUnsafe, offer.Quantity > 0,
                    () =>
                    {
                        bool ok = _merchant.TryBuy(offer, 1, out var feedback);
                        AfterTrade(ok, feedback);
                    });
            }
        }
        else if (economy != null)
        {
            foreach (var stack in economy.inventory)
            {
                int price = _merchant.SalePrice(stack);
                if (price == 0) continue;
                AddRow($"{stack.ingredient.ingredientName}   ×{stack.amount}\nFreshness {stack.Portion.freshness}%",
                    $"Sell ${price}", false, true,
                    () =>
                    {
                        bool ok = _merchant.TrySell(stack, 1, out var feedback);
                        AfterTrade(ok, feedback);
                    });
            }
        }
        if (_rows.GetComponentsInChildren<Button>().Length == 0)
        {
            var empty = MakeRect("Empty", _rows);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 45f;
            Label(empty, _selling ? "He only buys safe, unprocessed food." : "Nothing for sale tonight.", 22, Muted);
        }
    }

    private void AfterTrade(bool success, string feedback)
    {
        _status.color = success ? Paper : Warning;
        _status.text = feedback;
        AudioManager.Instance?.Play(success ? "buy_ingredients" : "error");
        if (success)
        {
            Refresh();
            var buttons = _rows.GetComponentsInChildren<Button>();
            foreach (var button in buttons)
            {
                if (!button.interactable) continue;
                EventSystem.current?.SetSelectedGameObject(button.gameObject);
                return;
            }
            EventSystem.current?.SetSelectedGameObject(_exit.gameObject);
        }
    }

    private void AddRow(string description, string action, bool unsafeFood, bool available, Action clicked)
    {
        var row = MakeRect("Goods", _rows);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
        row.gameObject.AddComponent<Image>().color = Row;
        var text = Place("Description", row, 0.03f, 0.13f, 0.76f, 0.87f);
        Label(text, description, 20, unsafeFood ? Warning : Paper);
        var button = ButtonAt(row, available ? action : "Sold out", 0.77f, 0.20f, 0.98f, 0.80f,
            () => { if (Time.frameCount != _openedFrame) clicked(); });
        button.interactable = available;
    }

    private void Build()
    {
        var root = MakeRect("Alley trade canvas", transform);
        _canvas = root.gameObject;
        var canvas = _canvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 240;
        var scaler = _canvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvas.AddComponent<GraphicRaycaster>();

        Place("Backdrop", root, 0f, 0f, 1f, 1f).gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.58f);
        var card = Place("Counter", root, 0.5f, 0.5f, 0.5f, 0.5f);
        card.sizeDelta = new Vector2(720f, 528f);
        card.gameObject.AddComponent<Image>().color = Panel;
        var edge = card.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color32(99, 83, 61, 255);
        edge.effectDistance = Vector2.one;
        Label(Place("Merchant", card, 0.05f, 0.87f, 0.60f, 0.97f), _merchant.MerchantName, 34, Paper);
        _cash = Label(Place("Cash", card, 0.55f, 0.88f, 0.95f, 0.96f), "", 20, Muted, TextAlignmentOptions.Right);
        ButtonAt(card, "Buy", 0.05f, 0.77f, 0.21f, 0.84f, () => { _selling = false; Refresh(); });
        ButtonAt(card, "Sell", 0.23f, 0.77f, 0.39f, 0.84f, () => { _selling = true; Refresh(); });

        _scroll = Place("Goods list", card, 0.05f, 0.15f, 0.95f, 0.75f).gameObject.AddComponent<ScrollRect>();
        var scroll = _scroll;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Place("Viewport", scroll.transform, 0f, 0f, 1f, 1f);
        viewport.gameObject.AddComponent<Image>().color = Panel;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;
        _rows = Place("Rows", viewport, 0f, 1f, 1f, 1f);
        _rows.pivot = new Vector2(0.5f, 1f);
        var layout = _rows.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childForceExpandHeight = false;
        var fitter = _rows.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = _rows;

        _status = Label(Place("Response", card, 0.05f, 0.04f, 0.71f, 0.13f), "", 21, Muted);
        _exit = ButtonAt(card, "Leave", 0.77f, 0.05f, 0.95f, 0.12f,
            () => { if (Time.frameCount != _openedFrame) Close(); });
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }

    private static RectTransform Place(string name, Transform parent, float left, float bottom, float right, float top)
    {
        var rect = MakeRect(name, parent);
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text Label(RectTransform owner, string value, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = owner.gameObject.AddComponent<TextMeshProUGUI>();
        StoryManager.ApplyFont(label);
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static Button ButtonAt(Transform parent, string caption, float left, float bottom, float right, float top, Action click)
    {
        var rect = Place(caption, parent, left, bottom, right, top);
        var graphic = rect.gameObject.AddComponent<Image>();
        graphic.color = new Color32(91, 73, 48, 255);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.onClick.AddListener(() => click());
        Label(Place("Label", rect, 0f, 0f, 1f, 1f), caption, 20, Paper, TextAlignmentOptions.Center);
        return button;
    }
}
