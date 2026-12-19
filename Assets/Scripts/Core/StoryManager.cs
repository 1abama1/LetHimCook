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
    private TMP_Text _tutorialHud;
    private TMP_Text _ledger;
    private int _lastMinute = -1;
    private float _ticketTime;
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
        var inspector = InspectorAI.Current;
        string status = inspector != null && inspector.Present
            ? $"CORBO  {inspector.SecondsLeft}s   /   Suspicion {inspector.SuspicionPercent:P0}"
            : game.Freezer != null && game.Freezer.Inside ? $"FREEZER   /   {BatchesRemaining} sealed"
            : game.State == CampaignState.MorningPreparation && StoryBatchAvailable ? "PREP   /   FREEZER BY THE BACK WALL"
            : game.State == CampaignState.NightScavenging ? "ALLEY" : game.State == CampaignState.MorningPreparation ? "PREP" : "SERVICE";
        _ledger.text = $"{minute/60:00}:{minute%60:00}   {status}   /   Hygiene {Hygiene}   /   Dread {Paranoia:F0}";
    }
    private PlayerController _player;
    private ClientSpawner _clients;
    private ClientNPC _lastCustomer;
    private string _lastPrompt;
    private IngredientData _lastIngredient;
    private int _lastStamina = -1;
    private int _lastHeat = -1;
    private bool _lastRuined;
    private int _lastPlateCount = -2;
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
        _contextHud.transform.parent.gameObject.SetActive(visible);
        _ledger.transform.parent.gameObject.SetActive(visible);
        if (visible) UpdateLedger(game);
        bool showTutorial = visible && TutorialActive;
        _tutorialHud.transform.parent.gameObject.SetActive(showTutorial);
        var customer = visible ? _clients?.WindowCustomer : null;
        if (!ReferenceEquals(customer, _lastCustomer))
        {
            _ticketTime = Time.time;
            _lastCustomer = customer;
            _orderHud.transform.parent.gameObject.SetActive(customer != null);
            if (customer != null) _orderHud.text = $"ORDER  {customer.WantedRecipe.recipeName}";
        }
        if (!visible) return;

        if (customer != null)
        {
            var ticket = _orderHud.transform.parent;
            float ease = Mathf.SmoothStep(0, 1, (Time.time - _ticketTime) * 5);
            ticket.localScale = new Vector3(1, 0.8f + 0.2f * ease, 1);
            _orderHud.color = customer.PatiencePercent < 0.22f ? new Color(1f,0.54f,0.41f) : new Color(1f,0.83f,0.55f);
        }
        int stamina = Mathf.RoundToInt(_player.Stamina * 100f);
        IngredientData ingredient = _player.HeldIngredient;
        int plateCount = _player.HeldPlate != null ? _player.HeldPlate.Contents.Count : -1;
        string prompt = _player.CurrentPrompt;
        bool ruined = _player.HeldPortion.ruined;
        int heat = game.State == CampaignState.NightScavenging ? Mathf.RoundToInt(game.Heat) : -1;
        if (_lastPrompt != prompt || _lastIngredient != ingredient || _lastStamina != stamina || _lastPlateCount != plateCount
            || _lastHeat != heat || _lastRuined != ruined)
        {
            _lastHeat = heat;
            _lastRuined = ruined;
            _lastPrompt = prompt;
            _lastIngredient = ingredient;
            _lastStamina = stamina;
            _lastPlateCount = plateCount;
            string holding = ingredient != null ? $"   Held: {FoodPresentation.FormatHeldLabel(_player.HeldPortion)}"
                : plateCount >= 0 ? $"   Plate ({plateCount})" : "";
            string status = $"Stamina {stamina}%{holding}";
            if (heat >= 0) status += $"   Heat {heat} · Wanted {game.WantedLevel}/5";
            _contextHud.text = string.IsNullOrEmpty(prompt) ? status : $"{prompt}\n{status}";
        }

        if (!showTutorial) return;
        if (_player.IsMoving) _moved = true;
        if (game.State == CampaignState.NightScavenging)
            _tutorialHud.text = !_moved ? "WASD to move." : !_looted
                ? "Find a dumpster and press E. Crouch with Ctrl and watch for police."
                : "Keep out of sight. Wait for dawn or return to where you entered.";
        else if (plateCount > 0 && plateCount == customer?.WantedRecipe.requiredIngredientNames.Length)
            _tutorialHud.text = "Check the dish against the recipe, then serve it at the window with E.";
        else if (plateCount >= 0)
            _tutorialHud.text = "Set the plate on a counter. Check the recipe with R.";
        else if (_player.HeldIngredient != null)
        {
            var ingredientToPrepare = _player.HeldIngredient;
            _tutorialHud.text = ingredientToPrepare.requiredProcess == IngredientData.ProcessType.None
                || ingredientToPrepare.requiredProcess == _player.HeldPortion.processed
                ? "Add the ingredient to the plate."
                : ingredientToPrepare.requiredProcess == IngredientData.ProcessType.Chop
                    ? ChopHints[_player.UsesGamepad ? 1 : 0]
                    : "Place it on the matching stove. Collect it before it burns.";
        }
        else if (_needsPlate)
            _tutorialHud.text = HasTakenPlate ? "Take another clean plate from the stack with E."
                : "Take a clean plate from the stack with E.";
        else
            _tutorialHud.text = _prepared ? "Finish the recipe, then pick up the plate."
                : _purchased || _checkedInventory ? "Collect ingredients from the cupboard. Check the recipe with R."
                : "Open the cupboard with E. Press R for recipes or B for the market.";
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
            ? "\n\nWASD move / Shift sprint / Ctrl crouch / E interact\nF hide / G light / Tab inventory / R recipes / B market / Esc pause"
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
        string stats = $"Debt {(paid ? "paid" : "unpaid")}    Cash ${economy?.Money ?? 0:N0}\n" +
            $"Revenue ${campaign.Receipts:N0}    Expenses ${campaign.Expenses:N0}\n" +
            $"Served {CustomersServed}    Satisfaction {satisfaction}\nReputation {reputation:F0}/100    Paranoia {Paranoia:F0}/100";
        var ending = EndingScreen.Instance;
        if (ending == null) ending = gameObject.AddComponent<EndingScreen>();
        ending.ShowOutcome(paid, stats);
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
        _debtHud.SetText("DAY {0}/{1}   DEBT ${2}   SHORTFALL ${3}",
            CurrentDay, totalDays, totalDebt, Mathf.Max(0, totalDebt - cash));
    }

    private void BuildUI()
    {
        _hudCanvas = MakeCanvas("Debt HUD", 20, false);
        _debtHud = HudLabel("Debt", 25f, new Vector2(0.5f, 1f), new Vector2(650f, 42f), new Vector2(0f, -29f));
        _ledger = HudLabel("Ledger clock", 20f, new Vector2(0.5f, 1f), new Vector2(820f, 34f), new Vector2(0f, -70f));
        _orderHud = HudLabel("Window order", 26f, new Vector2(0.5f, 1f), new Vector2(430f, 46f), new Vector2(0f, -115f));
        _orderHud.color = new Color(1f, 0.83f, 0.55f);
        _orderHud.transform.parent.gameObject.SetActive(false);
        _contextHud = HudLabel("Interaction and stamina", 26f, new Vector2(0.5f, 0f), new Vector2(680f, 72f), new Vector2(0f, 48f));
        _tutorialHud = HudLabel("Day 1 tutorial", 23f, new Vector2(0.5f, 0f), new Vector2(980f, 42f), new Vector2(0f, 113f));
        _tutorialHud.color = new Color(1f, 0.83f, 0.55f);

        _canvas = MakeCanvas("Campaign panels", 997, true);
        var background = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(_canvas.transform, false);
        var scrim = (RectTransform)background.transform;
        scrim.anchorMax = Vector2.one;
        scrim.anchorMin = Vector2.zero;
        scrim.offsetMin = scrim.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(0.067f, 0.078f, 0.024f, 0.78f);

        _title = AddLabel(scrim, "Title", 60f);
        _title.color = new Color(0.86f, 0.72f, 0.51f);
        SetRect(_title.rectTransform, Vector2.one * 0.5f, new Vector2(1250f, 110f), new Vector2(0f, 210f));
        _body = AddLabel(scrim, "Body", 31f);
        _body.enableAutoSizing = true;
        _body.fontSizeMin = 24f;
        _body.fontSizeMax = 31f;
        SetRect(_body.rectTransform, Vector2.one * 0.5f, new Vector2(1120f, 310f), new Vector2(0f, 20f));
        _continue = AddButton(scrim, "Continue", -135f);
        _alternate = AddButton(scrim, "Alternate", 135f);
        _canvas.gameObject.SetActive(false);
    }

    private TMP_Text HudLabel(string name, float fontSize, Vector2 anchor, Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_hudCanvas.transform, false);
        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = new Color(0.025f, 0.033f, 0.025f, 0.80f);
        SetRect(image.rectTransform, anchor, size, position);
        var label = AddLabel(go.transform, "Label", fontSize);
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = fontSize;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(10f, 0f);
        label.rectTransform.offsetMax = new Vector2(-10f, 0f);
        return label;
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
        ApplyFont(text);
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
        go.GetComponent<Image>().color = new Color(0.13f, 0.25f, 0.13f);
        SetRect(AddLabel(go.transform, "Text", 25f).rectTransform, Vector2.one * 0.5f, new Vector2(225f, 52f), Vector2.zero);
        return go.GetComponent<Button>();
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    public static void ApplyFont(TMP_Text text)
    {
        if (Instance != null && Instance.globalFont != null && text != null) text.font = Instance.globalFont;
    }
}
