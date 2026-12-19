using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum ResourceType { FreshIngredient, SpoiledIngredient, Money, JunkLoot }
public enum IngredientSource { Stock, Shop, Scavenged, Story, Merchant }
public enum TransactionType { Other, FoodSale, Purchase, ResourceSale, Fine, Bribe, Debt, OperatingExpense, Household }

public readonly struct EconomyTransaction
{
    public readonly int Day;
    public readonly int Amount;
    public readonly TransactionType Type;

    public EconomyTransaction(int day, int amount, TransactionType type)
    {
        Day = day;
        Amount = amount;
        Type = type;
    }
}

[Serializable]
public struct IngredientPortion
{
    public IngredientData definition;
    public int acquiredDay;
    public IngredientSource source;
    public GamePhase acquiredPhase;
    public IngredientData.ProcessType processed;
    public int freshness;
    public int contamination;
    public bool ruined;

    public IngredientPortion(IngredientData definition, IngredientSource source = IngredientSource.Stock)
    {
        this.definition = definition;
        this.source = source;
        acquiredDay = StoryManager.Instance?.CurrentDay ?? 0;
        acquiredPhase = GameManager.Instance != null ? GameManager.Instance.currentPhase : GamePhase.Day;
        processed = IngredientData.ProcessType.None;
        freshness = definition != null ? 100 - definition.rotLevel : 0;
        ruined = false;
        contamination = definition != null ? definition.initialContamination : 0;
    }

    public bool IsContaminated => contamination >= 25 || source == IngredientSource.Story;
    public bool IsUnsafe => ruined || freshness < 50 || IsContaminated;
    public bool IsPrepared => definition != null && !ruined
        && (definition.requiredProcess == IngredientData.ProcessType.None || processed == definition.requiredProcess);

    private GameObject ChoppedModel => processed == IngredientData.ProcessType.Chop
        ? definition?.choppedModelPrefab : null;
    public GameObject VisualModel => ChoppedModel != null ? ChoppedModel : definition?.modelPrefab;
    public bool VisualUsesWorldUnits => ChoppedModel != null || definition?.modelUsesWorldUnits == true;

    public string QualityLabel => ruined ? "Ruined" : IsContaminated ? "Contaminated" : FreshnessLabel;

    public string FreshnessLabel => freshness switch
    {
        >= 80 => "Fresh",
        >= 50 => "Acceptable",
        >= 20 => "Spoiled",
        _ => "Rotten"
    };
}

[Serializable]
public class IngredientStack
{
    public IngredientData ingredient;
    public int amount;
    [SerializeField] private IngredientPortion portion;

    public IngredientPortion Portion => portion.definition != null ? portion : new IngredientPortion(ingredient);

    public IngredientStack(IngredientPortion portion, int amount)
    {
        this.portion = portion;
        ingredient = portion.definition;
        this.amount = amount;
    }

    public void Age()
    {
        portion = Portion;
        portion.freshness = Mathf.Max(0, portion.freshness - ingredient.dailyFreshnessLoss);
    }
}

public class PlayerEconomy : MonoBehaviour
{
    public static PlayerEconomy Instance { get; private set; }

    public int freshIngredientCostPerUnit => CampaignConfig.Active.IngredientUnitPrice;

    [Header("Fallbacks")]
    public IngredientData defaultFreshIngredient;
    public IngredientData defaultSpoiledIngredient;

    [SerializeField] private int _money;
    [SerializeField] private int _junkLoot;
    public List<IngredientStack> inventory = new();

    private int _nightJunk;
    private readonly List<EconomyTransaction> _transactions = new();

    public int Money => _money;
    public int FreshIngredients => CountSafe(true);
    public int SpoiledIngredients => CountSafe(false);
    public int JunkLoot => _junkLoot;
    public bool DebtSettled { get; private set; }
    public IReadOnlyList<EconomyTransaction> Transactions => _transactions;

