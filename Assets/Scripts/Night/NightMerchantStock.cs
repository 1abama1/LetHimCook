using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Let Him Cook/Night Merchant Stock")]
public sealed class NightMerchantStock : ScriptableObject
{
    [Serializable]
    public struct Product
    {
        public IngredientData ingredient;
        public bool battery;
        [Min(1)] public int price;
        [Range(1, 8)] public int maximumStock;
        [Range(0, 100)] public int minimumTrust;
    }

    public Product[] products = Array.Empty<Product>();
    [Range(1, 6)] public int baseSelection = 3;
    [Range(0, 100)] public int refusalTrust = 20;
    [Range(0, 100)] public int initialTrust = 55;
    [Range(0, 100)] public int maximumFreshnessPenalty = 38;
    [Range(0, 100)] public int maximumContamination = 42;
    [Range(0f, 1f)] public float contaminationChance = 0.32f;
    [Range(0f, 1f)] public float maximumDiscount = 0.20f;
    [Range(0f, 1f)] public float maximumMarkup = 0.30f;
    [Range(1, 10)] public int trustPerTrade = 3;
    [Range(1, 100)] public int theftTrustLoss = 22;
    [Range(1, 100)] public int alarmTrustLoss = 40;
    [Range(1, 100)] public int batteryCharge = 45;
}
