using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator DaylightMovesAcrossTheKitchenAndKeepsThePassInView()
    {
        yield return EnterCampaign();
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        yield return ReachService();
        yield return null;
        var camera = Camera.main;
        var hud = GameObject.Find("Debt HUD").GetComponent<Canvas>();
        var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
            .Single(l => l.type == LightType.Directional && !lights.Contains(l));
        var opening = sun.transform.forward;
        var player = ((Component)Find("PlayerController")).transform;
        var window = GameObject.Find("WindowClient").transform;
        CaptureFrame(camera, hud, "lunch", 1280, 720);
        Manager.GetType().GetField("phaseTimer").SetValue(Manager, 12f);
        yield return new WaitForSecondsRealtime(.35f);
        CaptureFrame(camera, hud, "supper", 1280, 720);

        Assert.That(sun.shadows, Is.Not.EqualTo(LightShadows.None));
        Assert.That(sun.shadowStrength, Is.GreaterThan(.7f));
        Assert.That(Vector3.Angle(opening, sun.transform.forward), Is.GreaterThan(18f));
        foreach (var subject in new[] { player, window })
        {
            Vector3 point = camera.WorldToViewportPoint(subject.position);
            Assert.That(point.z, Is.Positive);
            Assert.That(point.x, Is.InRange(.08f, .92f));
            Assert.That(point.y, Is.InRange(.10f, .90f));
        }
    }
}