    public UnityEvent<int> onMoneyChanged = new();
    public UnityEvent<ResourceType, int> onResourceChanged = new();
    public UnityEvent onInventoryChanged = new();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        var config = CampaignConfig.Active;
        _money = config.StartingMoney;
        foreach (var definition in config.StartingInventory)
            StoreIngredient(new IngredientPortion(definition), config.StarterStockPerIngredient);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        onMoneyChanged.Invoke(_money);
        onResourceChanged.Invoke(ResourceType.JunkLoot, _junkLoot);
        NotifyInventory();
    }

    public int CountSafe(bool safe)
    {
        int count = 0;
        foreach (var stack in inventory)
            if (stack?.ingredient != null && stack.Portion.IsUnsafe != safe)
                count += Mathf.Max(0, stack.amount);
        return count;
    }

    public int GetIngredientCount(IngredientData data)
    {
        int count = 0;
        foreach (var stack in inventory)
            if (data != null && stack?.ingredient == data)
                count += Mathf.Max(0, stack.amount);
        return count;
    }

    public bool TryTakeIngredient(IngredientStack stack, out IngredientPortion portion)
    {
        portion = default;
        if (stack?.ingredient == null || stack.amount <= 0 || !inventory.Contains(stack)) return false;
        portion = stack.Portion;
        if (--stack.amount == 0) inventory.Remove(stack);
        NotifyInventory();
        return true;
    }

    public bool RemoveIngredientOfType(IngredientData data) => RemoveIngredient(data);

    public bool RemoveIngredient(IngredientData data) =>
        TryTakeIngredient(inventory.Find(stack => stack != null && stack.ingredient == data && stack.amount > 0), out _);

    public void AddIngredient(IngredientData ingredient) => AddIngredient(new IngredientPortion(ingredient));
    public void AddScavengedIngredient(IngredientData ingredient) =>
        AddIngredient(new IngredientPortion(ingredient, IngredientSource.Scavenged));

    public void AddIngredient(IngredientPortion portion) => TryStore(portion);

    public bool TryStore(IngredientPortion portion)
    {
        if (!StoreIngredient(portion, 1)) return false;
        NotifyInventory();
        return true;
    }

    private bool StoreIngredient(IngredientPortion portion, int count)
    {
        if (portion.definition == null || portion.ruined || count <= 0) return false;
        var stack = inventory.Find(candidate => candidate?.ingredient != null && candidate.Portion.Equals(portion));
        if (stack == null) inventory.Add(new IngredientStack(portion, count));
        else
        {
            if (stack.amount > int.MaxValue - count) return false;
            stack.amount += count;
        }
        return true;
    }

    public bool SpendMoney(int amount) => TrySpend(amount, TransactionType.Other);
    public bool ApplyBribeCost(int amount) => TrySpend(amount, TransactionType.Bribe);

    private bool TrySpend(int amount, TransactionType type)
    {
        if (amount <= 0 || _money < amount) return false;
        Record(-amount, type);
        return true;
    }

    public int ApplyFine(int amount)
    {
        int paid = Mathf.Clamp(amount, 0, _money);
        if (paid > 0) Record(-paid, TransactionType.Fine);
        return paid;
    }

    public void EarnMoney(int amount) => Credit(amount, TransactionType.Other);
    public void ReceiveOrderPayment(int amount) => Credit(amount, TransactionType.FoodSale);

    private void Credit(int amount, TransactionType type)
    {
        if (amount > 0) Record(Mathf.Min(amount, int.MaxValue - _money), type);
    }

    public bool SettleDebt()
    {
        int amount = CampaignConfig.Active.TotalDebt;
        if (DebtSettled || _money < amount) return false;
        DebtSettled = true;
        Record(-amount, TransactionType.Debt);
        return true;
    }

    private void Record(int amount, TransactionType type, Action commit = null)
    {
        if (amount == 0) return;
        _money += amount;
        _transactions.Add(new EconomyTransaction(StoryManager.Instance?.CurrentDay ?? 1, amount, type));
        commit?.Invoke();
        onMoneyChanged.Invoke(_money);
    }

    public void AddResource(ResourceType type, int amount)
    {
        if (amount <= 0) return;
        if (type == ResourceType.Money) { EarnMoney(amount); return; }
        if (type == ResourceType.JunkLoot)
        {
            int added = Mathf.Min(amount, int.MaxValue - _junkLoot);
            _junkLoot += added;
            if (GameManager.Instance?.State == CampaignState.NightScavenging) _nightJunk += added;
            onResourceChanged.Invoke(type, _junkLoot);
            return;
        }

        if (type is not (ResourceType.FreshIngredient or ResourceType.SpoiledIngredient)) return;
        var definition = type == ResourceType.FreshIngredient ? defaultFreshIngredient : defaultSpoiledIngredient;
        var source = GameManager.Instance?.State == CampaignState.NightScavenging
            ? IngredientSource.Scavenged : IngredientSource.Stock;
        if (StoreIngredient(new IngredientPortion(definition, source), amount)) NotifyInventory();
    }

    public bool UseResource(ResourceType type, int amount)
    {
        if (amount <= 0 || GetResource(type) < amount) return false;
        if (type == ResourceType.Money) return SpendMoney(amount);
        if (type == ResourceType.JunkLoot)
        {
            _junkLoot -= amount;
            _nightJunk = Mathf.Min(_nightJunk, _junkLoot);
            onResourceChanged.Invoke(type, _junkLoot);
            return true;
        }

        bool safe = type == ResourceType.FreshIngredient;
        for (int i = inventory.Count - 1; i >= 0 && amount > 0; i--)
        {
            var stack = inventory[i];
            if (stack?.ingredient == null || stack.amount <= 0 || stack.Portion.IsUnsafe == safe) continue;
            int take = Mathf.Min(amount, stack.amount);
            stack.amount -= take;
            amount -= take;
            if (stack.amount == 0) inventory.RemoveAt(i);
        }
        NotifyInventory();
        return true;
    }

    public int GetResource(ResourceType type) => type switch
    {
        ResourceType.FreshIngredient => FreshIngredients,
        ResourceType.SpoiledIngredient => SpoiledIngredients,
        ResourceType.JunkLoot => _junkLoot,
        ResourceType.Money => _money,
        _ => 0
    };

    public bool BuyFreshIngredients(int units) =>
        BuyIngredient(defaultFreshIngredient, units, freshIngredientCostPerUnit);
    public bool BuySingleIngredient(IngredientData definition, int price) =>
        BuyIngredient(definition, 1, price);

    public bool BuyIngredient(IngredientData definition, int quantity, int unitPrice) =>
        TryBuyPortions(new IngredientPortion(definition, IngredientSource.Shop), quantity, unitPrice, null);

    internal bool TryBuyPortions(IngredientPortion portion, int quantity, int unitPrice, Action commit)
    {
        long total = (long)quantity * unitPrice;
        if (quantity <= 0 || unitPrice <= 0 || total > _money || !StoreIngredient(portion, quantity)) return false;
        Record(-(int)total, TransactionType.Purchase, commit);
        NotifyInventory();
        return true;
    }

    internal bool TryBuyConsumable(int price, Action commit)
    {
        if (price <= 0 || _money < price || commit == null) return false;
        Record(-price, TransactionType.Purchase, commit);
        return true;
    }

    internal bool TrySellPortions(IngredientStack stack, int quantity, int unitPrice, Action commit)
    {
        long total = (long)quantity * unitPrice;
        if (stack?.ingredient == null || !inventory.Contains(stack) || quantity <= 0 || unitPrice <= 0
            || stack.amount < quantity || total > int.MaxValue - _money) return false;
        stack.amount -= quantity;
        if (stack.amount == 0) inventory.Remove(stack);
        Record((int)total, TransactionType.ResourceSale, commit);
        NotifyInventory();
        return true;
    }

    private int _lastHouseholdDay;
    public int PayHousehold(int day)
    {
        if ((day != 3 && day != 6) || day <= _lastHouseholdDay) return 0;
        _lastHouseholdDay = day;
        int paid = Mathf.Min(_money, CampaignConfig.Active.GroceryAllowance);
        if (paid > 0) Record(-paid, TransactionType.Household);
        return paid;
    }

    internal void PayOperatingExpenses()
    {
        int paid = Mathf.Clamp(CampaignConfig.Active.OperatingExpense, 0, _money);
        if (paid > 0) Record(-paid, TransactionType.OperatingExpense);
    }

    public List<IngredientStack> GetAllIngredients() => inventory;

    public void SellJunkLoot()
    {
        int units = _junkLoot;
        if (!UseResource(ResourceType.JunkLoot, units)) return;
        Credit((int)Math.Min((long)units * CampaignConfig.Active.JunkSalePrice, int.MaxValue), TransactionType.ResourceSale);
    }

    internal void RestoreNight(CampaignSave save)
    {
        inventory.Clear();
        foreach (var stack in save.inventory) inventory.Add(stack.ToStack());
        _transactions.Clear();
        foreach (var entry in save.ledger)
            _transactions.Add(new EconomyTransaction(entry.day, entry.amount, entry.type));
        _lastHouseholdDay = save.day >= 6 ? 6 : save.day >= 3 ? 3 : 0;
        _money = save.money;
        _junkLoot = save.junk;
        DebtSettled = false;
        onMoneyChanged.Invoke(_money);
        onResourceChanged.Invoke(ResourceType.JunkLoot, _junkLoot);
        NotifyInventory();
    }

    public void BeginNight() => _nightJunk = 0;

    public void LoseAllNightResources()
    {
        int day = StoryManager.Instance?.CurrentDay ?? 0;
        inventory.RemoveAll(stack => stack?.ingredient != null
            && stack.Portion.source == IngredientSource.Scavenged && stack.Portion.acquiredDay == day);
        _junkLoot -= _nightJunk;
        _nightJunk = 0;
        onResourceChanged.Invoke(ResourceType.JunkLoot, _junkLoot);
        NotifyInventory();
    }

    public void AgeInventory()
    {
        foreach (var stack in inventory)
            if (stack?.ingredient != null) stack.Age();
        NotifyInventory();
    }

    private void NotifyInventory()
    {
        onResourceChanged.Invoke(ResourceType.FreshIngredient, FreshIngredients);
        onResourceChanged.Invoke(ResourceType.SpoiledIngredient, SpoiledIngredients);
        onInventoryChanged.Invoke();
    }
}
