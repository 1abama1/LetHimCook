using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

public enum HomelessState { Idle, Alert, Dead, Trading, Suspicious, RefusingTrade }

public class HomelessNPC : MonoBehaviour, IInteractable
{
    [Header("Loot")]
    public List<IngredientData> ingredientLoot = new();
    public List<IngredientData> bonusKillLoot = new();
    public int junkLootAmount = 1;
    public int moneyLoot;
    public Sprite lootPortrait;

    [Header("Dialogue")]
    public string negotiateDialogueId = "homeless_negotiate";
    public string aggressiveDialogueId = "homeless_hostile";

    [Header("Street activity")]
    [SerializeField] private StreetStockProps stockCrate;

    [Header("Trading")]
    [SerializeField] private NightMerchantStock merchantStock;
    [SerializeField] private string merchantName = "Vincenzo";
    [Range(0f, 1f)] public float stealDetectionChance = 0.4f;
    public HomelessState state = HomelessState.Idle;

    public UnityEvent onLootStolen;
    public UnityEvent onNegotiateSuccess;
    public UnityEvent<HomelessNPC> onMurdered;
    public UnityEvent onAlarmed;

    private bool _baseLootClaimed;
    private bool _bonusLootClaimed;
    private bool _met;
    private bool _negotiated;
    private bool _transactionActive;
    private int _stockDay = -1;
    private int _trust = -1;
    private readonly List<Offer> _offers = new();
    private NightMerchantUI _tradeUI;
    private Quaternion _stockHeading;
    private Transform _stockDisplay;
    private Transform _sortingPiece;
    private Vector3 _produceRest;
    private Transform _hand;
    private Transform _head;
    private Quaternion _headRest;
    private Vector3 _handRest;
    private float _reach;
    private float _sortingTime;

    void Awake()
    {
        _stockHeading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        var crate = stockCrate?.Place(transform, true, new Vector3(0f, 0.04f, .82f));
        if (crate == null) return;

        crate.SetParent(transform.parent, true);
        crate.localScale = new Vector3(0.86f, 0.88f, 0.78f);
        _stockDisplay = crate;
        foreach (var bone in GetComponentsInChildren<Transform>())
        {
            if (bone.name == "hand.r") _hand = bone;
            if (bone.name == "head.x") _head = bone;
        }
        if (_head != null) _headRest = _head.localRotation;
        if (_hand != null) _handRest = _hand.localPosition;
        _sortingPiece = crate.GetChild(crate.childCount - 1);
        _produceRest = _sortingPiece.localPosition;
    }

    void OnEnable()
    {
        if (_stockDisplay != null) _stockDisplay.gameObject.SetActive(true);
    }

    void OnDisable()
    {
        if (_stockDisplay != null) _stockDisplay.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (_stockDisplay != null) Destroy(_stockDisplay.gameObject);
    }

