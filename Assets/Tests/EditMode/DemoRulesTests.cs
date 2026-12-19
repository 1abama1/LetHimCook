using System.Collections.Generic;
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public class DemoRulesTests
{
    private static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(target, args);

    private static object Property(object target, string property) =>
        target.GetType().GetProperty(property).GetValue(target);

    [TestCase("ColdRoom")]
    [TestCase("InspectorAI")]
    public void PlayerSelectorRecognizesInteractionTargets(string component)
    {
        Assert.That(Game("IInteractable").IsAssignableFrom(Game(component)), Is.True, component);
    }

    [Test]
    public void ShiftLedgerSeparatesIncomeCostsAndDays()
    {
        var type = Game("EconomyTransaction");
        var rows = Array.CreateInstance(type, 6);
        void Add(int i, int day, int amount, string kind) =>
            rows.SetValue(Activator.CreateInstance(type, day, amount, Enum.Parse(Game("TransactionType"), kind)), i);
        Add(0, 1, 90, "FoodSale");
        Add(1, 1, 8, "ResourceSale");
        Add(2, 1, -27, "Purchase");
        Add(3, 1, -10, "Fine");
        Add(4, 1, -18, "OperatingExpense");
        Add(5, 2, -20, "Household");
        var calculate = Game("ShiftLedger").GetMethod("Calculate");
        var first = calculate.Invoke(null, new object[] { rows, 1 });
        Assert.That(Property(first, "Net"), Is.EqualTo(43));
        Assert.That(first.GetType().GetField("FoodSales").GetValue(first), Is.EqualTo(90));
        Assert.That(first.GetType().GetField("Fines").GetValue(first), Is.EqualTo(10));
        Assert.That(Property(calculate.Invoke(null, new object[] { rows, 0 }), "Net"), Is.EqualTo(23));
        Assert.That(Property(calculate.Invoke(null, new object[] { rows, 7 }), "Net"), Is.Zero);
    }

    [TestCase("Campaign/Standard", 25f)]
    [TestCase("Campaign/Showcase", 30f)]
    public void ScavengingOnlyBoostsFirstRollOfEachSearch(string path, float chance)
    {
        var config = Resources.Load(path, Game("CampaignConfig"));
        Assert.That(Call(config, "FreshChance", 15, 1, true), Is.EqualTo(chance));
        Assert.That(Call(config, "FreshChance", 15, 7, false), Is.EqualTo(9f).Within(0.01f));
        Assert.That(Call(config, "FreshChance", 0, 1, true), Is.EqualTo(0f));
    }

    private static int Money(object economy) => (int)Property(economy, "Money");

    private static object Ingredient(string name, int rot = 0, int process = 0, int contamination = 0)
    {
        var ingredient = ScriptableObject.CreateInstance(Game("IngredientData"));
        var type = ingredient.GetType();
        type.GetField("ingredientName").SetValue(ingredient, name);
        type.GetField("rotLevel").SetValue(ingredient, rot);
        type.GetField("initialContamination").SetValue(ingredient, contamination);
        type.GetField("requiredProcess").SetValue(ingredient, Enum.ToObject(Game("IngredientData+ProcessType"), process));
        return ingredient;
    }

    private static object Portion(object ingredient, int processed = 0, int source = 0)
    {
        var type = Game("IngredientPortion");
        var result = Activator.CreateInstance(type, ingredient, Enum.ToObject(Game("IngredientSource"), source));
        type.GetField("processed").SetValue(result, Enum.ToObject(Game("IngredientData+ProcessType"), processed));
        return result;
    }

    private static Array Contents(params object[] items)
    {
        Array portions = Array.CreateInstance(Game("IngredientPortion"), items.Length);
        for (int i = 0; i < items.Length; i++) portions.SetValue(items[i], i);
        return portions;
    }

    [TestCase("Campaign/Showcase")]
    [TestCase("Campaign/Standard")]
    public void CorboModelResolvesToAnInstantiableRootGameObject(string resourcePath)
    {
        var config = Resources.Load(resourcePath, Game("CampaignConfig"));
        Assert.That(config, Is.Not.Null);
        var model = Property(config, "InspectorModel") as GameObject;
        Assert.That(model, Is.Not.Null);
        Assert.That(AssetDatabase.IsMainAsset(model), Is.True);

        var host = new GameObject("Corbo preview host");
        try
        {
            var clone = Object.Instantiate(model, host.transform);
            Assert.That(clone.GetComponentInChildren<Renderer>(true), Is.Not.Null);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void RecipeRequiresExactQuantitiesAndProcessing()
    {
        var recipe = ScriptableObject.CreateInstance(Game("RecipeData"));
        var bun = (Object)Ingredient("Bun");
        var patty = (Object)Ingredient("Patty", process: 2);
        try
        {
            var required = recipe.GetType().GetField("requiredIngredientNames");
            required.SetValue(recipe, new[] { "Bun", "Patty" });
            var matches = Game("RecipeManager").GetMethod("Matches");
            Assert.That(matches.Invoke(null, new object[] { recipe, Contents(Portion(bun), Portion(patty)) }), Is.False);
            Assert.That(matches.Invoke(null, new object[] { recipe, Contents(Portion(bun), Portion(patty, 2)) }), Is.True);
            required.SetValue(recipe, new[] { "Bun", "Bun" });
            Assert.That(matches.Invoke(null, new object[] { recipe, Contents(Portion(bun), Portion(patty, 2)) }), Is.False);
            Assert.That(matches.Invoke(null, new object[] { recipe, Contents(Portion(bun), Portion(bun)) }), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(bun);
            Object.DestroyImmediate(patty);
            Object.DestroyImmediate(recipe);
        }
    }

    [Test]
    public void CurrencyRejectsInvalidPurchasesAndDebtSettlesExactlyOnce()
    {
        var host = new GameObject("Economy under test");
        var ingredient = (Object)Ingredient("Tomato");
        try
        {
            var economy = host.AddComponent(Game("PlayerEconomy"));
            Call(economy, "Awake");
            int starting = Money(economy);
            Assert.That(Call(economy, "SpendMoney", -10), Is.False);
            Assert.That(Call(economy, "BuyIngredient", ingredient, -1, 10), Is.False);
            Assert.That(Call(economy, "BuyIngredient", ingredient, 2, 0), Is.False);
            Assert.That(Call(economy, "BuyIngredient", ingredient, int.MaxValue, int.MaxValue), Is.False);
            Assert.That(Call(economy, "BuyIngredient", null, 1, 10), Is.False);
            Assert.That(Money(economy), Is.EqualTo(starting));
            Assert.That(Call(economy, "BuyIngredient", ingredient, 2, 10), Is.True);
            Assert.That(Call(economy, "GetIngredientCount", ingredient), Is.EqualTo(2));
            Assert.That(Money(economy), Is.EqualTo(starting - 20));
            Assert.That(Call(economy, "SettleDebt"), Is.False);
            Call(economy, "EarnMoney", 3000 - Money(economy));
            Assert.That(Call(economy, "SettleDebt"), Is.True);
            Assert.That(Money(economy), Is.Zero);
            Assert.That(Call(economy, "SettleDebt"), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(ingredient);
        }
    }

    [Test]
    public void ConfiscationKeepsPreviouslyOwnedRiskyFoodAndAgeKeepsDefinitionImmutable()
    {
        var host = new GameObject("Economy under test");
        var ingredient = (Object)Ingredient("Patty", 70, 2, 30);
        try
        {
            var economy = host.AddComponent(Game("PlayerEconomy"));
            Call(economy, "Awake");
            economy.GetType().GetMethod("AddIngredient", new[] { ingredient.GetType() }).Invoke(economy, new object[] { ingredient });
            Call(economy, "AddScavengedIngredient", ingredient);
            Assert.That(Call(economy, "GetIngredientCount", ingredient), Is.EqualTo(2));
            Call(economy, "LoseAllNightResources");
            Assert.That(Call(economy, "GetIngredientCount", ingredient), Is.EqualTo(1));

            var inventory = (IList)economy.GetType().GetField("inventory").GetValue(economy);
            var stack = inventory[inventory.Count - 1];
            int before = (int)Game("IngredientPortion").GetField("freshness").GetValue(Property(stack, "Portion"));
            Call(economy, "AgeInventory");
            int after = (int)Game("IngredientPortion").GetField("freshness").GetValue(Property(stack, "Portion"));
            Assert.That(after, Is.LessThan(before));
            Assert.That(ingredient.GetType().GetField("rotLevel").GetValue(ingredient), Is.EqualTo(70));

            var take = economy.GetType().GetMethod("TryTakeIngredient");
            object[] arguments = { stack, null };
            Assert.That(take.Invoke(economy, arguments), Is.True);
            Assert.That(Call(economy, "GetIngredientCount", ingredient), Is.Zero);
            economy.GetType().GetMethod("AddIngredient", new[] { Game("IngredientPortion") }).Invoke(economy, new[] { arguments[1] });
            Assert.That(Call(economy, "GetIngredientCount", ingredient), Is.EqualTo(1));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(ingredient);
        }
    }

    [Test]
    public void ContaminationAffectsQualityIndependentlyOfFreshness()
    {
        var recipe = ScriptableObject.CreateInstance(Game("RecipeData"));
        var uncontaminated = (Object)Ingredient("Tomato", 5);
        var contaminated = (Object)Ingredient("Tomato", 5, contamination: 70);
        try
        {
            var evaluate = Game("RecipeManager").GetMethod("Evaluate");
            object clean = evaluate.Invoke(null, new object[] { recipe, Contents(Portion(uncontaminated)) });
            object risky = evaluate.Invoke(null, new object[] { recipe, Contents(Portion(contaminated)) });
            var resultType = clean.GetType();
            Assert.That(resultType.GetField("SicknessRisk").GetValue(clean), Is.EqualTo(0f));
            Assert.That(resultType.GetField("SicknessRisk").GetValue(risky), Is.GreaterThan(0.6f));
            Assert.That(resultType.GetField("Payment").GetValue(risky), Is.LessThan(resultType.GetField("Payment").GetValue(clean)));
        }
        finally
        {
            Object.DestroyImmediate(recipe);
            Object.DestroyImmediate(uncontaminated);
            Object.DestroyImmediate(contaminated);
        }
    }

    [TestCase(2999, false, 2999)]
    [TestCase(3000, true, 0)]
    [TestCase(3500, true, 500)]
    public void DebtSettlementRespectsTheExactThreshold(int cash, bool canPay, int expectedBalance)
    {
        var host = new GameObject("Debt threshold");
        try
        {
            var economy = host.AddComponent(Game("PlayerEconomy"));
            Call(economy, "Awake");
            Call(economy, "EarnMoney", cash - Money(economy));
            Assert.That(Call(economy, "SettleDebt"), Is.EqualTo(canPay));
            Assert.That(Money(economy), Is.EqualTo(expectedBalance));
            Assert.That(Call(economy, "SettleDebt"), Is.False);
        }
        finally { Object.DestroyImmediate(host); }
    }

    [TestCase(0f, 1)]
    [TestCase(20f, 2)]
    [TestCase(40f, 3)]
    [TestCase(65f, 4)]
    [TestCase(85f, 5)]
    public void HeatUsesConfiguredWantedThresholds(float heat, int expected)
    {
        var config = ScriptableObject.CreateInstance(Game("CampaignConfig"));
        try { Assert.That(Call(config, "WantedLevel", heat), Is.EqualTo(expected)); }
        finally { Object.DestroyImmediate(config); }
    }

    [Test]
    public void PauseRemainsOwnedUntilTheLastOverlayCloses()
    {
        var a = new GameObject("Overlay 1");
        var b = new GameObject("Overlay 2");
        var modal = Game("ModalPause");
        try
        {
            modal.GetMethod("Acquire").Invoke(null, new object[] { a });
            modal.GetMethod("Acquire").Invoke(null, new object[] { b });
            modal.GetMethod("Release").Invoke(null, new object[] { a });
            Assert.That(Time.timeScale, Is.Zero);
            modal.GetMethod("Release").Invoke(null, new object[] { b });
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
        finally
        {
            modal.GetMethod("Reset").Invoke(null, null);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }

    [TestCase(60f, 1f, false)]
    [TestCase(60.1f, 1f, true)]
    [TestCase(100f, 0f, false)]
    public void ApparitionRequiresBothGuiltAndEnabledEffects(float guilt, float intensity, bool expected)
    {
        Assert.That(Game("ParanoiaPresentation").GetMethod("CanManifest").Invoke(null, new object[] { guilt, intensity }), Is.EqualTo(expected));
    }

    [TestCase(3, 9, 0f, false)]
    [TestCase(4, 3, 0f, false)]
    [TestCase(4, 4, 0.5f, true)]
    [TestCase(5, 0, 1f, true)]
    [TestCase(6, 5, 0.9f, false)]
    [TestCase(7, 9, 0f, false)]
    public void CorboSchedule(int day, int sick, float roll, bool expected)
    {
        Assert.That(Game("InspectorAI").GetMethod("ShouldVisit").Invoke(null, new object[] { day, sick, roll }), Is.EqualTo(expected));
    }

    [Test]
    public void GroceryMoneyIsCappedAndCannotBeCollectedTwice()
    {
        var root = new GameObject("Household");
        try
        {
            var wallet = root.AddComponent(Game("PlayerEconomy"));
            Call(wallet, "Awake");
            Assert.That(Call(wallet,"PayHousehold", 2), Is.Zero);
            Assert.That(Call(wallet,"PayHousehold", 3), Is.EqualTo(40));
            Assert.That(Call(wallet,"PayHousehold", 3), Is.Zero);
            Call(wallet, "SpendMoney", 55);
            Assert.That(Call(wallet,"PayHousehold", 6), Is.EqualTo(5));
            Assert.That(Money(wallet), Is.Zero);
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void ReserveRaguRequiresHeatAndPreservesSourceRisk()
    {
        object Stock(string path) => Resources.Load(path, Game("IngredientData"));
        var recipe = AssetDatabase.LoadAssetAtPath("Assets/Recipes/Recipe_Ragu.asset", Game("RecipeData"));
        var pasta = Portion(Stock("Ingredients/Ing_Pasta"), 3);
        var sauce = Portion(Stock("Ingredients/Ing_Passata"), 3);
        var reserve = Stock("Campaign/SealedBatch");
        var match = Game("RecipeManager").GetMethod("Matches");
        Assert.That(match.Invoke(null, new object[] { recipe, Contents(pasta,sauce,Portion(reserve,0,3)) }), Is.False);
        var cooked = Contents(pasta,sauce,Portion(reserve,2,3));
        Assert.That(match.Invoke(null, new object[] { recipe, cooked }), Is.True);
        var result = Game("RecipeManager").GetMethod("Evaluate").Invoke(null,new object[] { recipe,cooked });
        Assert.That(result.GetType().GetField("SicknessRisk").GetValue(result),Is.EqualTo(0.2f).Within(0.001f));
        Assert.That(result.GetType().GetField("Unsafe").GetValue(result),Is.True);
    }
    [Test]
    public void InventoryRejectsInvalidPortionsAndOverflowWithoutLosingStock()
    {
        var host = new GameObject("Storage");
        var food = (Object)Ingredient("Pasta");
        try
        {
            var wallet = host.AddComponent(Game("PlayerEconomy"));
            var portion = Portion(food);
            Assert.That(Call(wallet, "TryStore", Activator.CreateInstance(Game("IngredientPortion"))), Is.False);
            Assert.That(Call(wallet, "TryStore", portion), Is.True);
            var inventory = (IList)Game("PlayerEconomy").GetField("inventory").GetValue(wallet);
            var stack = inventory[inventory.Count - 1];
            var amount = stack.GetType().GetField("amount");
            amount.SetValue(stack, int.MaxValue);
            Assert.That(Call(wallet, "TryStore", portion), Is.False);
            Assert.That(amount.GetValue(stack), Is.EqualTo(int.MaxValue));
            portion.GetType().GetField("ruined").SetValue(portion, true);
            int count = inventory.Count;
            Assert.That(Call(wallet, "TryStore", portion), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(count));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(food);
        }
    }

    [TestCase(49, false)]
    [TestCase(50, true)]
    [TestCase(51, true)]
    public void BribeRequiresTheWholeAmount(int balance, bool paid)
    {
        var host = new GameObject("Wallet");
        try
        {
            var wallet = host.AddComponent(Game("PlayerEconomy"));
            Game("PlayerEconomy").GetField("_money", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(wallet, balance);
            Assert.That(Call(wallet, "ApplyBribeCost", 50), Is.EqualTo(paid));
            Assert.That(Money(wallet), Is.EqualTo(paid ? balance - 50 : balance));
        }
        finally { Object.DestroyImmediate(host); }
    }
    [Test]
    public void EveryStockAndRecipeModelHasItsOwnMenuIcon()
    {
        var ingredientType = Game("IngredientData");
        var stock = new List<Object>(Resources.LoadAll("Ingredients", ingredientType))
        {
            Resources.Load("Campaign/SealedBatch", ingredientType)
        };
        Assert.That(stock, Has.Count.EqualTo(12));
        foreach (var item in stock)
        {
            Assert.That(item, Is.Not.Null);
            CheckIcon(item, "sprite", "modelPrefab");
        }

        string[] recipeIds = AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/Recipes" });
        Assert.That(recipeIds, Has.Length.EqualTo(6));
        foreach (var id in recipeIds)
        {
            var recipe = AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(id), Game("RecipeData"));
            CheckIcon(recipe, "icon", "platedModel");
        }

        static void CheckIcon(Object asset, string spriteName, string modelName)
        {
            var type = asset.GetType();
            var model = (GameObject)type.GetField(modelName).GetValue(asset);
            var sprite = (Sprite)type.GetField(spriteName).GetValue(asset);
            Assert.That(model, Is.Not.Null, asset.name);
            Assert.That(sprite, Is.Not.Null, asset.name);
            Assert.That(sprite.texture.name, Is.EqualTo("T_Model_" + asset.name), asset.name);
            Assert.That(sprite.texture.width, Is.EqualTo(96), asset.name);
            Assert.That(sprite.texture.height, Is.EqualTo(96), asset.name);
            Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), asset.name);
        }
    }

    [Test]
    public void UndercookedPattyCannotBeCombinedWithBunOnPlate()
    {
        var host = new GameObject("Plate under test");
        var bun = (Object)Ingredient("Bun");
        var patty = (Object)Ingredient("Patty", process: 2);
        try
        {
            var plate = host.AddComponent(Game("Plate"));
            Assert.That(Call(plate, "TryAddIngredient", Portion(patty)), Is.False, "Empty plate rejects raw patty");
            Assert.That(Call(plate, "TryAddIngredient", Portion(bun)), Is.True, "Plate accepts bun");
            Assert.That(Call(plate, "TryAddIngredient", Portion(patty)), Is.False, "Bun plate rejects undercooked patty");
            Assert.That(((ICollection)Property(plate, "Contents")).Count, Is.EqualTo(1));
            Assert.That(Call(plate, "TryAddIngredient", Portion(patty, 2)), Is.True, "Bun plate accepts fried patty");
            Assert.That(((ICollection)Property(plate, "Contents")).Count, Is.EqualTo(2));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(bun);
            Object.DestroyImmediate(patty);
        }
    }

    [TestCase(1, 5, "Normal")]
    [TestCase(2, 5, "Normal")]
    [TestCase(3, 10, "Normal")]
    [TestCase(1, 1, "Normal")]
    [TestCase(2, 2, "Impatient")]
    [TestCase(2, 3, "Loyal")]
    [TestCase(2, 4, "Demanding")]
    [TestCase(4, 5, "StoryRelated")]
    [TestCase(7, 15, "StoryRelated")]
    public void CustomerProfilesKeepStoryGuestsOutOfDaysOneThroughThree(int day, long sequence, string expected)
    {
        var method = Game("ClientSpawner").GetMethod("SelectProfile", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var profile = method.Invoke(null, new object[] { day, sequence });
        Assert.That(profile.ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void InspectorRecordFindingCountsUniqueMajorViolationsOnce()
    {
        var host = new GameObject("Inspector under test");
        host.SetActive(false);
        try
        {
            var inspectorType = Game("InspectorAI");
            var inspector = host.AddComponent(inspectorType);
            var record = inspectorType.GetMethod("RecordFinding", BindingFlags.Instance | BindingFlags.NonPublic);
            var majorField = inspectorType.GetField("_majorFindings", BindingFlags.Instance | BindingFlags.NonPublic);
            var findingsField = inspectorType.GetField("_findings", BindingFlags.Instance | BindingFlags.NonPublic);

            record.Invoke(inspector, new object[] { "Burnt food abandoned on Frying Pan", true, "pan-1" });
            record.Invoke(inspector, new object[] { "Burnt food abandoned on Frying Pan", true, "pan-1" });
            Assert.That(majorField.GetValue(inspector), Is.EqualTo(1));
            Assert.That(((ICollection)findingsField.GetValue(inspector)).Count, Is.EqualTo(1));

            record.Invoke(inspector, new object[] { "Customer complaint at serving window", true, null });
            record.Invoke(inspector, new object[] { "Customer complaint at serving window (#2)", true, null });
            Assert.That(majorField.GetValue(inspector), Is.EqualTo(3));
            Assert.That(((ICollection)findingsField.GetValue(inspector)).Count, Is.EqualTo(3));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void StoryRemarksDoNotRevealLockedEvents()
    {
        var method = Game("ClientNPC").GetMethod("SelectStoryRemark", BindingFlags.Static | BindingFlags.NonPublic);
        for (long id = 0; id < 12; id++)
        {
            string line = (string)method.Invoke(null, new object[] { id });
            Assert.That(line, Does.Not.Contain("Vincenzo"), $"order {id} leaked Vincenzo");
            Assert.That(line, Does.Not.Contain("ragù meat"), $"order {id} leaked ragu meat");
        }
    }

    [Test]
    public void ModalPauseRecoversWhenOwnerIsDestroyedWithoutRelease()
    {
        var modal = Game("ModalPause");
        var owner = new GameObject("Transient modal owner");
        try
        {
            modal.GetMethod("Reset").Invoke(null, null);
            modal.GetMethod("Acquire").Invoke(null, new object[] { owner });
            Assert.That(Time.timeScale, Is.Zero);
            Object.DestroyImmediate(owner);
            Assert.That((bool)modal.GetProperty("IsPaused").GetValue(null), Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
        finally
        {
            if (owner != null) Object.DestroyImmediate(owner);
            modal.GetMethod("Reset").Invoke(null, null);
        }
    }
}
