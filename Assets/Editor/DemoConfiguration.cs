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
                // The old list mixed clean stock and spoiled food, bypassing the fresh roll.
                // Only migrate bins without a separately authored fresh pool.
                foreach (var bin in DemoBuild.All<Dumpster>(roots))
                {
                    if (bin.freshFoodChance <= 0 || bin.freshIngredientPool.Count > 0) continue;
                    var clean = Resources.LoadAll<IngredientData>("Ingredients")
                        .Where(item => !new IngredientPortion(item).IsUnsafe)
                        .OrderBy(item => item.name, StringComparer.Ordinal).ToList();
                    Undo.RecordObject(bin, action);
                    bin.spoiledIngredientPool.RemoveAll(item => item != null && clean.Contains(item));
                    bin.freshIngredientPool = clean;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(bin);
                }
                ConfigureAudio(DemoBuild.All<AudioManager>(roots).Single());
                ConfigurePlateDispenser(roots, layer);
                var story = DemoBuild.All<StoryManager>(roots).Single();
                if (story.GetComponent<DaySummaryUI>() == null) Undo.AddComponent<DaySummaryUI>(story.gameObject);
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

        static void ConfigurePlateDispenser(GameObject[] roots, int layer)
        {
            if (DemoBuild.All<PlateDispenser>(roots).Any()) return;

            var plate = AssetDatabase.LoadAssetAtPath<Plate>("Assets/Prefabs/Tarelka (2).prefab");
            if (plate == null)
                plate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tarelka (2).prefab")?.GetComponent<Plate>();
            if (plate == null || !plate.StartsEmpty)
                throw new InvalidOperationException("Morning's clean plate prefab is missing or contains food.");
            var mesh = plate.GetComponent<MeshFilter>();
            var renderer = plate.GetComponent<MeshRenderer>();
            if (mesh == null || renderer == null)
                throw new InvalidOperationException("The clean plate prefab requires its authored mesh and materials.");

            // The empty counter between the frying bench and the east wall has aisle access.
            var support = DemoBuild.All<Countertop>(roots).Single(counter => counter.name == "Stol1.001 (1)");
            var top = support.GetComponent<Renderer>().bounds;
            var towardAisle = Vector3.back;
            var root = new GameObject("PlateDispenser");
            Undo.RegisterCreatedObjectUndo(root, "Create plate dispenser");
            Undo.SetTransformParent(root.transform, support.transform.parent, "Parent plate dispenser");
            root.transform.localScale = Vector3.one;
            root.transform.position = new Vector3(top.center.x, top.max.y, top.center.z)
                + towardAisle * (top.extents.z * 0.35f);
            root.transform.localScale = new Vector3(1f / root.transform.parent.lossyScale.x,
                1f / root.transform.parent.lossyScale.y, 1f / root.transform.parent.lossyScale.z);

            var stack = Child(root.transform, "Visual");
            var rotation = plate.transform.rotation;
            Vector3 scale = plate.transform.localScale;
            var bounds = mesh.sharedMesh.bounds;
            float bottom = (rotation * Vector3.Scale(bounds.center, scale)).y
                - Mathf.Abs((rotation * Vector3.right).y * bounds.extents.x * scale.x)
                - Mathf.Abs((rotation * Vector3.up).y * bounds.extents.y * scale.y)
                - Mathf.Abs((rotation * Vector3.forward).y * bounds.extents.z * scale.z);
            for (int i = 0; i < 5; i++)
            {
                var visual = Child(stack, $"PlateStack_{i + 1:00}");
                visual.SetLocalPositionAndRotation(new Vector3((i % 2) * 0.012f, -bottom + i * 0.042f, 0f), rotation);
                visual.localScale = scale;
                visual.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                visual.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }

            var spawn = Child(root.transform, "SpawnAnchor");
            spawn.SetLocalPositionAndRotation(Vector3.up * 0.27f, rotation);
            var interaction = Child(root.transform, "InteractionCollider");
            interaction.gameObject.layer = layer;
            var collider = interaction.gameObject.AddComponent<BoxCollider>();
            collider.center = Vector3.up * 0.20f;
            collider.size = new Vector3(0.67f, 0.38f, 0.67f);
            collider.isTrigger = true;
            var serialized = new SerializedObject(Undo.AddComponent<PlateDispenser>(root));
            serialized.FindProperty("platePrefab").objectReferenceValue = plate;
            serialized.FindProperty("spawnAnchor").objectReferenceValue = spawn;
            serialized.FindProperty("visualStackRoot").objectReferenceValue = stack;
            serialized.FindProperty("interactionCollider").objectReferenceValue = collider;
            serialized.ApplyModifiedProperties();
            Debug.Log($"INFO · Installed the plate stack above {support.name}.", root);
        }

        static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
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
                (key: "flashlight_dead", file: "mouse-click.mp3", volume: 0.25f),
                (key: "plate_pickup", file: "Ceramic Lift.wav", volume: 0.55f),
                (key: "plate_return", file: "Ceramic Set Down.wav", volume: 0.52f),
                (key: "plate_place", file: "Ceramic Set Down.wav", volume: 0.48f),
                (key: "ingredient_add", file: "Food Discard.wav", volume: 0.23f),
                (key: "ingredient_pickup", file: "mouse-click.mp3", volume: 0.23f),
                (key: "cook_start", file: "mouse-click.mp3", volume: 0.24f),
                (key: "chop", file: "KnifeStab.wav", volume: 0.23f),
                (key: "cooking_loop", file: "mrstokes302-cooking-frying-sfx-mrstokes302-424258.mp3", volume: 0.32f),
                (key: "boiling_loop", file: "Pot Simmer.wav", volume: 0.34f),
                (key: "trash_throw", file: "Food Discard.wav", volume: 0.60f),
                (key: "customer_arrive", file: "universfield-new-notification-037-485898.mp3", volume: 0.19f),
                (key: "ui_confirm", file: "Select.mp3", volume: 0.30f),
                (key: "warning", file: "universfield-new-notification-037-485898.mp3", volume: 0.35f)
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
                if (cue.key != "cook_start" && entry != null && entry.FindPropertyRelative("clip").objectReferenceValue != null)
                    continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + cue.file);
                if (clip == null) continue;
                if (entry == null)
                {
                    int index = entries.arraySize;
                    entries.arraySize++;
                    entry = entries.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("key").stringValue = cue.key;
                    entry.FindPropertyRelative("pitchVariance").floatValue = 1f;
                }
                entry.FindPropertyRelative("volume").floatValue = cue.volume;
                entry.FindPropertyRelative("clip").objectReferenceValue = clip;
            }
            for (int index = entries.arraySize - 1; index >= 0; index--)
                if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("key").stringValue == "footstep")
                    entries.DeleteArrayElementAtIndex(index);
            if (serialized.ApplyModifiedProperties()) PrefabUtility.RecordPrefabInstancePropertyModifications(audio);
        }
    }
}
