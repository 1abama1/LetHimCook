using System;
using UnityEngine;

public static class KitchenSupplies
{
    internal const int SharpeningPrice = 28;
    internal const int ChopTimeReduction = 20;

    public static int Seed { get; private set; }
    public static bool SharpenedKnife { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearStatic() => Restore(0, false);

    public static void Reset() => Restore(Guid.NewGuid().GetHashCode(), false);

    public static void Restore(int seed, bool sharpenedKnife)
    {
        Seed = seed;
        SharpenedKnife = sharpenedKnife;
    }

    internal static bool CanSharpen(PlayerEconomy economy, int day) =>
        day is >= 2 and <= 6 && !SharpenedKnife &&
        economy != null && economy.Money >= SharpeningPrice;

    internal static bool TrySharpen(PlayerEconomy economy, int day) =>
        CanSharpen(economy, day) &&
        economy.TryBuyConsumable(SharpeningPrice, () => SharpenedKnife = true);

    internal static float ChopDuration(float seconds) =>
        SharpenedKnife ? seconds * (1f - ChopTimeReduction / 100f) : seconds;

    private enum MorningOffer { None, Bakery, Pantry }

    private static MorningOffer OfferFor(int day)
    {
        uint order = unchecked((uint)Seed * 2654435761u);
        int early = 2 + (int)(order % 2);
        int late = 4 + (int)((order >> 16) % 3);
        if (day == early) return MorningOffer.Bakery;
        if (day == late) return MorningOffer.Pantry;
        return MorningOffer.None;
    }

    internal static string MarketNotice(int day) => OfferFor(day) switch
    {
        MorningOffer.Bakery => "Bakery delivery   /   Buns $1 off today",
        MorningOffer.Pantry => "Pantry delivery   /   Pasta and passata $1 off today",
        _ => "Only usable ingredients are sold here."
    };

    internal static int UnitPrice(IngredientData ingredient, int day)
    {
        bool discounted = OfferFor(day) switch
        {
            MorningOffer.Bakery => ingredient.ingredientName == "Bun",
            MorningOffer.Pantry => ingredient.ingredientName is "Pasta" or "Passata",
            _ => false
        };
        return discounted ? Mathf.Max(1, ingredient.MarketPrice - 1) : ingredient.MarketPrice;
    }
}
