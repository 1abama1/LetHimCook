using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class DemoSceneTests
{
    static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static object Read(object target, string property) => target.GetType().GetProperty(property).GetValue(target);
    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(target, args);

    static Object Find(string type) => Object.FindFirstObjectByType(Game(type));
    static Object Manager => Find("GameManager");
    static string State => Read(Manager, "State").ToString();
    static object Economy => Find("PlayerEconomy");

    static IEnumerator WaitUntil(Func<bool> condition, string expected, float timeout = 12f)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(condition(), Is.True, expected);
    }

    static Button ButtonNamed(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
        .FirstOrDefault(button => button.name == name && button.interactable);

    static IEnumerator EnterCampaign()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = Find("MainMenuUI");
        Assert.That(menu, Is.Not.Null);
        var play = (Button)menu.GetType().GetField("playButton").GetValue(menu);
        play.onClick.Invoke();
        yield return WaitUntil(() => Manager != null && ButtonNamed("Continue") != null, "Prologue button");
        var continueButton = ButtonNamed("Continue");
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)continueButton.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Assert.That(hits.Count, Is.GreaterThan(0), "Prologue button can be pointed at");
        Assert.That(hits[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(continueButton),
            "The prologue receives clicks above the gameplay HUD");
        continueButton.onClick.Invoke();
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "The initial night");
    }

    static IEnumerator ReachService()
    {
        int day = (int)Read(Manager, "Day");
        Call(Manager, "AdvancePhase");
        if (day == 4)
        {
            yield return WaitUntil(() => State == "MorningPreparation" && ButtonNamed("Continue") != null,
                "Day 4 grinder scene");
            var story = Find("StoryManager");
            Assert.That(Read(story, "StoryBatchAvailable"), Is.False, "The batch is locked until the grinder scene");
            ButtonNamed("Continue").onClick.Invoke();
            Assert.That(Read(Manager, "IsWorldAvailable"), Is.False, "Morning remains paused for the market");
        }

        yield return WaitUntil(() => Find("ShopUI") != null && (bool)Read(Find("ShopUI"), "IsShopping"), "Morning market");
        if (day == 4)
            Assert.That(Read(Find("StoryManager"), "StoryBatchAvailable"), Is.True, "The grinder scene unlocks the batch");
        Call(Find("ShopUI"), "OnContinuePressed");
        yield return WaitUntil(() => State == "MorningPreparation" && (bool)Read(Manager, "IsWorldAvailable"), "Preparation");
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => State == "RestaurantOpen" && (bool)Read(Manager, "IsWorldAvailable"), "Restaurant service");
    }

    [UnityTest]
    public IEnumerator NewGameSpawnsPlayerAndResetsOnReturningToMenu()
    {
        yield return EnterCampaign();
        Assert.That(Find("PlayerController"), Is.Not.Null);
        Assert.That(Find("Dumpster"), Is.Not.Null);
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
        Call(Economy, "EarnMoney", 80);
        yield return EnterCampaign();
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator WindowOrderConsumesPlateAndPaysExactlyOnce()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var spawner = Find("ClientSpawner");
        yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "Customer at serving window", 20f);
        var customer = Read(spawner, "WindowCustomer");
        var recipe = Read(customer, "WantedRecipe");
        var names = (string[])recipe.GetType().GetField("requiredIngredientNames").GetValue(recipe);
        var definitions = Resources.LoadAll("Ingredients", Game("IngredientData"));
        var plate = Find("Plate");
        Assert.That(plate, Is.Not.Null);
        var player = Find("PlayerController");
        var economy = Economy;
        foreach (string name in names)
        {
            var definition = definitions.First(item =>
                (string)item.GetType().GetField("ingredientName").GetValue(item) == name
                && (bool)Read(item, "IsSafe"));
            var required = definition.GetType().GetField("requiredProcess").GetValue(definition);
            var portion = Activator.CreateInstance(Game("IngredientPortion"), definition,
                Enum.ToObject(Game("IngredientSource"), 0));
            player.GetType().GetMethod("GiveIngredient", new[] { Game("IngredientPortion") }).Invoke(player, new[] { portion });
            if (Convert.ToInt32(required) == 0)
            {
                Call(plate, "Interact", player);
                continue;
            }

            var station = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None)
                .First(item => Equals(item.GetType().GetField("stationType").GetValue(item), required));
            Call(station, "Interact", player);
            Assert.That(Read(player, "HeldIngredient"), Is.Null);
            yield return WaitUntil(() => (bool)Read(station, "IsReady"), "Cooked item");
            Call(station, "Interact", player);
            Call(plate, "Interact", player);
        }

        var manager = Find("RecipeManager");
        object id = Read(customer, "OrderId");
        int before = (int)Read(economy, "Money");
        Assert.That(Call(manager, "TryServeOrder", customer, id, plate).ToString(), Is.EqualTo("Served"));
        int after = (int)Read(economy, "Money");
        Assert.That(after - before, Is.EqualTo(recipe.GetType().GetField("basePayment").GetValue(recipe)));
        Assert.That(Call(manager, "TryServeOrder", customer, id, plate).ToString(), Is.EqualTo("NoOrder"));
        Assert.That(Read(economy, "Money"), Is.EqualTo(after));
    }

    [UnityTest]
    public IEnumerator NightLootIsAwardedOnceAndArrestIsChargedOnce()
    {
        yield return EnterCampaign();
        var player = (Component)Find("PlayerController");
        var dumpsters = Object.FindObjectsByType(Game("Dumpster"), FindObjectsSortMode.None).OfType<Component>();
        var dumpster = dumpsters.OrderBy(item => (item.transform.position - player.transform.position).sqrMagnitude).First();
        var body = player.GetComponent<Rigidbody>();
        body.position = dumpster.transform.position + Vector3.up;
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
        var economy = Economy;
        var stock = (IList)economy.GetType().GetField("inventory").GetValue(economy);
        int before = stock.Count;
        Call(dumpster, "Interact", player);
        yield return WaitUntil(() => (bool)dumpster.GetType().GetField("alreadySearched").GetValue(dumpster),
            "A completed dumpster search");
        Assert.That(stock.Count, Is.GreaterThan(before));
        int afterSearch = stock.Count;
        Call(dumpster, "Interact", player);
        Assert.That(stock.Count, Is.EqualTo(afterSearch));

        Call(Manager, "TriggerArrest");
        Call(Manager, "TriggerArrest");
        Assert.That(Read(economy, "Money"), Is.EqualTo(65));
        Assert.That(stock.Count, Is.EqualTo(before));
        ButtonNamed("Continue")?.onClick.Invoke();
    }

    [UnityTest]
    public IEnumerator CorboBribeChargesOnlyOnceAndInsufficientFundsPreservesSuspicion()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var inspectorType = Game("InspectorAI");
        var begin = inspectorType.GetMethod("BeginVisits");
        begin.Invoke(null, new object[] { 5 });
        var inspector = Find("InspectorAI");
        Assert.That(inspector, Is.Not.Null);

        var economy = Economy;
        Call(economy, "SpendMoney", 100);
        Call(inspector, "AddSuspicion", 40f);
        Assert.That(Call(inspector, "TryBribe"), Is.False);
        Assert.That(Read(inspector, "SuspicionPercent"), Is.EqualTo(0.4f).Within(0.01f));
        Call(economy, "EarnMoney", 100);
        Assert.That(Call(inspector, "TryBribe"), Is.True);
        Assert.That(Call(inspector, "TryBribe"), Is.False);
        Assert.That(Read(economy, "Money"), Is.EqualTo(60));
    }

    [UnityTest]
    public IEnumerator DaySevenUnpaidCannotStartAnotherNight() => ResolveCampaign(false);

    [UnityTest]
    public IEnumerator DaySevenPaidDeductsExactlyThreeThousand() => ResolveCampaign(true);

    static IEnumerator ResolveCampaign(bool paid)
    {
        yield return EnterCampaign();
        var manager = Manager;
        if (paid) Call(Economy, "EarnMoney", 3000 - (int)Read(Economy, "Money"));
        for (int day = 1; day <= 7; day++)
        {
            Assert.That(Read(manager, "Day"), Is.EqualTo(day));
            var forager = (Component)Read(Find("NightManager"), "AlleyForager");
            Assert.That(forager, Is.Not.Null);
            Assert.That(forager.gameObject.activeInHierarchy, Is.EqualTo(day < 4),
                $"The forager's presence on night {day} follows the alley incident");
            yield return ReachService();
            Call(manager, "AdvancePhase");
            yield return WaitUntil(() => State == "DaySummary" && ButtonNamed("Continue") != null, "Daily summary");
            ButtonNamed("Continue").onClick.Invoke();
            if (day < 7)
            {
                yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Next day's briefing");
                ButtonNamed("Continue").onClick.Invoke();
                yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(manager, "IsWorldAvailable"), "Next night");
            }
        }

        yield return WaitUntil(() => State == "DebtSettlement" && ButtonNamed("Continue") != null, "Señor P. settlement");
        ButtonNamed("Continue").onClick.Invoke();
        yield return WaitUntil(() => State == "Ending" && ButtonNamed("Btn_PLAY AGAIN") != null, "Ending and restart button");
        Assert.That(Read(Economy, "DebtSettled"), Is.EqualTo(paid));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(paid ? 0 : 100));
        Call(manager, "AdvancePhase");
        Assert.That(State, Is.EqualTo("Ending"));
        Assert.That(Read(manager, "Day"), Is.EqualTo(7));
    }
}
