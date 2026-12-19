using UnityEngine;

[CreateAssetMenu(menuName = "Let Him Cook/Campaign")]
public class CampaignConfig : ScriptableObject
{
    public const int DurationDays = 7;
    public const int DebtAmount = 3000;
    public const string StandardResource = "Campaign/Standard";
    public const string ShowcaseResource = "Campaign/Showcase";

    static CampaignConfig _active;
    static bool _standard;
    internal static bool IsStandard => _standard;
    public static CampaignConfig Active
    {
        get
        {
            if (_active == null)
                _active = Resources.Load<CampaignConfig>(_standard ? StandardResource : ShowcaseResource);
            if (_active == null) _active = CreateInstance<CampaignConfig>();
            return _active;
        }
    }

    public static void Select(bool standard)
    {
        _standard = standard;
        _active = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSelection() => Select(false);

    public int TotalDays => DurationDays;
    public int TotalDebt => DebtAmount;
    [Min(0)] public int StartingMoney = 100;
    [Min(1)] public float NightDuration = 35f;
    [Min(1)] public float PreparationDuration = 20f;
    [Min(1)] public float DayDuration = 120f;
    [Min(1)] public float CustomerSpawnRate = 10f;
    [Min(0.1f)] public float FirstCustomerDelay = 2f;
    [Min(1)] public int MaxCustomers = 3;
    [Min(10)] public float CustomerPatience = 38f;
    [Min(1)] public int ArrestFine = 35;
    [Range(0, 40)] public int FirstFindBonus = 10;

    public float FreshChance(int baseChance, int day, bool firstItem)
    {
        if (baseChance <= 0) return 0;
        float chance = baseChance * Mathf.Lerp(1f, 0.6f, Difficulty(day));
        return Mathf.Clamp(chance + (firstItem ? FirstFindBonus : 0), 0, 100);
    }

    [Min(1)] public int JunkSalePrice = 8;
    [Min(1)] public int IngredientUnitPrice = 9;
    [Min(0)] public int GroceryAllowance = 40;
    [Min(1)] public float GrindSeconds = 4.5f;
    [Range(0, 0.5f)] public float PrepPenalty = 0.1f;
    [Min(0)] public int OperatingExpense = 18;
    [Range(0f, 100f)] public float StartingReputation = 50f;
    [Range(0f, 100f)] public float StartingParanoia;
    [Min(0)] public int StarterStockPerIngredient = 2;

    public IngredientData[] StartingInventory = System.Array.Empty<IngredientData>();
    public IngredientData StoryIngredient;
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("InspectorModel")]
    private Object inspectorModelAsset;
    public GameObject InspectorModel => inspectorModelAsset as GameObject;
    public RuntimeAnimatorController InspectorAnimator;
    public Sprite Apparition;
    public CampaignNarrative Narrative;

    [Header("Police Heat")]
    [Range(0, 100)] public int WantedLevelTwo = 20;
    [Range(0, 100)] public int WantedLevelThree = 40;
    [Range(0, 100)] public int WantedLevelFour = 65;
    [Range(0, 100)] public int WantedLevelFive = 85;
    [Min(0)] public float HeatDecayPerSecond = 0.2f;
    [Min(0)] public float HeatDecayDelay = 16f;
    [Min(0)] public float HeatAfterServiceDecay = 8f;
    [Min(0)] public float HeatSearchBonus = 1.1f;
    [Range(0, 100)] public float HeatForSightedPursuit = 8f;
    [Range(0, 100)] public float HeatForAlarm = 14f;
    [Range(0, 100)] public float HeatForWitnessedCrime = 22f;
    [Range(0, 100)] public float HeatForArrest = 18f;
    [Range(1, 5)] public int ReservePatrolLevel = 3;

    public int WantedLevel(float heat)
    {
        int level = 1;
        if (heat >= WantedLevelTwo) level++;
        if (heat >= WantedLevelThree) level++;
        if (heat >= WantedLevelFour) level++;
        if (heat >= WantedLevelFive) level++;
        return level;
    }

    public float Difficulty(int day) => Mathf.InverseLerp(1f, TotalDays, day);
}