    void LateUpdate()
    {
        if (_sortingPiece == null || state == HomelessState.Dead) return;
        var manager = GameManager.Instance;
        if (manager == null || !manager.IsWorldAvailable || ModalPause.IsPaused || manager.playerTransform == null) return;

        Vector3 toPlayer = manager.playerTransform.position - transform.position;
        toPlayer.y = 0f;
        bool withCustomer = toPlayer.sqrMagnitude < 10f;
        bool tendingStock = !withCustomer && state == HomelessState.Idle;
        Quaternion target = _stockHeading;
        if (withCustomer && toPlayer.sqrMagnitude > 0.001f)
            target = Quaternion.LookRotation(toPlayer);
        float lean = 0f;
        float lift = 0f;
        if (tendingStock)
        {
            _sortingTime = Mathf.Repeat(_sortingTime + Time.deltaTime, 7f);
            lean = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1.6f, _sortingTime))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.9f, 4.7f, _sortingTime)));
            lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2.5f, _sortingTime))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.1f, 3.9f, _sortingTime)));
            target *= Quaternion.Euler(0f, 19f * Mathf.Sin(_sortingTime * 1.7f) * (1f - lean), 0f);
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, Time.deltaTime * 110f);
        _reach = Mathf.MoveTowards(_reach, lean, 3f * Time.deltaTime);
        _sortingPiece.localPosition = Vector3.MoveTowards(_sortingPiece.localPosition,
            _produceRest + new Vector3(-.12f, .44f, -.32f) * lift, 1.6f * Time.deltaTime);

        if (_head != null)
            _head.rotation = Quaternion.AngleAxis(18f * _reach, transform.right) * _head.parent.rotation * _headRest;
        if (_hand != null)
        {
            var grip = _sortingPiece.position + transform.right * .08f + Vector3.up * .06f;
            _hand.localPosition = Vector3.Lerp(_handRest, _hand.parent.InverseTransformPoint(grip), _reach);
        }
    }

    public sealed class Offer
    {
        public NightMerchantStock.Product Product { get; }
        public IngredientPortion Portion { get; }
        public int Quantity { get; internal set; }

        internal Offer(NightMerchantStock.Product product, IngredientPortion portion, int quantity)
        {
            Product = product;
            Portion = portion;
            Quantity = quantity;
        }
    }

    private NightMerchantStock StockRules
    {
        get
        {
            if (merchantStock == null) merchantStock = Resources.Load<NightMerchantStock>("NightMerchantStock");
            return merchantStock;
        }
    }
    public string MerchantName => merchantName;
    public int Trust => _trust >= 0 ? _trust : StockRules != null ? StockRules.initialTrust : 55;
    public IReadOnlyList<Offer> Offers => _offers;

    public void ResetForNewNight()
    {
        if (state == HomelessState.Dead)
        {
            gameObject.SetActive(false);
            return;
        }
        int day = GameManager.Instance != null ? GameManager.Instance.Day : 1;
        if (day != _stockDay)
        {
            _stockDay = day;
            GenerateStock(day);
        }
        state = RefusesTrade ? HomelessState.RefusingTrade : Trust < 45 ? HomelessState.Suspicious : HomelessState.Idle;
        gameObject.SetActive(true);
    }

    private bool RefusesTrade => StockRules == null || Trust < StockRules.refusalTrust;
    private bool CanTrade => isActiveAndEnabled && state == HomelessState.Trading && !RefusesTrade
        && GameManager.Instance?.State == CampaignState.NightScavenging
        && GameManager.Instance.IsWorldAvailable;

    public bool CanInteract(PlayerController player) => GameManager.Instance?.State == CampaignState.NightScavenging
        && state is not (HomelessState.Dead or HomelessState.Trading);

    public string Prompt(PlayerController player) => player.IsSneaking && !_baseLootClaimed && state != HomelessState.Alert
        ? "E  Try to take his bag" : !_met ? "E  Talk to Vincenzo" : "E  Ask to trade";

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        if (player.IsSneaking && !_baseLootClaimed && state != HomelessState.Alert)
        {
            AttemptSteal();
            return;
        }
        if (!_met && state != HomelessState.Alert && DialogueSystem.Instance != null)
        {
            _met = true;
            DialogueSystem.Instance.StartDialogue(negotiateDialogueId, this, player);
            return;
        }
        OpenTrade();
    }

    public void OpenTradeAfterDialogue() => StartCoroutine(WaitForDialogue());

    private IEnumerator WaitForDialogue()
    {
        while (DialogueSystem.Instance?.IsActive == true) yield return null;
        OpenTrade();
    }

    public void OpenTrade()
    {
        if (!isActiveAndEnabled || state is HomelessState.Dead or HomelessState.Trading
            || GameManager.Instance?.State != CampaignState.NightScavenging
            || !GameManager.Instance.IsWorldAvailable || ModalPause.IsPaused) return;
        if (state is HomelessState.Alert or HomelessState.RefusingTrade || RefusesTrade)
        {
            DialogueSystem.Instance?.ShowDynamicDialogue(merchantName, "Keep walking. I remember you.", lootPortrait);
            return;
        }
        state = HomelessState.Trading;
        if (_tradeUI == null)
        {
            var host = new GameObject("Alley trade");
            host.transform.SetParent(transform, false);
            _tradeUI = host.AddComponent<NightMerchantUI>();
        }
        _tradeUI.Open(this);
    }

    internal void CloseTrade()
    {
        if (state == HomelessState.Trading)
            state = RefusesTrade ? HomelessState.RefusingTrade : Trust < 45 ? HomelessState.Suspicious : HomelessState.Idle;
    }

    private void GenerateStock(int day)
    {
        _offers.Clear();
        var rules = StockRules;
        if (rules == null) return;
        var random = new System.Random(unchecked(day * 3079 + 9173));
        var pool = new List<NightMerchantStock.Product>();
        foreach (var product in rules.products)
            if ((product.ingredient != null || product.battery) && product.price > 0 && product.maximumStock > 0
                && Trust >= product.minimumTrust) pool.Add(product);
        int selection = Mathf.Clamp(rules.baseSelection + (Trust >= 75 ? 1 : Trust < 40 ? -1 : 0), 1, pool.Count);
        for (int i = 0; i < selection && pool.Count > 0; i++)
        {
            int index = random.Next(pool.Count);
            var product = pool[index];
            pool.RemoveAt(index);
            var portion = new IngredientPortion(product.ingredient, IngredientSource.Merchant)
            {
                acquiredDay = day,
                acquiredPhase = GamePhase.Night
            };
            int freshnessLoss = Mathf.Clamp(rules.maximumFreshnessPenalty, 0, 100);
            portion.freshness = Mathf.Max(0, portion.freshness - random.Next(freshnessLoss + 1));
            if (random.NextDouble() < rules.contaminationChance)
                portion.contamination = Mathf.Max(portion.contamination, random.Next(Mathf.Clamp(rules.maximumContamination, 0, 100) + 1));
            _offers.Add(new Offer(product, portion, random.Next(1, Mathf.Min(product.maximumStock, 8) + 1)));
        }
    }

    public int Price(Offer offer)
    {
        if (offer == null || StockRules == null) return 0;
        float multiplier = Trust >= 50
            ? Mathf.Lerp(1f, 1f - StockRules.maximumDiscount, (Trust - 50) / 50f)
            : Mathf.Lerp(1f + StockRules.maximumMarkup, 1f, Trust / 50f);
        return Mathf.Max(1, Mathf.RoundToInt(offer.Product.price * multiplier));
    }

    public int SalePrice(IngredientStack stack)
    {
        if (stack?.ingredient == null || stack.amount <= 0) return 0;
        var portion = stack.Portion;
        if (portion.IsUnsafe || portion.processed != IngredientData.ProcessType.None
            || portion.source is IngredientSource.Merchant or IngredientSource.Story) return 0;
        return Mathf.Clamp(stack.ingredient.baseValue / 4, 1, 3);
    }

    public bool TryBuy(Offer offer, int quantity, out string feedback)
    {
        feedback = "He isn't trading.";
        if (!CanTrade || _transactionActive) return false;
        var economy = PlayerEconomy.Instance;
        if (economy == null || offer == null || !_offers.Contains(offer) || quantity <= 0
            || offer.Quantity < quantity || (!offer.Product.battery && offer.Portion.definition == null))
        {
            feedback = "That amount isn't available.";
            return false;
        }
        int price = Price(offer);
        if ((long)price * quantity > economy.Money)
        {
            feedback = "You don't have enough cash.";
            return false;
        }
        var light = GameManager.Instance.playerTransform?.GetComponent<FlashlightController>();
        if (offer.Product.battery && (quantity != 1 || light == null || light.BatteryPercent >= 0.999f))
        {
            feedback = "Your flashlight cannot take a battery right now.";
            return false;
        }

        void Commit()
        {
            offer.Quantity -= quantity;
            ChangeTrust(StockRules.trustPerTrade);
            if (offer.Product.battery) light.AddBattery(StockRules.batteryCharge);
        }

        _transactionActive = true;
        try
        {
            bool bought = offer.Product.battery
                ? economy.TryBuyConsumable(price, Commit)
                : economy.TryBuyPortions(offer.Portion, quantity, price, Commit);
            feedback = bought ? $"Paid ${price * quantity}." : "The deal fell through.";
            return bought;
        }
        finally { _transactionActive = false; }
    }

    public bool TrySell(IngredientStack stack, int quantity, out string feedback)
    {
        feedback = "He doesn't want that.";
        if (!CanTrade || _transactionActive || quantity <= 0) return false;
        int price = SalePrice(stack);
        var economy = PlayerEconomy.Instance;
        if (price <= 0 || economy == null) return false;
        _transactionActive = true;
        try
        {
            bool sold = economy.TrySellPortions(stack, quantity, price, () => ChangeTrust(StockRules.trustPerTrade));
            if (sold) feedback = $"Received ${price * quantity}.";
            return sold;
        }
        finally { _transactionActive = false; }
    }

    private void ChangeTrust(int amount) => _trust = Mathf.Clamp(Trust + amount, 0, 100);

    public void AttemptSteal()
    {
        if (_baseLootClaimed || state is HomelessState.Alert or HomelessState.Dead or HomelessState.Trading) return;
        if (Random.value < CurrentStealDetectionChance())
        {
            RaiseAlarm();
            DialogueSystem.Instance?.StartDialogue(aggressiveDialogueId, this, null);
        }
        else if (GiveLoot(false, true))
        {
            ChangeTrust(-(StockRules != null ? StockRules.theftTrustLoss : 22));
            state = RefusesTrade ? HomelessState.RefusingTrade : HomelessState.Suspicious;
            onLootStolen?.Invoke();
        }
    }

    private float CurrentStealDetectionChance() => Mathf.Clamp01(stealDetectionChance + (55 - Trust) * 0.004f);

    public void OnNegotiateSuccess()
    {
        if (_negotiated || state == HomelessState.Dead) return;
        _negotiated = true;
        GiveLoot(false, false);
        ChangeTrust(7);
        onNegotiateSuccess?.Invoke();
    }

    public void OnNegotiateFailed() => RaiseAlarm();

    private void RaiseAlarm()
    {
        if (state is HomelessState.Alert or HomelessState.Dead) return;
        _tradeUI?.Close();
        state = HomelessState.Alert;
        ChangeTrust(-(StockRules != null ? StockRules.alarmTrustLoss : 40));
        GameManager.Instance?.AddHeat(CampaignConfig.Active.HeatForAlarm);
        NightNoise.Emit(transform.position, 1f, 15f);
        onAlarmed?.Invoke();
    }

    public void Kill(bool isStealth = false)
    {
        if (state == HomelessState.Dead) return;
        _tradeUI?.Close();
        state = HomelessState.Dead;
        if (_sortingPiece != null) _sortingPiece.localPosition = _produceRest;
        GiveLoot(true, false);
        onMurdered?.Invoke(this);
        if (isActiveAndEnabled) StartCoroutine(DeathRoutine(isStealth));
    }

    private IEnumerator DeathRoutine(bool isStealth)
    {
        var animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            string trigger = isStealth ? "StealthDie" : "Die";
            foreach (var parameter in animator.parameters)
                if (parameter.name == trigger && parameter.type == AnimatorControllerParameterType.Trigger)
                    animator.SetTrigger(parameter.nameHash);
        }
        yield return new WaitForSeconds(3f);
        gameObject.SetActive(false);
    }

    private bool GiveLoot(bool bonus, bool showDialogue)
    {
        var economy = PlayerEconomy.Instance;
        bool takeBase = !_baseLootClaimed;
        bool takeBonus = bonus && !_bonusLootClaimed;
        if (economy == null || (!takeBase && !takeBonus)) return false;
        _baseLootClaimed |= takeBase;
        _bonusLootClaimed |= takeBonus;
        var loot = new StringBuilder();
        void AddIngredients(List<IngredientData> items)
        {
            foreach (var definition in items)
            {
                if (definition == null) continue;
                economy.AddScavengedIngredient(definition);
                loot.AppendLine(definition.ingredientName);
            }
        }
        if (takeBase)
        {
            AddIngredients(ingredientLoot);
            if (moneyLoot > 0)
            {
                economy.EarnMoney(moneyLoot);
                loot.AppendLine($"${moneyLoot}");
            }
        }
        if (takeBonus) AddIngredients(bonusKillLoot);
        int junk = (takeBase ? junkLootAmount : 0) + (takeBonus ? 2 : 0);
        if (junk > 0)
        {
            economy.AddResource(ResourceType.JunkLoot, junk);
            loot.AppendLine($"Junk ×{junk}");
        }
        if (showDialogue) DialogueSystem.Instance?.ShowDynamicDialogue("Loot", loot.Length > 0 ? loot.ToString() : "Nothing found.", lootPortrait);
        else if (loot.Length > 0) NotificationManager.Instance?.ShowCustom(loot.ToString().TrimEnd(), Color.white);
        return true;
    }
}
