using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

// Sensitivity study only. Production prices and risk are evaluated against
// a fixed-throughput order stream, not a simulated walking or queue policy.
public static class CampaignStudy
{
    [MenuItem("Tools/Let Him Cook/Run cash sensitivity study")]
    public static void Run()
    {
        var config = CampaignConfig.Active;
        var menu = new[] {"Burger", "Salad", "Vodka", "Pasta", "Salsa", "Ragu"}
            .Select(id => AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Recipes/Recipe_" + id + ".asset")).ToArray();
        using var log = new StreamWriter("Logs/balance.csv");
        log.WriteLine("orders_per_day,route,p10,median,p90,paid_of_1000");
        for (int orders = 3; orders <= 5; orders++)
        foreach (string route in new[] {"market", "hybrid", "reserve"})
        {
            var results = new List<int>();
            for (int seed = 1; seed <= 1000; seed++)
            {
                var random = new Random(seed);
                int cash = config.StartingMoney, reserve = 4, sequence = 0;
                float reputation = config.StartingReputation;
                var stock = config.StartingInventory.ToDictionary(d => d.ingredientName, d => config.StarterStockPerIngredient);
                for (int day = 1; day <= 7; day++)
                {
                    var daily = menu.Where(r => r.firstDay <= day).ToArray();
                    if (day == 3 || day == 6) cash = Math.Max(0, cash - config.GroceryAllowance);
                    if (route != "market")
                    {
                        if (random.NextDouble() < 0.15) cash = Math.Max(0, cash - config.ArrestFine);
                        else cash += random.Next(3) * config.JunkSalePrice;
                    }
                    int count = orders + (random.Next(10) switch { 0 => -1, 1 => 1, _ => 0 });
                    bool ground = false;
                    for (int ticket = 0; ticket < count; ticket++)
                    {
                        var recipe = daily[sequence++ % daily.Length];
                        var portions = new List<IngredientPortion>();
                        bool special = false;
                        foreach (string name in recipe.requiredIngredientNames)
                        {
                            var item = config.StartingInventory.First(d => d.ingredientName == name);
                            bool use = day >= 4 && !ground && name == "Patty" && reserve > 0 &&
                                (route == "reserve" || route == "hybrid" && random.Next(2) == 0);
                            if (use) { item = config.StoryIngredient; ground = special = true; reserve--; }
                            var portion = new IngredientPortion(item, use ? IngredientSource.Story : IngredientSource.Shop);
                            int freshness = portion.freshness - (day - 1) * item.dailyFreshnessLoss;
                            if (!use && stock[name] > 0 && freshness >= 50)
                            {
                                stock[name]--;
                                portion.freshness = freshness;
                            }
                            else if (!use) cash -= item.MarketPrice;
                            portion.processed = item.requiredProcess;
                            portions.Add(portion);
                        }
                        var meal = RecipeManager.Evaluate(recipe, portions);
                        bool sick = random.NextDouble() < meal.SicknessRisk;
                        if (!sick) cash += RecipeManager.Quote(recipe.basePayment, meal.Unsafe, special, reputation);
                        reputation = Math.Clamp(reputation + (sick ? -13 : meal.Unsafe ? -5 : 4), 0, 100);
                    }
                    cash = Math.Max(0, cash - config.OperatingExpense);
                }
                results.Add(cash);
            }
            results.Sort();
            log.WriteLine($"{orders},{route},{results[100]},{results[500]},{results[900]},{results.Count(n => n >= config.TotalDebt)}");
        }
    }
}