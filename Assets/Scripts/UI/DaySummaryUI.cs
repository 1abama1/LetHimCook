using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public struct ShiftLedger
{
    public int Receipts, Expenses, Purchases, Fines, Bribes, Household, Operations, FoodSales;
    public int Net => Receipts - Expenses;

    public static ShiftLedger Calculate(System.Collections.Generic.IReadOnlyList<EconomyTransaction> entries, int day)
    {
        var totals = new ShiftLedger();
        if (entries == null) return totals;
        foreach (var entry in entries)
        {
            if (day != 0 && entry.Day != day) continue;
            if (entry.Amount > 0) totals.Receipts += entry.Amount;
            else totals.Expenses -= entry.Amount;
            switch (entry.Type)
            {
                case TransactionType.FoodSale: totals.FoodSales += entry.Amount; break;
                case TransactionType.Purchase: totals.Purchases -= entry.Amount; break;
                case TransactionType.Fine: totals.Fines -= entry.Amount; break;
                case TransactionType.Bribe: totals.Bribes -= entry.Amount; break;
                case TransactionType.Household: totals.Household -= entry.Amount; break;
                case TransactionType.OperatingExpense: totals.Operations -= entry.Amount; break;
            }
        }
        return totals;
    }
}

public sealed class DaySummaryUI : MonoBehaviour
{
    private static readonly Color Paper = new(0.14f, 0.13f, 0.105f);
    private static readonly Color Ink = new(0.93f, 0.87f, 0.74f);
    private static readonly Color FadedInk = new(0.72f, 0.67f, 0.57f);
    private static readonly Color Rule = new(0.38f, 0.33f, 0.26f);
    private static readonly Color Brass = new(0.83f, 0.66f, 0.41f);
    private static readonly Color RedInk = new(0.96f, 0.64f, 0.52f);

    private CanvasGroup _view;
    private Button _continue;
    private TMP_Text _buttonText;
    private TMP_Text _day;
    private TMP_Text _daysLeft;
    private TMP_Text _receipts;
    private TMP_Text _expenses;
    private TMP_Text _net;
    private TMP_Text _orders;
    private TMP_Text _cash;
    private TMP_Text _debt;
    private TMP_Text _shortfall;
    private TMP_Text _funding;
    private TMP_Text _quality;
    private TMP_Text _sales;
    private TMP_Text _supplies;
    private TMP_Text _charges;
    private TMP_Text _condition;
    private RectTransform _fundingFill;
    private TMP_FontAsset _font;
    private bool _showing;

