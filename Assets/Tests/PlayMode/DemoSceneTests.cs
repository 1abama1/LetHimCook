using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class DemoSceneTests
{
    static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static object Read(object target, string property) => target.GetType().GetProperty(property).GetValue(target);
    static object Field(object target, string name) => target.GetType().GetField(name).GetValue(target);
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

    static Button TopButtonAt(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        return hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Button>() : null;
    }

    static IEnumerator EnterCampaign()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        var menu = Find("MainMenuUI");
        Assert.That(menu, Is.Not.Null);
        var play = (Button)menu.GetType().GetField("playButton").GetValue(menu);
        yield return WaitUntil(() => TopButtonAt(play) == play, "New Game receives pointer clicks");
        Click(play);
        yield return WaitUntil(() => Manager != null && ButtonNamed("Continue") != null, "Prologue button");
        var continueButton = ButtonNamed("Continue");
        yield return WaitUntil(() => TopButtonAt(continueButton) == continueButton,
            "The prologue receives clicks above the gameplay HUD");
        Click(continueButton);
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "The initial night");
    }

    static void Click(Button button) => ExecuteEvents.Execute(button.gameObject,
        new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

    static IEnumerator ReachService(Action onMarket = null)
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
        onMarket?.Invoke();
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
    public IEnumerator GameKeyboardMovesPlayerAndControlsPauseCrouchAndLight()
    {
        var previousSettings = InputSystem.settings;
        var testSettings = Object.Instantiate(previousSettings);
        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        InputSystem.settings = testSettings;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        bool hadPreset = PlayerPrefs.HasKey("StandardCampaign");
        int preset = PlayerPrefs.GetInt("StandardCampaign");
        PlayerPrefs.SetInt("StandardCampaign", 0);
        try
        {
            yield return EnterCampaign();
            var player = (Component)Find("PlayerController");
            var input = player.GetComponent<PlayerInput>();
            input.neverAutoSwitchControlSchemes = true;
            input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
            keyboard.MakeCurrent();
            var origin = player.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
            yield return WaitUntil(() => (bool)Read(player, "IsSprinting"), "Sprint input");
            yield return WaitUntil(() => (float)Read(player, "Stamina") < 0.99f
                && (player.transform.position - origin).sqrMagnitude > 0.001f, "Sprint moves the player and drains stamina");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C, Key.G));
            var flashlight = Find("FlashlightController");
            yield return WaitUntil(() => (bool)Read(player, "IsSneaking") && (bool)Read(flashlight, "IsOn"),
                "Crouch and flashlight keyboard input");
            yield return WaitUntil(() => (float)Read(flashlight, "BatteryPercent") < 0.99f, "Battery drains");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return WaitUntil(() => Time.timeScale == 0f && ButtonNamed("Resume") != null, "Escape pauses");
            float stopped = (float)Field(Manager, "phaseTimer");
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(Field(Manager, "phaseTimer"), Is.EqualTo(stopped));
            Click(ButtonNamed("Resume"));
            yield return WaitUntil(() => Time.timeScale == 1f, "Resume releases the modal");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = previousSettings;
            Object.Destroy(testSettings);
            if (hadPreset) PlayerPrefs.SetInt("StandardCampaign", preset);
            else PlayerPrefs.DeleteKey("StandardCampaign");
        }
    }

    [UnityTest]
    public IEnumerator ThreeWindowOrdersCookAndPayThroughTheRealDeliveryCounter()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var recipes = new HashSet<string>();
        for (int order = 0; order < 3; order++)
            yield return CookAndServeNext(recipes, spawnDuringReaction: order == 0);
        Assert.That(recipes, Is.EquivalentTo(new[] { "Burger", "Salad", "Vodka" }));
        Assert.That(Read(Find("StoryManager"), "CustomersServed"), Is.EqualTo(3));
        Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(62f));
    }

    static IEnumerator CookAndServeNext(HashSet<string> recipes = null, bool spawnDuringReaction = false,
        bool contaminated = false)
    {
        var spawner = Find("ClientSpawner");
        yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "Customer at serving window", 35f);
        var customer = Read(spawner, "WindowCustomer");
        var recipe = Read(customer, "WantedRecipe");
        recipes?.Add((string)Field(recipe, "recipeName"));
        var names = (string[])Field(recipe, "requiredIngredientNames");
        var stationType = Game("CookingStation");
        var plate = Object.FindObjectsByType(Game("Plate"), FindObjectsSortMode.None)
            .FirstOrDefault(p => ((ICollection)Read(p, "Contents")).Count == 0);
        Assert.That(plate, Is.Not.Null);
        var player = Find("PlayerController");
        var economy = Economy;
        var cabinet = Find("IngredientCabinet");
        for (int index = 0; index < names.Length; index++)
        {
            string name = names[index];
            var inventory = (IList)Field(economy, "inventory");
            var stack = inventory.Cast<object>().Where(item => (string)Field(Field(item, "ingredient"), "ingredientName") == name
                && !(bool)Read(Read(item, "Portion"), "IsUnsafe"))
                .OrderByDescending(item => (int)Field(Read(item, "Portion"), "freshness")).FirstOrDefault();
            Assert.That(stack, Is.Not.Null, $"Usable {name} in the cupboard");
            var definition = Field(stack, "ingredient");
            var required = Field(definition, "requiredProcess");
            Call(cabinet, "Interact", player);
            var cupboard = Find("IngredientSelectUI");
            Assert.That(Read(cupboard, "IsOpen"), Is.True);
            Call(cupboard, "OnSelect", stack);
            Assert.That(Read(player, "HeldIngredient"), Is.SameAs(definition));
            if (contaminated && name == "Patty")
            {
                var portion = Read(player, "HeldPortion");
                portion.GetType().GetField("contamination").SetValue(portion, 100);
                player.GetType().GetMethod("GiveIngredient", new[] { Game("IngredientPortion") })
                    .Invoke(player, new[] { portion });
            }
            if (Convert.ToInt32(required) != 0)
            {
                var station = Object.FindObjectsByType(stationType, FindObjectsSortMode.None)
                    .First(item => Equals(Field(item, "stationType"), required));
                Call(station, "Interact", player);
                Assert.That(Read(player, "HeldIngredient"), Is.Null);
                yield return WaitUntil(() => (bool)Read(station, "IsReady"), $"Cooked {name}");
                Call(station, "Interact", player);
            }
            InteractWithPlate(plate, player);
            Assert.That(Read(player, "HeldIngredient") == null, Is.True);
            if (contaminated && index == 0)
            {
                var counter = ((Component)plate).GetComponentInParent(Game("Countertop"));
                Assert.That(counter, Is.Not.Null, "The first plate is on an authored prep counter");
                Call(counter, "Interact", player);
                int balance = (int)Read(economy, "Money");
                Call(Find("DeliveryCounter"), "Interact", player);
                Assert.That(Read(economy, "Money"), Is.EqualTo(balance));
                Assert.That(Read(player, "HeldPlate"), Is.SameAs(plate));
                Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.EqualTo(1));
                Call(counter, "Interact", player);
            }
            yield return null;
        }

        InteractWithPlate(plate, player);
        Assert.That(Read(player, "HeldPlate"), Is.SameAs(plate));
        var delivery = Find("DeliveryCounter");
        int before = (int)Read(economy, "Money");
        Call(delivery, "Interact", player);
        int after = (int)Read(economy, "Money");
        int expectedPayment = contaminated ? 0 : (int)Field(recipe, "basePayment");
        Assert.That(after - before, Is.EqualTo(expectedPayment));
        Assert.That(Read(player, "HeldPlate"), Is.Null);
        Assert.That(((ICollection)Read(plate, "Contents")).Count, Is.Zero);
        if (spawnDuringReaction) Call(spawner, "SpawnClient");
        Call(delivery, "Interact", player);
        Assert.That(Read(economy, "Money"), Is.EqualTo(after));
    }

    static void InteractWithPlate(Object plate, Object player)
    {
        var counter = ((Component)plate).GetComponentInParent(Game("Countertop"));
        Call(counter != null ? counter : plate, "Interact", player);
    }

    [UnityTest]
    public IEnumerator LivePoliceArrestAndNightAmbienceUseActualSceneSystems()
    {
        yield return EnterCampaign();
        int ambience = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .Count(source => source.isPlaying && source.loop && source.clip != null
                && source.clip.name == "outdoorNightAmbienceClip");
        Assert.That(ambience, Is.EqualTo(1), "One copy of the night ambience loop");

        var player = (Component)Find("PlayerController");
        var cop = Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None).OfType<Component>()
            .OrderBy(item => (item.transform.position - player.transform.position).sqrMagnitude).First();
        var points = (Transform[])Field(cop, "patrolPoints");
        var direction = (points[1].position - points[0].position).normalized;
        cop.transform.rotation = Quaternion.LookRotation(direction);
        var body = player.GetComponent<Rigidbody>();
        Vector3 destination = cop.transform.position + direction * 2.6f;
        destination.y = player.transform.position.y;
        body.position = destination;
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();

        yield return WaitUntil(() => (int)Read(Economy, "Money") == 65, "Police vision drove an actual arrest", 14f);
        Assert.That(Read(Manager, "IsTransitioning"), Is.True);
    }

    [UnityTest]
    public IEnumerator CorboPatrolsTheKitchenAndContaminatedServiceHasConsequences()
    {
        yield return EnterCampaign();
        Call(Manager, "DebugSetDay", 3);
        yield return ReachService();
        var inspector = (Component)Find("InspectorAI");
        Assert.That(inspector, Is.Not.Null);
        var initial = inspector.transform.position;
        Assert.That(Vector3.Distance(initial, (Vector3)Field(Manager, "daySpawnPosition")), Is.LessThan(2f));
        Assert.That(inspector.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(0));

        var story = Find("StoryManager");
        float paranoia = (float)Read(story, "Paranoia");
        float reputation = (float)Field(Find("RestaurantReputation"), "reputation");
        yield return CookAndServeNext(contaminated: true);

        Assert.That(Vector3.Distance(initial, inspector.transform.position), Is.GreaterThan(1f));
        Assert.That(Call(story, "HasFlag", "customer_sick"), Is.True);
        Assert.That(Read(story, "Paranoia"), Is.EqualTo(paranoia + 12f));
        Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(reputation - 16f));
        Assert.That((float)Read(inspector, "SuspicionPercent"), Is.GreaterThan(0f));
    }

    [UnityTest]
    public IEnumerator NightLootIsAwardedOnceAndArrestIsChargedOnce()
    {
        yield return EnterCampaign();
        var player = (Component)Find("PlayerController");
        var dumpsters = Object.FindObjectsByType(Game("Dumpster"), FindObjectsSortMode.None).OfType<Component>();
        var dumpster = dumpsters.OrderBy(item => (item.transform.position - player.transform.position).sqrMagnitude).First();
        var body = player.GetComponent<Rigidbody>();
        var bounds = dumpster.GetComponent<Collider>().bounds;
        body.position = new Vector3(bounds.max.x + 0.5f, player.transform.position.y, bounds.center.z);
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return WaitUntil(() => ((string)Read(player, "CurrentPrompt")).Contains("Search dumpster"),
            "Dumpster is reachable via the player's interaction selection");
        var economy = Economy;
        var stock = (IList)economy.GetType().GetField("inventory").GetValue(economy);
        int before = stock.Count;
        Call(player, "TryInteract");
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
    [Timeout(600000)]
    public IEnumerator AssistedSevenDaysEarnAndPayTheDebt() => ResolveCampaign(true);

    static IEnumerator ResolveCampaign(bool paid)
    {
        yield return EnterCampaign();
        var manager = Manager;
        for (int day = 1; day <= 7; day++)
        {
            int start = (int)Read(Economy, "Money");
            var story = Find("StoryManager");
            int served = (int)Read(story, "CustomersServed");
            Assert.That(Read(manager, "Day"), Is.EqualTo(day));
            var forager = (Component)Read(Find("NightManager"), "AlleyForager");
            Assert.That(forager, Is.Not.Null);
            Assert.That(forager.gameObject.activeInHierarchy, Is.EqualTo(day < 4),
                $"The forager's presence on night {day} follows the alley incident");
            yield return ReachService(paid ? Restock : null);
            int afterMarket = (int)Read(Economy, "Money");
            if (paid)
            {
                for (int order = 0; order < 5; order++)
                    yield return CookAndServeNext();
            }
            else if (day == 4)
            {
                var boiler = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None)
                    .Single(station => Field(station, "stationType").ToString() == "Boil");
                Call(boiler, "Interact", Find("PlayerController"));
                yield return WaitUntil(() => (bool)Call(story, "HasFlag", "batch_processed"), "Day 4 batch completion");
                Assert.That(Read(story, "StoryBatchAvailable"), Is.False);
                Assert.That(Call(story, "TryProcessStoryBatch", Economy), Is.False);
            }
            int end = (int)Read(Economy, "Money");
            Debug.Log($"QA Day {day} · Start ${start} · Market ${start - afterMarket} · Shift net ${end - afterMarket} · "
                + $"End ${end} · Served {(int)Read(story, "CustomersServed") - served} · "
                + $"Stock {Read(Economy, "FreshIngredients")}/{Read(Economy, "SpoiledIngredients")} · "
                + $"Reputation {Field(Find("RestaurantReputation"), "reputation")} · Paranoia {Read(story, "Paranoia")}");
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
        int before = (int)Read(Economy, "Money");
        if (paid) Assert.That(before, Is.GreaterThanOrEqualTo(3000), "Funds earned through the shop and delivery counter");
        ButtonNamed("Continue").onClick.Invoke();
        yield return WaitUntil(() => State == "Ending" && ButtonNamed("Btn_PLAY AGAIN") != null, "Ending and restart button");
        Assert.That(Read(Economy, "DebtSettled"), Is.EqualTo(paid));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(before - (paid ? 3000 : 0)));
        Call(manager, "AdvancePhase");
        Assert.That(State, Is.EqualTo("Ending"));
        Assert.That(Read(manager, "Day"), Is.EqualTo(7));
        Click(ButtonNamed("Btn_PLAY AGAIN"));
        yield return WaitUntil(() => Manager != null && State == "Prologue" && ButtonNamed("Continue") != null,
            "Play Again starts a fresh prologue");
        Assert.That(Read(Manager, "Day"), Is.EqualTo(1));
        Assert.That(Read(Economy, "Money"), Is.EqualTo(100));
        Assert.That(Read(Economy, "DebtSettled"), Is.False);
    }

    static void Restock()
    {
        var economy = Economy;
        var shop = Find("ShopUI");
        var definitions = Resources.LoadAll("Ingredients", Game("IngredientData"));
        foreach (var definition in definitions.Where(item => (bool)Read(item, "IsSafe")))
        {
            var inventory = (IList)Field(economy, "inventory");
            int count = inventory.Cast<object>().Where(stack => Field(stack, "ingredient") == definition
                && !(bool)Read(Read(stack, "Portion"), "IsUnsafe")).Sum(stack => (int)Field(stack, "amount"));
            for (int unit = count; unit < 3; unit++)
            {
                int before = (int)Read(economy, "Money");
                Call(shop, "BuyIngredient", definition);
                Assert.That(Read(economy, "Money"), Is.EqualTo(before - 9), $"Market purchase of {definition.name}");
            }
        }
    }
}
