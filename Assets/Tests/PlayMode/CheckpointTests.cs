using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public partial class DemoSceneTests
{
    static string slot;
    static FieldInfo SlotOverride => Game("CampaignSave").GetField("testPath", BindingFlags.NonPublic | BindingFlags.Static);

    [SetUp]
    public void UseTemporarySave()
    {
        slot = Path.Combine(Application.temporaryCachePath, $"campaign-{Guid.NewGuid():N}.json");
        SlotOverride.SetValue(null, slot);
    }

    [TearDown]
    public void ReleaseTemporarySave()
    {
        SlotOverride.SetValue(null, null);
        foreach (var suffix in new[] { "", ".tmp", ".bak" }) File.Delete(slot + suffix);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator ContinueRestoresTheNightWithoutReplayingBillsOrAgingStock()
    {
        yield return EnterCampaign(true);
        Assert.That(File.Exists(slot), Is.False);
        Call(Manager, "DebugSetDay", 2);
        yield return ReachService(() =>
        {
            var sharpen = ButtonNamed("SharpenKnife");
            Assert.That(sharpen, Is.Not.Null);
            Click(sharpen);
        });
        Call(Economy, "EarnMoney", 200);
        Call(Find("StoryManager"), "SoilKitchen", 37);
        Call(Find("RestaurantReputation"), "ChangeReputation", 100f);
        Call(Manager, "AdvancePhase");
        yield return WaitUntil(() => ButtonNamed("Summary Continue") != null, "Second day closes");
        Click(ButtonNamed("Summary Continue"));
        yield return WaitUntil(() => State == "StoryEvent" && ButtonNamed("Continue") != null, "Household payment");
        Click(ButtonNamed("Continue"));
        yield return WaitUntil(() => State == "NightScavenging" && (bool)Read(Manager, "IsWorldAvailable"), "Third night");
        Assert.That(File.Exists(slot), Is.True);
        var reputation = Field(Find("RestaurantReputation"), "reputation");
        var cash = Read(Economy, "Money");
        var knife = Game("KitchenSupplies").GetProperty("SharpenedKnife");
        Assert.That(knife.GetValue(null), Is.True);
        var hygiene = Read(Find("StoryManager"), "Hygiene");
        var stock = Read(Economy, "FreshIngredients");
        int Freshness() => (int)Field(Read(((IList)Field(Economy, "inventory"))[0], "Portion"), "freshness");
        var freshness = Freshness();
        File.Copy(slot, slot + ".bak");
        File.WriteAllText(slot, "{");
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Game("KitchenSupplies").GetMethod("Reset").Invoke(null, null);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            var menu = Find("MainMenuUI");
            var play = (Button)Field(menu, "playButton");
            yield return WaitUntil(() => TopButtonAt(play) == play, "Campaign menu");
            Click(play);
            var resume = (Button)Field(menu, "playButton");
            var start = (Button)Field(menu, "settingsButton");
            Click(start);
            Assert.That(resume.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ERASE SAVE"));
            Click((Button)Field(menu, "quitButton"));
            Assert.That(resume.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("BACKUP / DAY 3"));
            Assert.That(File.Exists(slot + ".bak"), Is.True, "Cancelling a new game keeps the checkpoint");
            Click(resume);
            yield return WaitUntil(() => Manager != null && State == "NightScavenging"
                && (bool)Read(Manager, "IsWorldAvailable"), "Resume directly into the night", 25f);
            Assert.That(Read(Manager, "Day"), Is.EqualTo(3));
            Assert.That(Field(Find("RestaurantReputation"), "reputation"), Is.EqualTo(reputation));
            Assert.That(knife.GetValue(null), Is.True);
            Assert.That(Read(Economy, "Money"), Is.EqualTo(cash));
            Assert.That(Read(Economy, "FreshIngredients"), Is.EqualTo(stock));
            Assert.That(Freshness(), Is.EqualTo(freshness));
            Assert.That(Read(Find("StoryManager"), "Hygiene"), Is.EqualTo(hygiene));
            Assert.That(Call(Economy, "PayHousehold", 3), Is.EqualTo(0));
            Assert.That(Call(Find("CutsceneManager"), "HasPlayed", "opening_ultimatum"), Is.True);
            Assert.That((float)Field(Manager, "phaseTimer"), Is.GreaterThan(35f), "Standard preset");
        }
    }
}