    public IEnumerator Show(TMP_FontAsset font, int day, int totalDays, ShiftLedger totals,
        int orders, int lost, int hygiene, float paranoia, int cash, int debt, float reputation, float? satisfaction)
    {
        if (_showing) yield break;
        if (_view == null) Build(font);

        int remaining = Mathf.Max(0, totalDays - day);
        int net = totals.Net;
        float funding = debt > 0 ? Mathf.Clamp01((float)cash / debt) : 1f;
        _day.text = $"DAY {day:00} / {totalDays:00}  CLOSED";
        _daysLeft.text = remaining == 0 ? "FINAL SHIFT" : $"{remaining} {(remaining == 1 ? "DAY" : "DAYS")} LEFT";
        _receipts.text = Money(totals.Receipts);
        _expenses.text = Money(totals.Expenses);
        _sales.text = $"Food {Money(totals.FoodSales)}     Other income {Money(totals.Receipts - totals.FoodSales)}";
        _supplies.text = $"Supplies {Money(totals.Purchases)}     Family {Money(totals.Household)}     Running costs {Money(totals.Operations)}";
        _charges.text = $"Fines {Money(totals.Fines)}     Bribes {Money(totals.Bribes)}";
        _condition.text = $"Lost orders {lost}     Hygiene {hygiene}/100     Dread {paranoia:F0}/100";
        _net.text = $"{(net < 0 ? "−" : net > 0 ? "+" : "")}{Money(System.Math.Abs((long)net))}";
        _net.color = net < 0 ? RedInk : Ink;
        _orders.text = orders.ToString();
        _cash.text = Money(cash);
        _debt.text = Money(debt);
        _shortfall.text = Money(Mathf.Max(0, debt - cash));
        _fundingFill.anchorMax = new Vector2(funding, 1f);
        _funding.text = debt == 0 ? "DEBT CLEARED" : $"{funding:P0} FUNDED" + (remaining > 0 ? $"     /     NEED ${Mathf.CeilToInt(Mathf.Max(0, debt - cash) / (float)remaining)} NET PER DAY" : "");
        _quality.text = $"REPUTATION {reputation:F0}/100      SATISFACTION {(satisfaction.HasValue ? $"{satisfaction:F0}%" : "—")}";
        _buttonText.text = remaining > 0 ? "Continue to night" : "Face Señor P.";

        _showing = true;
        _continue.interactable = true;
        _view.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(_continue.gameObject);
        // A click on the paper can clear EventSystem selection. Keep keyboard confirmation available.
        yield return null;
        while (_showing)
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                Confirm();
            yield return null;
        }
    }

    private static string Money(long amount) => $"${amount:N0}";

    private void Confirm()
    {
        if (!_showing) return;
        AudioManager.Instance?.Play("ui_confirm");
        Close();
    }

    private void Close()
    {
        _showing = false;
        if (_view == null) return;
        _continue.interactable = false;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _continue.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        _view.gameObject.SetActive(false);
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        if (_view != null) Destroy(_view.gameObject);
    }

    private void Build(TMP_FontAsset font)
    {
        _font = font;
        var root = new GameObject("Day Summary", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        if (root.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 998;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        _view = root.GetComponent<CanvasGroup>();

        var scrim = Block(root.transform, "Backdrop", new Color(0.025f, 0.022f, 0.017f, 0.94f), 0, 0, 0, 0);
        Stretch(scrim.rectTransform);
        scrim.raycastTarget = true;
        var border = Block(scrim.transform, "Ledger border", Rule, 0, 0, 1000, 988);
        var panel = Block(border.transform, "Ledger", Paper, 0, 0, 996, 984).transform;
        Block(panel, "Binding", Brass, -496, 0, 4, 984);

        Label(panel, "LET HIM COOK!", 23, Brass, -222, 434, 442, 42, TextAlignmentOptions.MidlineLeft);
        Label(panel, "SHIFT REPORT", 23, FadedInk, 222, 434, 442, 42, TextAlignmentOptions.MidlineRight);
        Block(panel, "Header rule", Rule, 0, 403, 884, 2);
        _day = Label(panel, "Day", 54, Ink, -120, 354, 644, 76, TextAlignmentOptions.MidlineLeft);
        _daysLeft = Label(panel, "Days remaining", 23, Brass, 322, 352, 240, 46, TextAlignmentOptions.MidlineRight);

        _receipts = Metric(panel, "RECEIPTS", -230, 272);
        _expenses = Metric(panel, "EXPENSES", 230, 272);
        _net = Metric(panel, "NET RESULT", -230, 168);
        _orders = Metric(panel, "ORDERS SERVED", 230, 168);
        _sales = Detail(panel, "Sales breakdown", 69);
        _supplies = Detail(panel, "Expenses breakdown", 33);
        _charges = Detail(panel, "Inspection expenses", -3);
        _condition = Detail(panel, "Kitchen condition", -39);
        Block(panel, "Totals rule", Rule, 0, -69, 884, 2);

        _cash = LedgerRow(panel, "Cash available", -107);
        _debt = LedgerRow(panel, "Outstanding debt", -151);
        _shortfall = LedgerRow(panel, "Funding shortfall", -195);
        var track = Block(panel, "Funding track", new Color(0.065f, 0.06f, 0.05f), 0, -247, 884, 15);
        _fundingFill = Block(track.transform, "Funding fill", Brass, 0, 0, 0, 0).rectTransform;
        Stretch(_fundingFill);
        _funding = Label(panel, "Funding status", 21, Brass, 0, -284, 884, 39, TextAlignmentOptions.MidlineLeft);
        _quality = Label(panel, "Service quality", 22, FadedInk, 0, -326, 884, 39, TextAlignmentOptions.MidlineLeft);
        Block(panel, "Footer rule", Rule, 0, -354, 884, 2);

        var buttonImage = Block(panel, "Summary Continue", Color.white, 0, -411, 884, 66);
        buttonImage.raycastTarget = true;
        _continue = buttonImage.gameObject.AddComponent<Button>();
        _continue.targetGraphic = buttonImage;
        _continue.colors = new ColorBlock
        {
            normalColor = new Color(0.84f, 0.68f, 0.45f),
            highlightedColor = new Color(0.96f, 0.81f, 0.55f),
            selectedColor = new Color(0.91f, 0.75f, 0.48f),
            pressedColor = new Color(0.70f, 0.54f, 0.33f),
            disabledColor = FadedInk,
            colorMultiplier = 1f,
            fadeDuration = 0.10f
        };
        _continue.onClick.AddListener(Confirm);
        _buttonText = Label(buttonImage.transform, "Continue label", 32, new Color(0.12f, 0.09f, 0.06f),
            0, 0, 824, 60, TextAlignmentOptions.Center);
        root.SetActive(false);
    }

    private TMP_Text Detail(Transform parent, string title, float y) =>
        Label(parent, title, 24, Ink, 0, y, 884, 34, TextAlignmentOptions.MidlineLeft);

    private TMP_Text Metric(Transform parent, string title, float x, float y)
    {
        Label(parent, title, 23, FadedInk, x, y, 424, 34, TextAlignmentOptions.MidlineLeft);
        return Label(parent, title + " value", 44, Ink, x, y - 41, 424, 58, TextAlignmentOptions.MidlineLeft);
    }

    private TMP_Text LedgerRow(Transform parent, string title, float y)
    {
        Label(parent, title, 28, FadedInk, -165, y, 554, 38, TextAlignmentOptions.MidlineLeft);
        return Label(parent, title + " value", 30, Ink, 274, y, 336, 38, TextAlignmentOptions.MidlineRight);
    }

    private TMP_Text Label(Transform parent, string name, float size, Color color, float x, float y,
        float width, float height, TextAlignmentOptions alignment)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Position(label.rectTransform, parent, x, y, width, height);
        if (_font != null) label.font = _font;
        label.text = name;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(20f, size);
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static Image Block(Transform parent, string name, Color color, float x, float y, float width, float height)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Position(image.rectTransform, parent, x, y, width, height);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Position(RectTransform rect, Transform parent, float x, float y, float width, float height)
    {
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
