using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator FlashlightClearsRunningFlickerWhenDisabledOrPaused()
    {
        const string preference = "HorrorIntensity";
        bool hadValue = PlayerPrefs.HasKey(preference);
        float previous = PlayerPrefs.GetFloat(preference, 1f);
        var pauseOwner = new GameObject("Flashlight test pause");
        var modal = Game("ModalPause");
        try
        {
            PlayerPrefs.SetFloat(preference, 1f);
            yield return EnterCampaign();
            yield return null;

            var flashlight = Find("FlashlightController");
            Assert.That(flashlight, Is.Not.Null);
            var type = flashlight.GetType();
            var battery = type.GetField("_battery", PrivateInstance);
            var coroutine = type.GetField("_flickerCoroutine", PrivateInstance);
            var light = (Light)Field(flashlight, "spotLight");
            float normalIntensity = (float)Field(flashlight, "normalIntensity");
            battery.SetValue(flashlight, (float)Field(flashlight, "flickerThreshold") * 0.5f);
            Call(flashlight, "Toggle");
            Call(flashlight, "Update");
            Assert.That(coroutine.GetValue(flashlight), Is.Not.Null);

            // Hold the lamp in its blackout frame without depending on a random draw.
            light.enabled = false;
            light.intensity = 0f;
            PlayerPrefs.SetFloat(preference, 0f);
            Call(flashlight, "Update");
            Assert.That(coroutine.GetValue(flashlight), Is.Null);
            Assert.That(light.enabled, Is.True);
            Assert.That(light.intensity, Is.EqualTo(normalIntensity));

            PlayerPrefs.SetFloat(preference, 1f);
            Call(flashlight, "Update");
            Assert.That(coroutine.GetValue(flashlight), Is.Not.Null);
            light.enabled = false;
            light.intensity = 0f;
            modal.GetMethod("Acquire").Invoke(null, new object[] { pauseOwner });
            Call(flashlight, "Update");
            Assert.That(coroutine.GetValue(flashlight), Is.Null);
            Assert.That(light.enabled, Is.True);
            Assert.That(light.intensity, Is.EqualTo(normalIntensity));
        }
        finally
        {
            modal.GetMethod("Release").Invoke(null, new object[] { pauseOwner });
            Object.Destroy(pauseOwner);
            if (hadValue) PlayerPrefs.SetFloat(preference, previous);
            else PlayerPrefs.DeleteKey(preference);
        }
    }

    [UnityTest]
    public IEnumerator TransitionRemovesWorldGradeAndAmbienceFilterUntilPlayResumes()
    {
        const string preference = "HorrorIntensity";
        bool hadValue = PlayerPrefs.HasKey(preference);
        float previous = PlayerPrefs.GetFloat(preference, 1f);
        try
        {
            PlayerPrefs.SetFloat(preference, 1f);
            yield return EnterCampaign();
            var manager = Manager;
            var day = manager.GetType().GetProperty("Day");
            var transitioning = manager.GetType().GetProperty("IsTransitioning");
            int originalDay = (int)day.GetValue(manager);
            var presentation = Find("ParanoiaPresentation");
            Assert.That(presentation, Is.Not.Null);
            var volume = presentation.GetType().GetField("_volume", PrivateInstance).GetValue(presentation);
            var audio = Find("AudioManager");
            Assert.That(audio, Is.Not.Null);
            var filter = (AudioLowPassFilter)audio.GetType().GetField("_ambienceFilter", PrivateInstance).GetValue(audio);
            try
            {
                day.SetValue(manager, 7);
                Call(presentation, "Update");
                Assert.That(Field(volume, "weight"), Is.EqualTo(1f));
                Assert.That(filter.cutoffFrequency, Is.LessThan(22000f));

                transitioning.SetValue(manager, true);
                Call(presentation, "Update");
                Assert.That(Field(volume, "weight"), Is.EqualTo(0f));
                Assert.That(filter.cutoffFrequency, Is.EqualTo(22000f).Within(1f));

                transitioning.SetValue(manager, false);
                Call(presentation, "Update");
                Assert.That(Field(volume, "weight"), Is.EqualTo(1f));
                Assert.That(filter.cutoffFrequency, Is.LessThan(22000f));
            }
            finally
            {
                transitioning.SetValue(manager, false);
                day.SetValue(manager, originalDay);
            }
        }
        finally
        {
            if (hadValue) PlayerPrefs.SetFloat(preference, previous);
            else PlayerPrefs.DeleteKey(preference);
        }
    }
}
