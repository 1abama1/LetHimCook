using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Only the start of a night is resumable. Station contents, actors and input belong to the scene.
[Serializable]
internal sealed class CampaignSave
{
    const int Version = 1;
    const int MaxBytes = 2 * 1024 * 1024;
    public int version, day, money, junk, seed, hygiene, served, satisfaction, sick, batches, warnings, fines;
    public bool standard, sharpenedKnife;
    public float heat, reputation, paranoia;
    public string[] flags, cinematics, stations;
    public Stock[] inventory;
    public Entry[] ledger;

    [Serializable]
    internal struct Stock
    {
        public string id;
        public int count, acquired, freshness, contamination;
        public IngredientSource source;
        public GamePhase phase;
        public IngredientData.ProcessType processed;
        [NonSerialized] public IngredientData definition;

        public IngredientStack ToStack() => new(new IngredientPortion(definition, source)
        {
            acquiredDay = acquired, acquiredPhase = phase, freshness = freshness,
            contamination = contamination, processed = processed
        }, count);
    }

    [Serializable]
    internal struct Entry
    {
        public int day, amount;
        public TransactionType type;
    }

#if UNITY_EDITOR
    internal static string testPath;
#endif
    static string Slot
    {
        get
        {
#if UNITY_EDITOR
            if (testPath != null) return testPath;
#endif
            return Path.Combine(Application.persistentDataPath, "night.json");
        }
    }

    internal static CampaignSave Pending;
    internal static bool Exists => File.Exists(Slot) || File.Exists(Slot + ".bak");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPending() => Pending = null;

    internal static CampaignSave Read(out bool recovered)
    {
        var save = ReadFile(Slot);
        recovered = false;
        if (save != null) return save;
        save = ReadFile(Slot + ".bak");
        recovered = save != null;
        return save;
    }

    static CampaignSave ReadFile(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes) return null;
            var data = JsonUtility.FromJson<CampaignSave>(File.ReadAllText(path));
            return data != null && data.Validate() ? data : null;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    static bool Percent(float value) => value >= 0 && value <= 100;
    static bool ValidKeys(string[] keys) => keys != null && keys.Length <= 512
        && Array.TrueForAll(keys, key => !string.IsNullOrWhiteSpace(key) && key.Length <= 256);

    bool Validate()
    {
        if (version != Version || day < 2 || day > CampaignConfig.DurationDays || money < 0 || junk < 0
            || !Percent(heat) || !Percent(reputation) || !Percent(paranoia) || !Percent(hygiene)
            || batches < 0 || batches > 4 || served < 0 || sick < 0 || sick > served
            || satisfaction < 0 || satisfaction > 100L * served || warnings < 0 || fines < 0
            || !ValidKeys(flags) || !ValidKeys(cinematics) || !ValidKeys(stations)
            || inventory == null || ledger == null || inventory.Length > 4096 || ledger.Length > 32768)
            return false;
        var preset = Resources.Load<CampaignConfig>(standard ? CampaignConfig.StandardResource : CampaignConfig.ShowcaseResource);
        if (preset == null) return false;
        long balance = preset.StartingMoney;
        foreach (var item in ledger)
        {
            if (item.day < 1 || item.day > day || item.type == TransactionType.Debt
                || !Enum.IsDefined(typeof(TransactionType), item.type)) return false;
            balance += item.amount;
            if (balance < 0 || balance > int.MaxValue) return false;
        }
        if (balance != money) return false;
        var ingredients = Resources.LoadAll<IngredientData>("Ingredients").ToDictionary(x => x.name);
        if (preset.StoryIngredient != null) ingredients[preset.StoryIngredient.name] = preset.StoryIngredient;
        for (int i = 0; i < inventory.Length; i++)
        {
            ref var row = ref inventory[i];
            if (string.IsNullOrEmpty(row.id) || !ingredients.TryGetValue(row.id, out row.definition)
                || row.count <= 0 || row.count > 100000 || row.acquired < 0 || row.acquired > day
                || !Percent(row.freshness) || !Percent(row.contamination)
                || !Enum.IsDefined(typeof(IngredientSource), row.source)
                || !Enum.IsDefined(typeof(GamePhase), row.phase)
                || !Enum.IsDefined(typeof(IngredientData.ProcessType), row.processed)) return false;
        }
        return true;
    }

    internal static bool Write(GameManager game)
    {
        var wallet = game.playerEconomy;
        var save = new CampaignSave
        {
            version = Version, day = game.Day, standard = CampaignConfig.IsStandard, heat = game.Heat,
            money = wallet.Money, junk = wallet.JunkLoot, seed = KitchenSupplies.Seed,
            sharpenedKnife = KitchenSupplies.SharpenedKnife, reputation = RestaurantReputation.Instance.reputation,
            cinematics = CutsceneManager.Instance.PlayedCutscenes.ToArray(),
            ledger = wallet.Transactions.Select(t => new Entry { day = t.Day, amount = t.Amount, type = t.Type }).ToArray(),
            inventory = wallet.inventory.Select(stack =>
            {
                var p = stack.Portion;
                return new Stock
                {
                    id = p.definition.name, count = stack.amount, acquired = p.acquiredDay,
                    source = p.source, phase = p.acquiredPhase, processed = p.processed,
                    freshness = p.freshness, contamination = p.contamination
                };
            }).ToArray(),
            stations = Array.Empty<string>()
        };
        StoryManager.Instance.CaptureNight(save);
        InspectorAI.Current?.CaptureHistory(save);
        if (!save.Validate()) return false;
        string path = Slot;
        try
        {
            string json = JsonUtility.ToJson(save);
            if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes) return false;
            File.WriteAllText(path + ".tmp", json);
            if (!File.Exists(path)) File.Move(path + ".tmp", path);
            else File.Replace(path + ".tmp", path, ReadFile(path) == null ? null : path + ".bak");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Debug.LogWarning($"Could not save night {game.Day}: {ex.Message}");
            return false;
        }
    }

    internal static bool Clear()
    {
        Pending = null;
        try
        {
            File.Delete(Slot + ".bak");
            File.Delete(Slot);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.LogWarning($"Could not clear the campaign: {ex.Message}");
            return false;
        }
    }
}
