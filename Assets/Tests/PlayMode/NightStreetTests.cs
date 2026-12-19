using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public partial class DemoSceneTests
{
    [UnityTest]
    public IEnumerator NightStreetHasDistinctSourcesAndARegularBeat()
    {
        yield return EnterCampaign();

        var stops = Object.FindObjectsByType(Game("Dumpster"), FindObjectsSortMode.None).OfType<Component>().ToArray();
        Assert.That(stops, Has.Length.EqualTo(6));
        Assert.That(stops.GroupBy(stop => Read(stop, "Source").ToString()).ToDictionary(group => group.Key, group => group.Count()),
            Is.EqualTo(new System.Collections.Generic.Dictionary<string, int>
            {
                { "Dumpster", 2 }, { "ProduceCrate", 2 }, { "DeliveryBoxes", 2 }
            }));
        Assert.That(stops.All(stop => stop.GetComponent<Collider>().enabled), Is.True);
        Assert.That(stops.All(stop => stop.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled)), Is.True);

        var officers = Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None).OfType<Component>().ToArray();
        Assert.That(officers, Has.Length.EqualTo(1));
        var agent = officers[0].GetComponent<NavMeshAgent>();
        Assert.That(agent.isOnNavMesh, Is.True);
        var stopsOnBeat = (Transform[])Field(officers[0], "patrolPoints");
        Assert.That(stopsOnBeat, Has.Length.GreaterThanOrEqualTo(3));
        var path = new NavMeshPath();
        foreach (var stop in stopsOnBeat)
        {
            Assert.That(NavMesh.SamplePosition(stop.position, out var hit, 1.8f, agent.areaMask), Is.True, stop.name);
            Assert.That(agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete, Is.True, stop.name);
        }

        var center = Vector3.Lerp(officers[0].transform.position, stopsOnBeat[1].position, 0.38f);
        CaptureStreet(center, new Vector3(0f, 14f, -10f), "night-street-route");

        Call(Manager, "AddHeat", 100f);
        Assert.That(Object.FindObjectsByType(Game("CopNPC"), FindObjectsSortMode.None), Has.Length.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator MarketCratesAndDeliveriesCanBeSearchedFromTheStreet()
    {
        yield return EnterCampaign();
        var player = (Component)Find("PlayerController");
        var body = player.GetComponent<Rigidbody>();
        var stops = Object.FindObjectsByType(Game("Dumpster"), FindObjectsSortMode.None).OfType<Component>()
            .OrderBy(stop => Vector3.Distance(player.transform.position, stop.transform.position)).ToArray();
        foreach (var (source, prompt) in new[] { ("ProduceCrate", "Check produce crate"), ("DeliveryBoxes", "Check delivery boxes") })
        {
            var stop = stops.First(item => Read(item, "Source").ToString() == source);
            var bounds = stop.GetComponent<Collider>().bounds;
            body.position = new Vector3(bounds.max.x + .5f, body.position.y, bounds.center.z);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return WaitUntil(() => ((string)Read(player, "CurrentPrompt")).Contains(prompt), source + " prompt");
            Call(player, "TryInteract");
            yield return WaitUntil(() => (bool)Field(stop, "alreadySearched"), source + " search");
            Assert.That(Call(stop, "CanInteract", player), Is.False);
        }
    }

    [UnityTest]
    public IEnumerator VincenzoTendsHisStockAndTurnsToMeetThePlayer()
    {
        yield return EnterCampaign();

        var merchant = (Component)Find("HomelessNPC");
        var rest = merchant.transform.rotation;
        yield return WaitUntil(() => Quaternion.Angle(merchant.transform.rotation, rest) > 6f, "Vincenzo looks over his stock");

        var hand = merchant.GetComponentsInChildren<Transform>().Single(part => part.name == "hand.r");
        var stock = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(part => part.name == "Tomato")
            .OrderBy(part => Vector3.Distance(part.position, merchant.transform.position)).Take(7).ToArray();
        Assert.That(stock.Length, Is.EqualTo(7));
        yield return WaitUntil(() => stock.Any(piece => piece.position.y > .66f &&
            Vector3.Distance(piece.position, hand.position) < .19f), "Vincenzo picks up a tomato", 9f);
        CaptureStreet(merchant.transform.position + Vector3.back * 0.55f, new Vector3(1.4f, 2.1f, -3.1f),
            "night-vincenzo-stock");

        var body = ((Component)Find("PlayerController")).GetComponent<Rigidbody>();
        var offset = Vector3.Cross(Vector3.up, merchant.transform.forward) * 1.65f;
        var position = merchant.transform.position + offset;
        body.position = new Vector3(position.x, body.position.y, position.z);
        body.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();

        yield return WaitUntil(() => Vector3.Dot(merchant.transform.forward, offset.normalized) > 0.92f,
            "Vincenzo looks up at the approaching player");
    }

    static void CaptureStreet(Vector3 focus, Vector3 offset, string name)
    {
        if (!CaptureFrames) return;
        var camera = Camera.main;
        var hud = GameObject.Find("Debt HUD").GetComponent<Canvas>();
        var position = camera.transform.position;
        var rotation = camera.transform.rotation;
        try
        {
            camera.transform.position = focus + offset;
            camera.transform.LookAt(focus);
            CaptureFrame(camera, hud, name, 1280, 720);
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
