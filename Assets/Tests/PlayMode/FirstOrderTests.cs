using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public partial class DemoSceneTests
{
    static Transform GuideTarget()
    {
        var arrows = Object.FindObjectsByType(Game("TutorialPointer"), FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.That(arrows, Has.Length.EqualTo(1));
        return (Transform)Read(arrows[0], "Target");
    }

    [UnityTest]
    public IEnumerator FirstOrderFollowsThePlateAndCurrentCustomer()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var spawner = Find("ClientSpawner");
        yield return WaitUntil(() => Read(spawner, "WindowCustomer") != null, "First order", 35f);
        yield return null;
        var dispenser = Find("PlateDispenser");
        Assert.That(GuideTarget(), Is.SameAs(Read(dispenser, "InteractionAnchor")));
        CaptureFrame(Camera.main, GameObject.Find("Debt HUD").GetComponent<Canvas>(), "first-order", 1280, 720);

        var player = Find("PlayerController");
        var plate = EquipFromDispenser(player);
        yield return null;
        var counter = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None)
            .Single(item => (Transform)Read(item, "InteractionAnchor") == GuideTarget());
        Call(counter, "Interact", player);
        yield return null;
        Assert.That(GuideTarget(), Is.SameAs(Read(Find("IngredientCabinet"), "InteractionAnchor")));

        var recipe = Read(Read(spawner, "WindowCustomer"), "WantedRecipe");
        var names = (string[])Field(recipe, "requiredIngredientNames");
        var other = ((IList)Field(Find("RecipeManager"), "allRecipes")).Cast<object>()
            .SelectMany(dish => (string[])Field(dish, "requiredIngredientNames"))
            .First(name => !names.Contains(name));
        foreach (var name in names.Skip(1).Prepend(other))
            Assert.That(Call(plate, "TryAddIngredient", Portion(name, true)), Is.True);
        Call(counter, "Interact", player);
        yield return null;
        var window = (Transform)Read(Find("DeliveryCounter"), "InteractionAnchor");
        Assert.That(GuideTarget(), Is.Not.SameAs(window), "Incorrect dish with the right portion count");

        Call(plate, "Clear");
        foreach (var name in names)
            Assert.That(Call(plate, "TryAddIngredient", Portion(name, true)), Is.True);
        yield return null;
        Assert.That(GuideTarget(), Is.SameAs(window));
        Call(spawner, "ClearQueue");
        yield return null;
        Assert.That(GuideTarget(), Is.Not.SameAs(window), "The last customer has left");
    }

    [UnityTest]
    public IEnumerator FirstOrderRecognizesAPlateTakenFromTheCounter()
    {
        yield return EnterCampaign();
        yield return ReachService();
        var player = Find("PlayerController");
        var counters = Object.FindObjectsByType(Game("Countertop"), FindObjectsSortMode.None);
        var source = counters.First(item => (Object)Field(item, "storedPlate") != null);
        Call(source, "Interact", player);
        yield return null;
        Assert.That((Object)Read(player, "HeldPlate"), Is.Not.Null);
        var destination = counters.Single(item => (Transform)Read(item, "InteractionAnchor") == GuideTarget());
        Call(destination, "Interact", player);
        yield return WaitUntil(() => Read(Find("ClientSpawner"), "WindowCustomer") != null, "First customer", 35f);
        yield return null;
        Assert.That(GuideTarget(), Is.SameAs(Read(Find("IngredientCabinet"), "InteractionAnchor")));
    }

    [UnityTest]
    public IEnumerator FirstOrderSkipDoesNotCarryIntoANewCampaign()
    {
        yield return EnterCampaign(skipTutorial: true);
        Assert.That(Read(Find("StoryManager"), "TutorialActive"), Is.False);
        yield return ReachService();
        yield return null;
        Assert.That(Find("TutorialPointer"), Is.Null);
        yield return EnterCampaign();
        Assert.That(Read(Find("StoryManager"), "TutorialActive"), Is.True);
        yield return ReachService();
        yield return null;
        Assert.That(GuideTarget(), Is.SameAs(Read(Find("PlateDispenser"), "InteractionAnchor")));
    }
}
