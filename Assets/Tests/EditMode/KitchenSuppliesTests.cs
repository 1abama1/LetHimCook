using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

public class KitchenSuppliesTests
{
    private static Type Game(string type) => Type.GetType(type + ", Assembly-CSharp", true);

    private static object Supplies(string method, params object[] args) =>
        Game("KitchenSupplies").GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(null, args);

    [TestCase(0)]
    [TestCase(-8675309)]
    [TestCase(int.MinValue)]
    public void MarketOffersAreRepeatableAndOnlyDiscountMidweekStaples(int seed)
    {
        var pantry = ScriptableObject.CreateInstance(Game("IngredientData"));
        var bakery = ScriptableObject.CreateInstance(Game("IngredientData"));
        var other = ScriptableObject.CreateInstance(Game("IngredientData"));
        var fields = pantry.GetType();
        fields.GetField("ingredientName").SetValue(pantry, "Passata");
        fields.GetField("ingredientName").SetValue(bakery, "Bun");
        fields.GetField("ingredientName").SetValue(other, "Tomato");
        fields.GetField("marketPrice").SetValue(pantry, 7);
        fields.GetField("marketPrice").SetValue(bakery, 2);
        fields.GetField("marketPrice").SetValue(other, 5);
        try
        {
            Supplies("Restore", seed, false);
            var notices = new string[7];
            int specials = 0;
            for (int day = 1; day <= 7; day++)
            {
                string notice = (string)Supplies("MarketNotice", day);
                notices[day - 1] = notice;
                bool fromBakery = notice.StartsWith("Bakery", StringComparison.Ordinal);
                bool fromPantry = notice.StartsWith("Pantry", StringComparison.Ordinal);
                if (fromBakery || fromPantry)
                {
                    Assert.That(day, Is.InRange(2, 6));
                    specials++;
                }
                Assert.That(Supplies("UnitPrice", pantry, day), Is.EqualTo(fromPantry ? 6 : 7));
                Assert.That(Supplies("UnitPrice", bakery, day), Is.EqualTo(fromBakery ? 1 : 2));
                Assert.That(Supplies("UnitPrice", other, day), Is.EqualTo(5));
                fields.GetField("marketPrice").SetValue(bakery, 1);
                Assert.That(Supplies("UnitPrice", bakery, day), Is.EqualTo(1));
                fields.GetField("marketPrice").SetValue(bakery, 2);
            }
            Assert.That(specials, Is.EqualTo(2));
            Supplies("Restore", seed, true);
            for (int day = 1; day <= 7; day++)
                Assert.That(Supplies("MarketNotice", day), Is.EqualTo(notices[day - 1]));
        }
        finally
        {
            Supplies("Restore", 0, false);
            Object.DestroyImmediate(pantry);
            Object.DestroyImmediate(bakery);
            Object.DestroyImmediate(other);
        }
    }

    [Test]
    public void SharpeningDebitsPurchaseOnceAndRestorePreservesTheEffect()
    {
        var host = new GameObject("Economy fixture");
        host.SetActive(false);
        var economyType = Game("PlayerEconomy");
        var economy = host.AddComponent(economyType);
        var wallet = economyType.GetField("_money", BindingFlags.Instance | BindingFlags.NonPublic);
        var changed = (UnityEvent<int>)economyType.GetField("onMoneyChanged").GetValue(economy);
        try
        {
            Supplies("Restore", 133, false);
            Assert.That(Supplies("ChopDuration", 4f), Is.EqualTo(4f));
            wallet.SetValue(economy, 27);
            Assert.That(Supplies("TrySharpen", economy, 2), Is.False);
            wallet.SetValue(economy, 65);
            Assert.That(Supplies("TrySharpen", economy, 1), Is.False);
            Assert.That(Supplies("TrySharpen", economy, 7), Is.False);
            bool? retry = null;
            changed.AddListener(_ => retry = (bool)Supplies("TrySharpen", economy, 2));
            Assert.That(Supplies("TrySharpen", economy, 2), Is.True);
            Assert.That(retry, Is.False);
            Assert.That(Supplies("TrySharpen", economy, 3), Is.False);
            Assert.That(economyType.GetProperty("Money").GetValue(economy), Is.EqualTo(37));
            var transactions = (IList)economyType.GetProperty("Transactions").GetValue(economy);
            Assert.That(transactions.Count, Is.EqualTo(1));
            object purchase = transactions[0];
            Assert.That(purchase.GetType().GetField("Type").GetValue(purchase).ToString(), Is.EqualTo("Purchase"));
            Assert.That(purchase.GetType().GetField("Amount").GetValue(purchase), Is.EqualTo(-28));
            Assert.That(Supplies("ChopDuration", 4f), Is.EqualTo(3.2f).Within(0.001f));
            Supplies("Reset");
            Assert.That(Supplies("ChopDuration", 4f), Is.EqualTo(4f));
            Supplies("Restore", 133, true);
            Assert.That(Supplies("ChopDuration", 4f), Is.EqualTo(3.2f).Within(0.001f));
        }
        finally
        {
            Supplies("Restore", 0, false);
            Object.DestroyImmediate(host);
        }
    }
}
