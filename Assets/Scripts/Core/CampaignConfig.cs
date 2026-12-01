using UnityEngine;

[System.Serializable]
public class CampaignStoryEvent
{
    public int day;
    public string eventId;
    public string title;
    [TextArea(2, 5)] public string body;
    public float paranoia;
}

[CreateAssetMenu(menuName = "Let Him Cook/Campaign")]
public class CampaignConfig : ScriptableObject
{
    public const int DurationDays = 7;
    public const int DebtAmount = 3000;
    public const string StandardResource = "Campaign/Standard";
    public const string ShowcaseResource = "Campaign/Showcase";

    static CampaignConfig _active;
    static bool _standard;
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
    [Min(1)] public int JunkSalePrice = 8;
    [Min(1)] public int IngredientUnitPrice = 9;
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
    public CampaignStoryEvent[] StoryEventSchedule = System.Array.Empty<CampaignStoryEvent>();

    public float Difficulty(int day) => Mathf.InverseLerp(1f, TotalDays, day);
}
