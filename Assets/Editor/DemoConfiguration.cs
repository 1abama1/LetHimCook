using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LetHimCook.Editor
{
    public static class DemoConfiguration
    {
        [MenuItem("Tools/Let Him Cook/Configure Demo")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Configure the demo in Edit Mode after compilation.");

            int layer = LayerMask.NameToLayer("Interactable");
            if (layer < 0) throw new InvalidOperationException("The Interactable layer is missing.");
            var previousScene = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(DemoBuild.Gameplay);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(DemoBuild.Gameplay, OpenSceneMode.Additive);
            if (scene.isDirty)
                throw new InvalidOperationException("Save pending Morning scene edits before configuring the demo.");

            const string action = "Configure Let Him Cook demo";
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(action);
            try
            {
                SceneManager.SetActiveScene(scene);
                var roots = scene.GetRootGameObjects();
                var game = DemoBuild.All<GameManager>(roots).Single();
                var spawner = DemoBuild.All<ClientSpawner>(roots).Single();
                var delivery = DemoBuild.All<DeliveryCounter>(roots).Single();
                var stations = DemoBuild.All<CookingStation>(roots);
                if (DemoBuild.All<RestaurantReputation>(roots).Length == 0)
                {
                    Undo.AddComponent<RestaurantReputation>(game.gameObject);
                    Debug.Log("INFO · Installed the restaurant reputation ledger on Morning's systems root.", game);
                }
                ConfigureInspector(game);
                ConfigureAudio(DemoBuild.All<AudioManager>(roots).Single());
                var plateCounters = DemoBuild.All<Countertop>(roots).Where(counter => counter.autoSpawnPlate).ToArray();
                var authoredPlates = plateCounters.Select(counter => counter.defaultPlatePrefab)
                    .Where(plate => plate != null).Distinct().ToArray();
                if (authoredPlates.Length == 1)
                {
                    foreach (var counter in plateCounters.Where(counter => counter.defaultPlatePrefab == null && counter.storedPlate == null))
                    {
                        Undo.RecordObject(counter, action);
                        counter.defaultPlatePrefab = authoredPlates[0];
                        PrefabUtility.RecordPrefabInstancePropertyModifications(counter);
                        Debug.Log($"INFO · Assigned the kitchen's plate prefab to {counter.name}.", counter);
                    }
                }
                if (delivery.Spawner == null)
                {
                    Undo.RecordObject(delivery, action);
                    var serialized = new SerializedObject(delivery);
                    serialized.FindProperty("_spawner").objectReferenceValue = spawner;
                    serialized.ApplyModifiedProperties();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(delivery);
                    Debug.Log("INFO · Linked the serving window to Morning's customer queue.", delivery);
                }
                foreach (var station in stations)
                {
                    // In Morning each station owns its mesh collider. Preserve authored trigger layers.
                    var collider = DemoBuild.AccessibleColliders(station).SingleOrDefault();
                    if (collider == null || collider.gameObject != station.gameObject || station.gameObject.layer != 0)
                        continue;
                    Undo.RecordObject(station.gameObject, action);
                    station.gameObject.layer = layer;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(station.gameObject);
                    Debug.Log($"INFO · Enabled player interaction with {station.name}.", station);
                }
                Undo.FlushUndoRecordObjects();
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save the configured Morning scene.");
                Debug.Log("INFO · Morning configuration complete.");
            }
            finally
            {
                Undo.CollapseUndoOperations(undoGroup);
                if (previousScene != scene && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
                if (openedHere && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
            }
            DemoBuild.ValidateDemo();
        }

        static void ConfigureInspector(GameManager game)
        {
            var serialized = new SerializedObject(game);
            var waypoints = serialized.FindProperty("inspectorWaypoints");
            if (waypoints.arraySize > 0) return;

            // These points trace the clear aisle around the prep island and trash can.
            var offsets = new[]
            {
                new Vector3(0.6f, -0.15f, 0.7f),
                new Vector3(0.6f, -0.15f, 2.43f),
                new Vector3(-3.8f, -0.15f, 2.43f),
                new Vector3(-3.8f, -0.15f, -2.17f),
                new Vector3(0.6f, -0.15f, -2.17f),
            };
            var route = new GameObject("Corbo route");
            Undo.RegisterCreatedObjectUndo(route, "Create Corbo route");
            SceneManager.MoveGameObjectToScene(route, game.gameObject.scene);
            waypoints.arraySize = offsets.Length;
            for (int index = 0; index < offsets.Length; index++)
            {
                var point = new GameObject(index == 0 ? "Corbo arrival" : $"Kitchen aisle {index}");
                Undo.RegisterCreatedObjectUndo(point, "Create Corbo waypoint");
                SceneManager.MoveGameObjectToScene(point, game.gameObject.scene);
                Undo.SetTransformParent(point.transform, route.transform, "Parent Corbo waypoint");
                point.transform.position = game.daySpawnPosition + offsets[index];
                waypoints.GetArrayElementAtIndex(index).objectReferenceValue = point.transform;
            }
            serialized.ApplyModifiedProperties();
            Debug.Log("INFO · Configured Corbo's route in the central kitchen aisle.", route);
        }

        static void ConfigureAudio(AudioManager audio)
        {
            var serialized = new SerializedObject(audio);
            var entries = serialized.FindProperty("sfxList");
            foreach (var cue in new[]
            {
                (key: "order_success", file: "u_byub5wd934-cashier-quotka-chingquot-sound-effect-129698.mp3", volume: 0.55f),
                (key: "order_fail", file: "windowclosing.mp3", volume: 0.40f),
                (key: "buy_ingredients", file: "freesound_community-money-pickup-2-89563.mp3", volume: 0.48f),
                (key: "cabinet_open", file: "mouse-click.mp3", volume: 0.30f),
                (key: "error", file: "windowclosing.mp3", volume: 0.30f),
                (key: "ui_open", file: "Select.mp3", volume: 0.35f),
                (key: "night_start", file: "universfield-new-notification-037-485898.mp3", volume: 0.25f),
                (key: "day_start", file: "universfield-new-notification-037-485898.mp3", volume: 0.25f),
                (key: "battery_pickup", file: "Select.mp3", volume: 0.30f),
                (key: "flashlight_dead", file: "mouse-click.mp3", volume: 0.25f)
            })
            {
                SerializedProperty entry = null;
                for (int index = 0; index < entries.arraySize; index++)
                {
                    var candidate = entries.GetArrayElementAtIndex(index);
                    if (candidate.FindPropertyRelative("key").stringValue != cue.key) continue;
                    entry = candidate;
                    break;
                }
                if (entry != null && entry.FindPropertyRelative("clip").objectReferenceValue != null) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + cue.file);
                if (clip == null) continue;
                if (entry == null)
                {
                    int index = entries.arraySize;
                    entries.arraySize++;
                    entry = entries.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("key").stringValue = cue.key;
                    entry.FindPropertyRelative("volume").floatValue = cue.volume;
                    entry.FindPropertyRelative("pitchVariance").floatValue = 1f;
                    entry.FindPropertyRelative("loop").boolValue = false;
                }
                entry.FindPropertyRelative("clip").objectReferenceValue = clip;
                Debug.Log($"INFO · Wired the {cue.key} audio cue.", audio);
            }
            if (serialized.ApplyModifiedProperties()) PrefabUtility.RecordPrefabInstancePropertyModifications(audio);
        }
    }
}
