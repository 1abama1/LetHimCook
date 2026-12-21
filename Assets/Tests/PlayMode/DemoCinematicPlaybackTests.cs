using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;

public partial class DemoSceneTests
{
    [UnityTest]
    [Timeout(180000)]
    public IEnumerator AllTenCinematicsFinishNaturallyAndRestoreControl()
    {
        yield return EnterCampaign();
        var cutscenes = (MonoBehaviour)Find("CutsceneManager");
        var director = cutscenes.GetComponent<PlayableDirector>();
        var player = Find("PlayerController");
        var worldCamera = Camera.main;
        string[] ids =
        {
            "opening_ultimatum", "day2_pressure", "night3_vincenzo", "day4_coldroom",
            "inspector_arrival", "family_visit", "lorenzo_manifestation",
            "day7_settlement", "ending_paid", "ending_unpaid"
        };

        // EnterCampaign skipped the prologue. Replay it alongside the other authored scenes.
        Call(cutscenes, "ResetPlayedHistory");
        foreach (string id in ids)
        {
            var definition = Resources.Load("Cutscenes/" + id);
            Assert.That(definition, Is.Not.Null, id);
            var timeline = (PlayableAsset)Field(definition, "timelineAsset");
            Assert.That(timeline, Is.Not.Null, id);
            float duration = (float)Field(definition, "duration");
            var anchor = GameObject.Find((string)Field(definition, "anchorName"));
            Assert.That(anchor, Is.Not.Null, id + " authored stage anchor");
            var expectedLines = ((Array)Field(definition, "dialogueBeats")).Cast<object>()
                .Select(beat => (string)Field(beat, "line")).ToArray();
            Assert.That(expectedLines, Is.Not.Empty, id);

            int completions = 0;
            double started = Time.realtimeSinceStartupAsDouble;
            cutscenes.StartCoroutine((IEnumerator)Call(cutscenes, "Play", id, (Action)(() => completions++)));
            yield return WaitUntil(() => director.playableAsset != null, id + " starts its Timeline");
            Assert.That(director.playableAsset, Is.SameAs(timeline), id);
            Assert.That(Read(cutscenes, "ActiveCutsceneId"), Is.EqualTo(id));

            var stage = GameObject.Find("CutsceneStage");
            Assert.That(stage, Is.Not.Null, id);
            Assert.That(stage.transform.parent, Is.EqualTo(anchor.transform), id);
            var actors = stage.GetComponentsInChildren(Game("CutsceneActorProxy"), true);
            Assert.That(actors, Is.Not.Empty, id);
            foreach (var actor in actors)
            {
                string role = Field(actor, "role").ToString();
                Assert.That(Field(actor, "isTemporaryFallbackProxy"), Is.False, id + " / " + role);
                Assert.That(actor.GetComponentsInChildren<Renderer>()
                    .Any(renderer => renderer.enabled && renderer.sharedMaterial != null), Is.True, id + " / " + role);
            }

            var camera = GameObject.Find("CutsceneCamera").GetComponent<Camera>();
            var caption = GameObject.Find("Caption").GetComponent<TMP_Text>();
            Assert.That(camera.isActiveAndEnabled, Is.True, id);
            Assert.That(worldCamera.enabled, Is.False, id);
            Assert.That(Read(player, "GameplayInputAvailable"), Is.False, id);

            var lines = new List<string>();
            string previousLine = null;
            int shot = 0;
            float lens = camera.fieldOfView;
            double captureAt = Time.realtimeSinceStartupAsDouble + .8;
            while (completions == 0 && Time.realtimeSinceStartupAsDouble - started < duration + 12f)
            {
                string line = caption.isActiveAndEnabled ? caption.text : "";
                if (!string.IsNullOrEmpty(line) && line != previousLine)
                {
                    previousLine = line;
                    lines.Add(line);
                }
                if (!Mathf.Approximately(lens, camera.fieldOfView))
                {
                    lens = camera.fieldOfView;
                    captureAt = Time.realtimeSinceStartupAsDouble + .6;
                    shot++;
                }
                if (CaptureFrames && Time.realtimeSinceStartupAsDouble >= captureAt && camera.isActiveAndEnabled)
                {
                    CaptureFrame(camera, caption.GetComponentInParent<Canvas>().rootCanvas,
                        id + "-shot-" + shot, 1280, 720);
                    captureAt = double.PositiveInfinity;
                }
                yield return null;
            }

            Assert.That(completions, Is.EqualTo(1), id + " completes without a skip");
            Assert.That(Time.realtimeSinceStartupAsDouble - started, Is.GreaterThanOrEqualTo(duration), id);
            Assert.That(lines, Is.EqualTo(expectedLines), id + " shows each authored subtitle in order");
            yield return null;
            Assert.That(Read(cutscenes, "IsPlaying"), Is.False, id);
            Assert.That((bool)Call(cutscenes, "HasPlayed", id), Is.True, id);
            Assert.That(GameObject.Find("CutsceneStage"), Is.Null, id);
            Assert.That(director.playableAsset, Is.Null, id);
            Assert.That(camera.isActiveAndEnabled, Is.False, id);
            Assert.That(worldCamera.isActiveAndEnabled, Is.True, id);
            Assert.That(Time.timeScale, Is.EqualTo(1f), id);
            Assert.That(Read(player, "GameplayInputAvailable"), Is.True, id);
        }
    }
}
