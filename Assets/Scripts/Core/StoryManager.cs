using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StoryManager : MonoBehaviour
{
    public static StoryManager Instance { get; private set; }
    public TMP_FontAsset globalFont;
    public int totalDebt => CampaignConfig.Active.TotalDebt;
    public int totalDays => CampaignConfig.Active.TotalDays;
    public int CurrentDay => GameManager.Instance?.Day ?? 1;
    public bool IsShowingSummary => GameManager.Instance?.State == CampaignState.DaySummary;
    public bool IsGameEnded => GameManager.Instance?.State == CampaignState.Ending;

    private Canvas _canvas;
    private Canvas _hudCanvas;
    private TMP_Text _title;
    private TMP_Text _body;
    private TMP_Text _debtHud;
    private TMP_Text _orderHud;
    private TMP_Text _contextHud;
    private TMP_Text _statusHud;
    private TMP_Text _orderCaption;
    private RectTransform _patienceFill;
    private Image _patienceColor;
    private TMP_Text _ledger;
    private int _lastMinute = -1;
    private int _lastPhaseMinute = -1;
    private int _displayedDay;
    private CampaignState _displayedPhase;
    private float _nextLedgerUpdate;
    private static readonly string[] ChopHints =
    {
        "Place it on a cutting board, then hold Space to chop.",
        "Place it on a cutting board, then hold West to chop."
    };

    static int ClockMinute(GameManager game)
    {
        var config = CampaignConfig.Active;
        float now = game.phaseTimer;
        if (game.State == CampaignState.NightScavenging)
            return (1380 + Mathf.FloorToInt(240 * (1 - now / config.NightDuration))) % 1440;
        if (game.State == CampaignState.MorningPreparation)
            return 480 + Mathf.FloorToInt(210 * (1 - now / config.PreparationDuration));
        float service = 1 - now / config.DayDuration;
        int closing = game.Day == config.TotalDays ? 1200 : 1320;
        return service < 0.5f ? 690 + Mathf.FloorToInt(420 * service)
            : 1080 + Mathf.FloorToInt((closing - 1080) * (service - 0.5f) * 2);
    }

    void UpdateLedger(GameManager game)
    {
        if (Time.time < _nextLedgerUpdate) return;
        _nextLedgerUpdate = Time.time + 0.25f;
        int minute = ClockMinute(game);
        if (minute != _lastMinute && minute % 180 == 0 && _lastMinute >= 0) AudioManager.Instance?.Play("till");
        _lastMinute = minute;
        if (_displayedDay != game.Day || _displayedPhase != game.State)
        {
            _displayedDay = game.Day;
            _displayedPhase = game.State;
            string phase = game.State switch
            {
                CampaignState.NightScavenging => "ALLEY",
                CampaignState.MorningPreparation => "PREP",
                _ => "SERVICE"
            };
            _ledger.text = $"DAY {game.Day}/{totalDays}  {phase}";
            _lastPhaseMinute = -1;
        }
        if (_lastPhaseMinute != minute)
        {
            _lastPhaseMinute = minute;
            _clock.text = $"{minute / 60:00}:{minute % 60:00}";
        }

        var inspector = InspectorAI.Current;
        string status = inspector != null && inspector.Present
            ? $"CORBO   {inspector.SecondsLeft}s   /   SUSPICION {inspector.SuspicionPercent:P0}"
            : game.Freezer != null && game.Freezer.Inside ? $"CELLAR   /   {BatchesRemaining} SEALED"
            : game.State == CampaignState.NightScavenging && game.Heat > 0
                ? $"HEAT {Mathf.CeilToInt(game.Heat)}   /   WANTED {game.WantedLevel}/5"
            : Hygiene < 65 && game.State != CampaignState.NightScavenging ? $"HYGIENE   {Hygiene}%"
            : Paranoia >= 60f ? $"DREAD   {Paranoia:F0}%"
            : "";
        SetHudText(_statusHud, status);
    }
    private PlayerController _player;
    private ClientSpawner _clients;
    private ClientNPC _lastCustomer;
    private TMP_Text _clock;
    private Image _stamina;
    private DaySummaryUI _daySummary;
    private int _serviceDay;
    private int _dailyOrders;
    private int _lostOrders;
    private bool _needsPlate = true;
    private int _dailySatisfaction;
    private bool _moved;
    private bool _looted;
    private bool _checkedInventory;
    private bool _purchased;
    private bool _prepared;
    private Button _continue;
    private Button _alternate;
    private bool _confirmed;
    private bool _pay;
    private bool _tutorialSkipped;
    private readonly HashSet<string> _flags = new();

    public int CustomersServed { get; private set; }
    public int SatisfactionTotal { get; private set; }
    public float Paranoia { get; private set; }
    public bool AlleyIncidentOccurred => HasFlag("alley_death");
    public bool StoryBatchAvailable => HasFlag("grinder_choice") && BatchesRemaining > 0;
    public bool TutorialActive => CurrentDay == 1 && !_tutorialSkipped;
    public bool HasTakenPlate { get; private set; }
    public bool HasFlag(string flag) => _flags.Contains(flag);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public IEnumerable<string> DebugFlags => _flags;
#endif

    public UnityEngine.Events.UnityEvent onStoryFinished = new();
    public UnityEngine.Events.UnityEvent onGameWin = new();
    public UnityEngine.Events.UnityEvent onGameOver = new();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _daySummary = GetComponent<DaySummaryUI>();
        if (_daySummary == null) _daySummary = gameObject.AddComponent<DaySummaryUI>();
        BuildUI();
    }

    void Start()
    {
        Paranoia = CampaignConfig.Active.StartingParanoia;
        _player = FindFirstObjectByType<PlayerController>();
        _clients = FindFirstObjectByType<ClientSpawner>();
        if (RecipeBookUI.Instance == null) new GameObject("RecipeBookSystem").AddComponent<RecipeBookUI>();
        gameObject.AddComponent<ParanoiaPresentation>();
        if (PlayerEconomy.Instance != null) PlayerEconomy.Instance.onMoneyChanged.AddListener(RefreshDebt);
        RefreshDebt(PlayerEconomy.Instance?.Money ?? 0);
    }

    public void RecordScavenging() => _looted = true;
    public void RecordInventoryOpened() => _checkedInventory = true;
    public void RecordPurchase() => _purchased = true;
    public void RecordPreparation() => _prepared = true;
    public void RecordPlateTaken()
    {
        HasTakenPlate = true;
        _needsPlate = false;
        DayManager.Instance?.ClearPlatePointer();
    }

    void LateUpdate()
    {
        if (_player == null || GameManager.Instance == null) return;
        var game = GameManager.Instance;
        bool visible = game.IsWorldAvailable && !ModalPause.IsPaused;
        if (_hudCanvas.enabled != visible) _hudCanvas.enabled = visible;
        if (!visible) return;

        UpdateLedger(game);
        var customer = _clients?.WindowCustomer;
        if (!ReferenceEquals(customer, _lastCustomer))
        {
            _lastCustomer = customer;
            _orderHud.transform.parent.gameObject.SetActive(customer != null);
            if (customer != null) _orderHud.text = customer.WantedRecipe != null ? customer.WantedRecipe.recipeName : "";
        }

        if (customer != null)
        {
            float patience = customer.PatiencePercent;
            _patienceFill.anchorMax = new Vector2(patience, 1f);
            _patienceColor.color = patience < 0.22f ? TrattoriaUI.Tomato : TrattoriaUI.Gold;
            _orderCaption.color = _patienceColor.color;
            _orderCaption.text = patience < 0.22f ? "ABOUT TO LEAVE" : "AT THE WINDOW";
        }

        float stamina = _player.Stamina;
        _stamina.transform.parent.gameObject.SetActive(stamina < 0.985f);
        _stamina.rectTransform.anchorMax = new Vector2(stamina, 1f);
        _stamina.color = stamina < 0.25f ? TrattoriaUI.Tomato : TrattoriaUI.Muted;

        if (_player.IsMoving) _moved = true;
        string prompt = _player.CurrentPrompt;
        if (string.IsNullOrEmpty(prompt) && TutorialActive) prompt = TutorialHint(game, customer);
        if (string.IsNullOrEmpty(prompt) && _player.HeldIngredient != null)
            prompt = FoodPresentation.FormatHeldLabel(_player.HeldPortion);
        if (string.IsNullOrEmpty(prompt) && _player.HeldPlate != null)
        {
            int portions = _player.HeldPlate.Contents.Count;
            prompt = portions > 0 ? $"Plate  /  {portions} items" : "Clean plate";
        }
        SetHudText(_contextHud, prompt);
    }

    private string TutorialHint(GameManager game, ClientNPC customer)
    {
        bool pad = _player.UsesGamepad;
        string use = pad ? "South" : "E";
        if (game.State == CampaignState.NightScavenging)
        {
            if (!_moved) return pad ? "Left stick   Move" : "WASD   Move";
            if (!_looted) return $"Find a dumpster   /   {use} to search";
            return "Keep out of sight until dawn";
        }

        if (_player.HeldPlate != null)
        {
            if (customer?.WantedRecipe?.requiredIngredientNames != null
                && _player.HeldPlate.Contents.Count == customer.WantedRecipe.requiredIngredientNames.Length)
                return "Check the recipe, then serve at the window";
            return "Set the plate on a counter";
        }

        var ingredient = _player.HeldIngredient;
        if (ingredient != null)
        {
            if (ingredient.requiredProcess == IngredientData.ProcessType.None
                || ingredient.requiredProcess == _player.HeldPortion.processed)
                return "Add the ingredient to the plate";
            if (ingredient.requiredProcess == IngredientData.ProcessType.Chop)
                return ChopHints[pad ? 1 : 0];
            return "Cook it on the matching stove";
        }

        if (_needsPlate) return "Take a clean plate from the stack";
        if (_prepared) return "Finish the recipe, then pick up the plate";
        if (_purchased || _checkedInventory) return "Collect ingredients from the cupboard";
        return pad ? "View  Inventory     D-Pad Up  Recipes     D-Pad Down  Market" : "R   Recipes     B   Market";
    }

    private static void SetHudText(TMP_Text label, string message)
    {
        if (label.text != message) label.text = message;
        bool visible = !string.IsNullOrEmpty(message);
        if (label.transform.parent.gameObject.activeSelf != visible)
            label.transform.parent.gameObject.SetActive(visible);
    }

    void OnDestroy()
    {
        if (PlayerEconomy.Instance != null) PlayerEconomy.Instance.onMoneyChanged.RemoveListener(RefreshDebt);
        if (_canvas != null) Destroy(_canvas.gameObject);
        if (_hudCanvas != null) Destroy(_hudCanvas.gameObject);
        if (Instance == this) Instance = null;
    }

    private void BeginServiceDay()
    {
        if (_serviceDay == CurrentDay) return;
        _serviceDay = CurrentDay;
        _dailyOrders = _dailySatisfaction = _lostOrders = 0;
    }

    public void RecordLostOrder()
    {
        BeginServiceDay();
        _lostOrders++;
    }

    public void RecordService(int satisfaction, bool sick, bool unsafeFood)
    {
        BeginServiceDay();
        _needsPlate = true;
        _prepared = false;
        CustomersServed++;
        SatisfactionTotal += satisfaction;
        _dailyOrders++;
        _dailySatisfaction += satisfaction;
        if (sick)
        {
            SicknessCount++;
            SoilKitchen(15);
            _flags.Add("customer_sick");
        }
        else if (!unsafeFood) SoilKitchen(-3);
        AddParanoia(sick ? 12f : unsafeFood ? 5f : 0f);
    }

    public void AddParanoia(float amount) => Paranoia = Mathf.Clamp(Paranoia + amount, 0f, 100f);

    public int BatchesRemaining { get; private set; }
    public int SicknessCount { get; private set; }
    public int Hygiene { get; private set; } = 100;
    internal void CaptureNight(CampaignSave save)
    {
        save.flags = new List<string>(_flags).ToArray();
        save.served = CustomersServed;
        save.satisfaction = SatisfactionTotal;
        save.sick = SicknessCount;
        save.paranoia = Paranoia;
        save.batches = BatchesRemaining;
        save.hygiene = Hygiene;
    }

    internal void RestoreNight(CampaignSave save)
    {
        _flags.Clear();
        _flags.UnionWith(save.flags);
        CustomersServed = save.served;
        SatisfactionTotal = save.satisfaction;
        SicknessCount = save.sick;
        Paranoia = save.paranoia;
        BatchesRemaining = save.batches;
        Hygiene = save.hygiene;
    }

    public void SoilKitchen(int amount)
    {
        Hygiene = Mathf.Clamp(Hygiene - amount, 0, 100);
        if (amount > 0) KitchenWaste.OnKitchenSoiled(Hygiene, amount);
    }

    public void RestoreHygiene(int amount)
    {
        if (amount <= 0) return;
        Hygiene = Mathf.Clamp(Hygiene + amount, 0, 100);
    }
    public void RecordReserveSale()
    {
        _flags.Add("reserve_served");
        AddParanoia(6);
        SoilKitchen(7);
    }

    internal bool FinishGrinding()
    {
        var game = GameManager.Instance;
        var config = CampaignConfig.Active;
        if (!StoryBatchAvailable || game.State != CampaignState.MorningPreparation || !game.IsWorldAvailable
            || ModalPause.IsPaused || config.StoryIngredient == null || PlayerEconomy.Instance == null) return false;
        BatchesRemaining--;
        if (!PlayerEconomy.Instance.TryStore(new IngredientPortion(config.StoryIngredient, IngredientSource.Story)))
        {
            BatchesRemaining++;
            return false;
        }
        _flags.Add("batch_processed");
        AddParanoia(15f);
        SoilKitchen(16);
        game.phaseTimer = Mathf.Max(0, game.phaseTimer - config.PreparationDuration * config.PrepPenalty);
        return true;
    }

    public IEnumerator ShowBriefing(int day)
    {
        RefreshDebt(PlayerEconomy.Instance?.Money ?? 0);
        var story = CampaignConfig.Active.Narrative?.FindEvent(day);
        if (story == null || string.IsNullOrWhiteSpace(story.eventId) || !_flags.Add(story.eventId)) yield break;
        AddParanoia(story.paranoia);
        string body = HasFlag(story.alternateOnFlag) && !string.IsNullOrWhiteSpace(story.alternateBody)
            ? story.alternateBody : story.body;
        body = body.Replace("{debt}", totalDebt.ToString("N0", CultureInfo.InvariantCulture));
        if (day == 3 || day == 6)
        {
            int paid = PlayerEconomy.Instance.PayHousehold(day);
            body += $"\n\nGroceries  -${paid} of ${CampaignConfig.Active.GroceryAllowance}";
            if (paid < CampaignConfig.Active.GroceryAllowance)
            {
                body += "   /   Felicia puts the rest on credit.";
                AddParanoia(5f);
            }
        }
        if (day == 6)
        {
            bool clean = Hygiene >= 70;
            _flags.Add(clean ? "family_clean" : "family_concerned");
            body += clean ? "\nFelicia tastes the sauce. \u201cLike Sundays again.\u201d"
                : "\nBeatrice wrinkles her nose. \u201cIt smells like pennies.\u201d Felicia puts the spoon down.";
            if (!clean) AddParanoia(6);
        }
        if (day > 1 && PlayerEconomy.Instance.Money < (day - 1) * totalDebt / totalDays) AddParanoia(2);
        if (day > 1) SoilKitchen(-8);

        if (CutsceneManager.Instance != null)
        {
            string cutsceneId = day switch
            {
                1 => "opening_ultimatum",
                2 => "day2_pressure",
                4 => "night3_vincenzo",
                // Keep the full encounter between shifts. In-world sightings leave control with the player.
                5 or 7 when ParanoiaPresentation.CanManifest(Paranoia, PlayerPrefs.GetFloat("HorrorIntensity", 1f))
                    => "lorenzo_manifestation",
                6 => "family_visit",
                _ => null
            };
            if (!string.IsNullOrEmpty(cutsceneId))
                yield return CutsceneManager.Instance.Play(cutsceneId);
        }

        string tutorial = day == 1
            ? "\n\nWASD move / Shift sprint / Ctrl crouch / E interact / F hide / G light / Tab bag / R recipes / B market / Esc pause\nGamepad: L-Stick move / RB sprint / B crouch / A interact / X chop & clean / Y light / L3 hide / View bag / D-Up recipes / D-Down market / Start pause"
            : "";
        yield return ShowNotice(story.title, body + tutorial, "Continue",
            day == 1 ? "Skip tutorial" : null, () => _tutorialSkipped = true);
        if (day == 1) onStoryFinished.Invoke();
    }

    public IEnumerator ShowMorningBriefing(int day)
    {
        var story = CampaignConfig.Active.Narrative?.FindEvent(day);
        if (story == null || string.IsNullOrWhiteSpace(story.morningEventId)
            || HasFlag(story.morningEventId) || !HasFlag(story.eventId)) yield break;

        if (day == 4 && CutsceneManager.Instance != null)
            yield return CutsceneManager.Instance.Play("day4_coldroom");

        yield return ShowNotice(story.morningTitle, story.morningBody);
        _flags.Add(story.morningEventId);
        if (story.morningEventId == "grinder_choice") BatchesRemaining = 4;
    }

    public IEnumerator ShowDaySummary()
    {
        var economy = PlayerEconomy.Instance;
        BeginServiceDay();
        var totals = ShiftLedger.Calculate(economy?.Transactions, CurrentDay);
        int orders = _dailyOrders;
        float? satisfaction = orders == 0 ? null : _dailySatisfaction / (float)orders;
        yield return _daySummary.Show(globalFont, CurrentDay, totalDays, totals, orders, _lostOrders, Hygiene, Paranoia,
            economy?.Money ?? 0, economy?.DebtSettled == true ? 0 : totalDebt,
            RestaurantReputation.Instance?.reputation ?? 0f, satisfaction);
    }

    public IEnumerator ShowDebtSettlement()
    {
        if (CutsceneManager.Instance != null)
            yield return CutsceneManager.Instance.Play("day7_settlement");
        int cash = PlayerEconomy.Instance?.Money ?? 0;
        _pay = false;
        bool canPay = cash >= totalDebt;
        string demand = CampaignConfig.Active.Narrative?.settlement ?? "Señor P. has returned.";
        yield return ShowNotice("THE DEADLINE",
            $"{demand}\n\nCash ${cash:N0}    Debt ${totalDebt:N0}",
            canPay ? $"Pay ${totalDebt:N0}" : "Face Señor P.", canPay ? "Refuse" : null);
        if (_pay) PlayerEconomy.Instance?.SettleDebt();
    }

    public void ShowEnding() => StartCoroutine(ShowEndingRoutine());

    public IEnumerator ShowEndingRoutine()
    {
        var economy = PlayerEconomy.Instance;
        var campaign = ShiftLedger.Calculate(economy?.Transactions, 0);
        bool paid = economy?.DebtSettled == true;
        if (CutsceneManager.Instance != null)
            yield return CutsceneManager.Instance.Play(paid ? "ending_paid" : "ending_unpaid");
        float reputation = RestaurantReputation.Instance != null ? RestaurantReputation.Instance.reputation : 0f;
        string satisfaction = CustomersServed == 0 ? "—" : $"{SatisfactionTotal / (float)CustomersServed:F0}%";
        string accounts = $"Cash remaining  ${economy?.Money ?? 0:N0}\n" +
            $"Revenue  ${campaign.Receipts:N0}\nExpenses  ${campaign.Expenses:N0}";
        string service = $"Customers served  {CustomersServed}\nSatisfaction  {satisfaction}\n" +
            $"Reputation  {reputation:F0}/100\nParanoia  {Paranoia:F0}/100";
        var ending = EndingScreen.Instance;
        if (ending == null) ending = gameObject.AddComponent<EndingScreen>();
        ending.ShowOutcome(paid, accounts, service);
        if (paid) onGameWin.Invoke();
        else onGameOver.Invoke();
    }

    public IEnumerator ShowNotice(string title, string body, string primary = "Continue",
        string alternate = null, System.Action onAlternate = null)
    {
        _confirmed = false;
        _title.text = title;
        _body.text = body;
        _body.maxVisibleCharacters = 0;
        _continue.GetComponentInChildren<TMP_Text>().text = primary;
        _alternate.gameObject.SetActive(alternate != null);
        ((RectTransform)_continue.transform).anchoredPosition = new Vector2(alternate == null ? 0f : -135f, -185f);
        if (alternate != null) _alternate.GetComponentInChildren<TMP_Text>().text = alternate;
        _continue.onClick.RemoveAllListeners();
        _alternate.onClick.RemoveAllListeners();
        _continue.onClick.AddListener(() => { _pay = true; _confirmed = true; });
        _alternate.onClick.AddListener(() => { onAlternate?.Invoke(); _confirmed = true; });
        AudioManager.Instance?.Play("ui_open");
        _canvas.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(_continue.gameObject);
        float elapsed = 0;
        int clicks = 0;
        while (!_confirmed)
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                EventSystem.current.SetSelectedGameObject(_continue.gameObject);
            elapsed += Time.unscaledDeltaTime;
            _body.maxVisibleCharacters = Mathf.CeilToInt(elapsed * 95);
            if (clicks < 6 && elapsed > clicks * 0.14f && _body.maxVisibleCharacters < body.Length)
            {
                clicks++;
                AudioManager.Instance?.Play("ingredient_pickup");
            }
            yield return null;
        }
        AudioManager.Instance?.Play("ui_confirm");
        _canvas.gameObject.SetActive(false);
    }

    public void RefreshCash() => RefreshDebt(PlayerEconomy.Instance?.Money ?? 0);

    private void RefreshDebt(int cash)
    {
        _debtHud.text = $"CASH  ${cash:N0} / ${totalDebt:N0}";
    }

    private void BuildUI()
    {
        _hudCanvas = MakeCanvas("Debt HUD", 20, false);
        var session = HudPanel("Service clock", new Vector2(0, 1), new Vector2(280, 104), new Vector2(28, -28));
        _ledger = HudText(session, "Day and phase", 18, 18, 9, 244, 22, TrattoriaUI.Muted);
        _clock = HudText(session, "Clock", 38, 18, 30, 196, 43, TrattoriaUI.Cream);
        _debtHud = HudText(session, "Cash and debt", 19, 18, 74, 244, 22, TrattoriaUI.Gold);
        var status = HudPanel("Warning", new Vector2(0, 1), new Vector2(416, 38), new Vector2(28, -142));
        _statusHud = HudText(status, "Status", 20, 14, 4, 388, 30, TrattoriaUI.Tomato);
        status.gameObject.SetActive(false);

        var order = HudPanel("Window order", Vector2.one, new Vector2(328, 96), new Vector2(-28, -28));
        _orderCaption = HudText(order, "Order status", 17, 18, 10, 292, 26, TrattoriaUI.Gold);
        _orderHud = HudText(order, "Dish", 32, 18, 33, 292, 41, TrattoriaUI.Cream);
        var rail = HudRule(order, "Patience", TrattoriaUI.Rule, 18, 79, 292, 4);
        _patienceColor = HudFill(rail, TrattoriaUI.Gold);
        _patienceFill = _patienceColor.rectTransform;
        order.gameObject.SetActive(false);

        var context = HudPanel("Action", new Vector2(0.5f, 0), new Vector2(740, 54), new Vector2(0, 30));
        _contextHud = HudText(context, "Prompt", 25, 18, 5, 704, 44, TrattoriaUI.Cream);
        _contextHud.alignment = TextAlignmentOptions.Center;
        context.gameObject.SetActive(false);

        var stamina = HudPanel("Stamina", Vector2.zero, new Vector2(162, 8), new Vector2(28, 30));
        _stamina = HudFill(stamina, TrattoriaUI.Muted);
        stamina.gameObject.SetActive(false);

        _canvas = MakeCanvas("Campaign panels", 997, true);
        var background = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(_canvas.transform, false);
        var scrim = (RectTransform)background.transform;
        scrim.anchorMax = Vector2.one;
        scrim.anchorMin = Vector2.zero;
        scrim.offsetMin = scrim.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(TrattoriaUI.Ink.r, TrattoriaUI.Ink.g, TrattoriaUI.Ink.b, 0.88f);

        _title = AddLabel(scrim, "Title", 60f);
        _title.color = TrattoriaUI.Gold;
        SetRect(_title.rectTransform, Vector2.one * 0.5f, new Vector2(1250f, 110f), new Vector2(0f, 210f));
        _body = AddLabel(scrim, "Body", 31f);
        _body.color = TrattoriaUI.Cream;
        _body.enableAutoSizing = true;
        _body.fontSizeMin = 24f;
        _body.fontSizeMax = 31f;
        SetRect(_body.rectTransform, Vector2.one * 0.5f, new Vector2(1120f, 310f), new Vector2(0f, 20f));
        _continue = AddButton(scrim, "Continue", -135f);
        _alternate = AddButton(scrim, "Alternate", 135f);
        _canvas.gameObject.SetActive(false);
    }

    private RectTransform HudPanel(string name, Vector2 anchor, Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_hudCanvas.transform, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = TrattoriaUI.Panel;
        image.rectTransform.pivot = anchor;
        SetRect(image.rectTransform, anchor, size, position);
        return image.rectTransform;
    }

    private static TMP_Text HudText(Transform parent, string name, float fontSize, float left, float top,
        float width, float height, Color color)
    {
        var label = AddLabel(parent, name, fontSize);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.enableAutoSizing = true;
        label.fontSizeMin = 17f;
        label.fontSizeMax = fontSize;
        label.color = color;
        label.rectTransform.pivot = Vector2.up;
        SetRect(label.rectTransform, Vector2.up, new Vector2(width, height), new Vector2(left, -top));
        return label;
    }

    private static RectTransform HudRule(Transform parent, string name, Color color, float left, float top,
        float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        image.rectTransform.pivot = Vector2.up;
        SetRect(image.rectTransform, Vector2.up, new Vector2(width, height), new Vector2(left, -top));
        return image.rectTransform;
    }

    private static Image HudFill(Transform parent, Color color)
    {
        var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        return image;
    }

    private Canvas MakeCanvas(string title, int order, bool interactive)
    {
        var go = new GameObject(title, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        // These overlays need their own screen-sized root so CanvasScaler and raycasts use their sort order.
        if (go.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        if (interactive) go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static TMP_Text AddLabel(Transform parent, string name, float size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (TrattoriaUI.Font != null) text.font = TrattoriaUI.Font;
        else ApplyFont(text);
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button AddButton(Transform parent, string name, float x)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        SetRect((RectTransform)go.transform, Vector2.one * 0.5f, new Vector2(235f, 60f), new Vector2(x, -185f));
        go.GetComponent<Image>().color = Color.white;
        var label = AddLabel(go.transform, "Text", 24f);
        label.color = TrattoriaUI.Ink;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 24f;
        SetRect(label.rectTransform, Vector2.one * 0.5f, new Vector2(215f, 52f), Vector2.zero);
        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.normalColor = TrattoriaUI.Muted;
        colors.selectedColor = TrattoriaUI.Gold;
        colors.highlightedColor = TrattoriaUI.Cream;
        colors.pressedColor = TrattoriaUI.Gold;
        colors.disabledColor = TrattoriaUI.Rule;
        button.colors = colors;
        return button;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    public static void ApplyFont(TMP_Text text)
    {
        if (text == null) return;
        text.font = Instance != null && Instance.globalFont != null ? Instance.globalFont : TrattoriaUI.Font;
    }
}
