using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator ResettingTheFryerDuringPauseKeepsTheBoilingLoop()
    {
        yield return EnterCampaign();
        yield return ReachService();

        var audio = (Component)Find("AudioManager");
        var stations = Object.FindObjectsByType(Game("CookingStation"), FindObjectsSortMode.None);
        var fryer = stations.Single(station => Field(station, "stationType").ToString() == "Fry");
        var boiler = stations.Single(station => Field(station, "stationType").ToString() == "Boil");

        AudioSource StartCooking(Object station, string ingredientName, string cue)
        {
            var ingredient = Resources.Load("Ingredients/" + ingredientName, Game("IngredientData"));
            Assert.That(ingredient, Is.Not.Null, ingredientName);
            var portion = Activator.CreateInstance(Game("IngredientPortion"), ingredient,
                Enum.ToObject(Game("IngredientSource"), 0));
            Assert.That(Call(station, "PlaceIngredient", portion), Is.True);
            Assert.That(Read(station, "IsCooking"), Is.True);
            var clip = (AudioClip)Call(audio, "Cue", cue);
            Assert.That(clip, Is.Not.Null, cue);
            return audio.GetComponentsInChildren<AudioSource>().Single(source =>
                source.loop && source.clip == clip && source.name.StartsWith("SFX_Source_", StringComparison.Ordinal));
        }

        var frying = StartCooking(fryer, "Ing_Patty_Fresh", "cooking_loop");
        var boiling = StartCooking(boiler, "Ing_Pasta", "boiling_loop");
        Assert.That(frying, Is.Not.SameAs(boiling));
        var boilingClip = boiling.clip;
        var modal = Game("ModalPause");
        modal.GetMethod("Acquire").Invoke(null, new object[] { fryer });
        try
        {
            yield return null;
            Assert.That(frying.isPlaying, Is.False);
            Assert.That(boiling.isPlaying, Is.False);

            Call(fryer, "ResetStation");
            Assert.That(frying.clip, Is.Null);
            Assert.That(frying.loop, Is.False);
            Assert.That(boiling.clip, Is.SameAs(boilingClip));
            Assert.That(boiling.loop, Is.True);
            Assert.That(boiling.isPlaying, Is.False);
        }
        finally
        {
            modal.GetMethod("Release").Invoke(null, new object[] { fryer });
        }

        yield return null;
        Assert.That(frying.isPlaying, Is.False);
        Assert.That(boiling.isPlaying, Is.True);
        Assert.That(boiling.clip, Is.SameAs(boilingClip));

        Call(boiler, "ResetStation");
        Assert.That(boiling.isPlaying, Is.False);
        Assert.That(boiling.clip, Is.Null);
    }
}
