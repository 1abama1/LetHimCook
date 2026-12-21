using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public partial class DemoSceneTests
{
    static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnityTest]
    public IEnumerator ParanoiaGradesThreeActsAndDismissesLorenzoWhenBlocked()
    {
        const string pref = "HorrorIntensity";
        bool hadValue = PlayerPrefs.HasKey(pref);
        float previous = PlayerPrefs.GetFloat(pref, 1f);
        Object pauseOwner = null;
        var modal = Game("ModalPause");
        try
        {
            PlayerPrefs.SetFloat(pref, 1f);
            yield return EnterCampaign();
            var presentation = Find("ParanoiaPresentation");
            Assert.That(presentation, Is.Not.Null);
            pauseOwner = presentation;
            var type = presentation.GetType();
            var actor = (GameObject)type.GetField("_apparition", PrivateInstance).GetValue(presentation);
            var volume = type.GetField("_volume", PrivateInstance).GetValue(presentation);
            var color = type.GetField("_color", PrivateInstance).GetValue(presentation);
            Assert.That(actor, Is.Not.Null, "The production scene loads the shared Lorenzo prefab");
            Assert.That(actor.activeSelf, Is.False);
            Assert.That(actor.GetComponent(Game("StageGesture")), Is.Not.Null);
            Assert.That(actor.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), Is.False);

            var day = Manager.GetType().GetProperty("Day");
            var saturation = color.GetType().GetField("saturation").GetValue(color);
            var value = saturation.GetType().GetProperty("value");
            int actualDay = (int)day.GetValue(Manager);
            try
            {
                float previousSaturation = 1f;
                foreach (int sampleDay in new[] { 1, 4, 7 })
                {
                    day.SetValue(Manager, sampleDay);
                    yield return null;
                    Assert.That(Field(volume, "weight"), Is.EqualTo(1f));
                    float current = (float)value.GetValue(saturation);
                    Assert.That(current, Is.LessThan(previousSaturation), $"Day {sampleDay} saturation");
                    previousSaturation = current;
                    var hud = GameObject.Find("Debt HUD").GetComponent<Canvas>();
                    CaptureFrame(Camera.main, hud, $"act-day-{sampleDay}", 1280, 720);

                    // Compare the same camera and HUD before the world advances.
                    PlayerPrefs.SetFloat(pref, 0f);
                    Call(presentation, "Update");
                    Assert.That(Field(volume, "weight"), Is.EqualTo(0f));
                    CaptureFrame(Camera.main, hud, $"act-day-{sampleDay}-off", 1280, 720);
                    PlayerPrefs.SetFloat(pref, 1f);
                }
            }
            finally
            {
                day.SetValue(Manager, actualDay);
            }

            var story = Find("StoryManager");
            var canManifest = type.GetMethod("CanManifest", BindingFlags.Static | BindingFlags.Public);
            Assert.That(canManifest.Invoke(null, new object[] { 60f, 1f }), Is.False);
            Assert.That(canManifest.Invoke(null, new object[] { 61f, 1f }), Is.True);
            Assert.That(canManifest.Invoke(null, new object[] { 100f, 0f }), Is.False);
            Call(story, "AddParanoia", 100f);

            // Exercise interruption independently of camera position and spawn sampling.
            actor.SetActive(true);
            modal.GetMethod("Acquire").Invoke(null, new object[] { pauseOwner });
            Call(presentation, "Update");
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(actor.activeSelf, Is.False, "Pause dismisses the apparition");
            Assert.That(actor.GetComponent<AudioSource>().isPlaying, Is.False);
            modal.GetMethod("Release").Invoke(null, new object[] { pauseOwner });
            yield return null;

            actor.SetActive(true);
            PlayerPrefs.SetFloat(pref, 0f);
            Call(presentation, "Update");
            Assert.That(actor.activeSelf, Is.False, "Zero intensity dismisses the apparition");
            Assert.That(Field(volume, "weight"), Is.EqualTo(0f), "Zero intensity removes the grade");
        }
        finally
        {
            modal.GetMethod("Release").Invoke(null, new object[] { pauseOwner });
            if (hadValue) PlayerPrefs.SetFloat(pref, previous);
            else PlayerPrefs.DeleteKey(pref);
        }
    }
}
