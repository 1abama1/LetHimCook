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
    private GameObject _overview, _accounts;
    private Button _details;
    private TMP_Text _detailsLabel;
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
        ShowAccounts(false);

        int remaining = Mathf.Max(0, totalDays - day);
        int net = totals.Net;
        float funding = debt > 0 ? Mathf.Clamp01((float)cash / debt) : 1f;
        _day.text = $"DAY {day:00}   /   CLOSE OF SHIFT";
        _daysLeft.text = remaining == 0 ? "FINAL SHIFT" : $"{remaining} {(remaining == 1 ? "DAY" : "DAYS")} LEFT";
        _receipts.text = Money(totals.Receipts);
        _expenses.text = Money(totals.Expenses);
        _sales.text = $"Food {Money(totals.FoodSales)}     Other income {Money(totals.Receipts - totals.FoodSales)}";
        _supplies.text = $"Supplies {Money(totals.Purchases)}     Family {Money(totals.Household)}     Running costs {Money(totals.Operations)}";
        _charges.text = $"Fines {Money(totals.Fines)}     Bribes {Money(totals.Bribes)}";
        _condition.text = $"Lost orders {lost}     Hygiene {hygiene}/100     Dread {paranoia:F0}/100";
        _net.text = $"{(net < 0 ? "−" : net > 0 ? "+" : "")}{Money(System.Math.Abs((long)net))}";
        _net.color = net < 0 ? TrattoriaUI.Tomato : TrattoriaUI.Sage;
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
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (_accounts.activeSelf && ((pad != null && pad.buttonEast.wasPressedThisFrame)
                || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)))
            {
                ShowAccounts(false);
                EventSystem.current?.SetSelectedGameObject(_continue.gameObject);
            }
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                EventSystem.current.SetSelectedGameObject(_continue.gameObject);
            if (keyboard != null && EventSystem.current?.currentSelectedGameObject != _details.gameObject
                && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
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
        _font = font != null ? font : TrattoriaUI.Font;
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
        var panel = Block(scrim.transform, "Ledger", TrattoriaUI.Panel, 0, 0, 996, 886).transform;
        Block(panel, "Binding", TrattoriaUI.Gold, 0, 441, 996, 4);
        _day = Label(panel, "Day", 39, TrattoriaUI.Cream, -116, 359, 652, 66, TextAlignmentOptions.MidlineLeft);
        _daysLeft = Label(panel, "Days remaining", 24, TrattoriaUI.Gold, 322, 359, 240, 46, TextAlignmentOptions.MidlineRight);
        Block(panel, "Header rule", TrattoriaUI.Rule, 0, 301, 884, 2);

        var overview = Page(panel, "Shift totals");
        _overview = overview.gameObject;
        _net = LedgerRow(overview, "NET RESULT", 225, 48);
        _orders = LedgerRow(overview, "ORDERS SERVED", 146);
        _cash = LedgerRow(overview, "Cash available", 82);
        _debt = LedgerRow(overview, "Outstanding debt", 18);
        Block(overview, "Totals rule", TrattoriaUI.Rule, 0, -38, 884, 2);
        _shortfall = LedgerRow(overview, "Funding shortfall", -100, 35);
        var track = Block(overview, "Funding track", TrattoriaUI.Ink, 0, -160, 884, 12);
        _fundingFill = Block(track.transform, "Funding fill", TrattoriaUI.Gold, 0, 0, 0, 0).rectTransform;
        Stretch(_fundingFill);
        _funding = Label(overview, "Funding status", 26, TrattoriaUI.Gold, 0, -216, 884, 46, TextAlignmentOptions.MidlineLeft);

        var accounts = Page(panel, "Shift accounts");
        _accounts = accounts.gameObject;
        _receipts = LedgerRow(accounts, "RECEIPTS", 247);
        _sales = Detail(accounts, "Sales breakdown", 193);
        _expenses = LedgerRow(accounts, "EXPENSES", 106);
        _supplies = Detail(accounts, "Expenses breakdown", 52);
        _charges = Detail(accounts, "Inspection expenses", 6);
        Block(accounts, "Service rule", TrattoriaUI.Rule, 0, -55, 884, 2);
        _condition = Detail(accounts, "Kitchen condition", -124);
        _quality = Detail(accounts, "Service quality", -184);

        Block(panel, "Footer rule", TrattoriaUI.Rule, 0, -275, 884, 2);
        _details = Action(panel, "Summary Details", -266, 352, false, out _detailsLabel);
        _details.onClick.AddListener(() => ShowAccounts(!_accounts.activeSelf));
        _continue = Action(panel, "Summary Continue", 192, 500, true, out _buttonText);
        _continue.onClick.AddListener(Confirm);
        root.SetActive(false);
    }

    void ShowAccounts(bool details)
    {
        _overview.SetActive(!details);
        _accounts.SetActive(details);
        _detailsLabel.text = details ? "Back to totals" : "View ledger";
    }

    static RectTransform Page(Transform parent, string name)
    {
        var page = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        page.SetParent(parent, false);
        Stretch(page);
        return page;
    }

    Button Action(Transform parent, string name, float x, float width, bool primary, out TMP_Text label)
    {
        var image = Block(parent, name, Color.white, x, -354, width, 76);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = TrattoriaUI.ButtonColors(primary);
        label = Label(image.transform, primary ? "Continue label" : "Details label", 28,
            primary ? TrattoriaUI.Ink : TrattoriaUI.Cream, 0, 0, width - 30, 60, TextAlignmentOptions.Center);
        return button;
    }

    private TMP_Text Detail(Transform parent, string title, float y) =>
        Label(parent, title, 25, TrattoriaUI.Muted, 0, y, 884, 42, TextAlignmentOptions.MidlineLeft);

    private TMP_Text LedgerRow(Transform parent, string title, float y, int size = 31)
    {
        Label(parent, title, 27, TrattoriaUI.Muted, -165, y, 554, 46, TextAlignmentOptions.MidlineLeft);
        return Label(parent, title + " value", size, TrattoriaUI.Cream, 274, y, 336, 64, TextAlignmentOptions.MidlineRight);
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
