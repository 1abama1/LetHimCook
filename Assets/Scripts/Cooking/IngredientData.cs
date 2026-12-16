using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Ingredient")]
public class IngredientData : ScriptableObject
{
    public string ingredientName;
    public Sprite sprite;
    [Range(0, 100)] public int initialContamination;
    [Range(0, 100)] public int dailyFreshnessLoss = 8;

    [Range(0, 100)]
    public int rotLevel = 0;

    public bool IsSafe    => rotLevel < 50;
    public bool IsSpoiled => rotLevel >= 50;

    public enum ProcessType { None, Chop, Fry, Boil }

    public IngredientData cookedVersion;
    public ProcessType requiredProcess = ProcessType.None;
    [Min(0.25f)] public float processingSeconds = 4f;

    [Min(0f)] public float overcookGraceSeconds;

    [Min(0)] public int marketPrice;
    public int MarketPrice => marketPrice > 0 ? marketPrice : CampaignConfig.Active.IngredientUnitPrice;
    public int baseValue = 5;
    public Color tintColor = Color.white;
    public GameObject rotParticlePrefab;
    [Header("Visual Adjustment")]
    public GameObject modelPrefab;
    [Tooltip("Model is authored in metres, with a level base at its origin.")]
    public bool modelUsesWorldUnits;
    [Tooltip("Optional chopped model, authored upright in metres.")]
    public GameObject choppedModelPrefab;
    public Vector3 countertopOffset;
    public Vector3 countertopRotation; // РџРѕРІРѕСЂРѕС‚ РЅР° СЃС‚РѕР»Рµ
    public Vector3 plateOffset;
    public Vector3 plateRotation;      // РџРѕРІРѕСЂРѕС‚ РЅР° С‚Р°СЂРµР»РєРµ
    public Vector3 playerHoldOffset;
    public Vector3 playerHoldRotation; // РџРѕРІРѕСЂРѕС‚ РІ СЂСѓРєР°С…
    public float   visualScale = 1f;
}
