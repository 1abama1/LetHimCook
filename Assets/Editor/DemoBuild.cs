using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LetHimCook.Editor
{
    public static class DemoBuild
    {
        internal const string Menu = "Assets/Scenes/MainMenu.unity";
        internal const string Gameplay = "Assets/Scenes/Morning.unity";
        const string Output = "Builds/Windows/LetHimCook-Demo/LetHimCook.exe";

        [MenuItem("Tools/Let Him Cook/Validate Demo")]
        public static void ValidateDemo()
        {
            var errors = new List<string>();
            var enabled = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (!enabled.SequenceEqual(new[] { Menu, Gameplay }))
                errors.Add("The enabled scenes must be MainMenu followed by Morning.");

            foreach (string resource in new[] { CampaignConfig.ShowcaseResource, CampaignConfig.StandardResource })
                Check(() => ValidateConfiguration(resource), errors);

            foreach (var path in new[] { Menu, Gameplay })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    errors.Add($"Missing required scene {path}.");
                    continue;
                }
                Scene scene = SceneManager.GetSceneByPath(path);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { ValidateScene(scene, errors); }
                finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
            }

            if (errors.Count > 0)
                throw new InvalidOperationException($"Demo validation found {errors.Count} error(s):\nERROR · "
                    + string.Join("\nERROR · ", errors));
            Debug.Log("INFO · Demo validation passed for MainMenu, Morning and both campaign presets.");
        }

        [MenuItem("Tools/Let Him Cook/Build Windows Demo")]
        public static void BuildWindows()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.scriptCompilationFailed)
                throw new InvalidOperationException("Build the demo in Edit Mode after compilation has finished.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Windows x64 Build Support is unavailable for this Unity Editor.");
            ValidateDemo();
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Menu, Gameplay },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode | BuildOptions.DetailedBuildReport
            });
            var summary = report.summary;
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/windows-demo-build-report.txt", new[]
            {
                $"Result: {summary.result}", $"Target: {summary.platform}", $"Path: {summary.outputPath}",
                $"Duration: {summary.totalTime}", $"Bytes: {summary.totalSize}",
                $"Errors: {summary.totalErrors}", $"Warnings: {summary.totalWarnings}",
            }.Concat(report.steps.SelectMany(step => step.messages.Where(message => message.type != LogType.Log)
                .Select(message => $"{step.name} [{message.type}] {message.content}"))));
            const string nativeReport = "Library/LastBuild.buildreport";
            if (File.Exists(nativeReport)) File.Copy(nativeReport, "Logs/windows-demo.buildreport", true);
            if (summary.result != BuildResult.Succeeded || summary.totalErrors != 0)
                throw new InvalidOperationException($"Windows build {summary.result} ({summary.totalErrors} errors). See Logs/windows-demo-build-report.txt.");
            Debug.Log($"Windows x64 build written to {Path.GetFullPath(Output)}");
        }

        static void Check(Action check, List<string> errors)
        {
            try { check(); }
            catch (InvalidOperationException exception) { errors.Add(exception.Message); }
        }

        static void ValidateConfiguration(string path)
        {
            var config = Resources.Load<CampaignConfig>(path);
            if (config == null) throw new InvalidOperationException($"Missing campaign asset {path}.");
            if (config.NightDuration <= 0 || config.PreparationDuration <= 0 || config.DayDuration <= 0
                || config.FirstCustomerDelay >= config.DayDuration || config.MaxCustomers < 1
                || config.CustomerPatience <= 9 || config.IngredientUnitPrice <= 0)
                throw new InvalidOperationException($"Campaign asset {path} has inconsistent timings or pricing.");
            if (config.StartingInventory == null || config.StartingInventory.Length != 7
                || config.StartingInventory.Any(ingredient => ingredient == null)
                || config.StoryIngredient == null
                || config.InspectorAnimator == null || config.Apparition == null)
                throw new InvalidOperationException($"Campaign asset {path} has incomplete references.");
            var inspector = config.InspectorModel;
            if (inspector == null || !AssetDatabase.IsMainAsset(inspector))
                throw new InvalidOperationException($"Campaign asset {path} must reference Corbo's root GameObject asset.");
            var narrative = config.Narrative;
            if (narrative == null || string.IsNullOrWhiteSpace(narrative.settlement)
                || string.IsNullOrWhiteSpace(narrative.paidEnding) || string.IsNullOrWhiteSpace(narrative.unpaidEnding))
                throw new InvalidOperationException($"Campaign asset {path} needs a narrative and both ending texts.");

            var events = narrative.events;
            if (events == null || events.Length != config.TotalDays
                || events.Any(story => story == null || string.IsNullOrWhiteSpace(story.eventId)
                    || string.IsNullOrWhiteSpace(story.title) || string.IsNullOrWhiteSpace(story.body))
                || !events.Select(story => story.day).OrderBy(day => day).SequenceEqual(Enumerable.Range(1, config.TotalDays))
                || events.Select(story => story.eventId).Distinct().Count() != config.TotalDays)
                throw new InvalidOperationException($"Campaign asset {path} needs a unique story event for each day.");

            var turningPoint = narrative.FindEvent(4);
            if (turningPoint.eventId != "alley_death" || turningPoint.morningEventId != "grinder_choice"
                || string.IsNullOrWhiteSpace(turningPoint.morningTitle) || string.IsNullOrWhiteSpace(turningPoint.morningBody))
                throw new InvalidOperationException($"Campaign asset {path} needs both Day 4 story scenes.");
        }

        static void ValidateScene(Scene scene, List<string> errors)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var item in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) > 0)
                    errors.Add($"Missing script on {item.name} in {scene.path}.");
            if (All<EventSystem>(roots).Count(system => system.isActiveAndEnabled) != 1)
                errors.Add($"Expected one active EventSystem in {scene.path}.");
            if (All<AudioListener>(roots).Count(listener => listener.isActiveAndEnabled) != 1)
                errors.Add($"Expected one active AudioListener in {scene.path}.");
            if (All<Camera>(roots).Count(camera => camera.isActiveAndEnabled && camera.CompareTag("MainCamera")) != 1)
                errors.Add($"Expected one active MainCamera in {scene.path}.");

            foreach (var renderer in All<Renderer>(roots).Where(renderer => renderer.gameObject.activeInHierarchy))
                if (renderer.sharedMaterials.Any(material => material == null || material.shader == null))
                    Debug.LogWarning($"WARNING · {scene.name}/{renderer.name} has a missing material or shader.", renderer);

            if (scene.path == Menu)
            {
                Check(() => ValidateMenu(roots, scene.path), errors);
                return;
            }

            Check(() => ValidateManagers(roots, scene.path), errors);
            Check(() => ValidateOrders(roots, scene.path), errors);
            Check(() => ValidateKitchen(roots, scene.path), errors);
            Check(() => ValidateAudio(roots, scene.path), errors);
            foreach (var cop in All<CopNPC>(roots))
            {
                if (cop.patrolPoints == null || cop.patrolPoints.Length < 2 || cop.patrolPoints.Any(point => point == null))
                    errors.Add($"{cop.transform.root.name} is missing patrol waypoints.");
                Check(() => RequireAnimator(cop.GetComponentInChildren<Animator>(true), cop.transform.root.name,
                    ("IsWalking", AnimatorControllerParameterType.Bool), ("CopCheck", AnimatorControllerParameterType.Trigger),
                    ("Attack", AnimatorControllerParameterType.Trigger)), errors);
            }
            var players = All<PlayerController>(roots);
            var player = players.Length == 1 ? players[0] : null;
            if (player != null)
            {
                foreach (var item in All<MonoBehaviour>(roots).OfType<IInteractable>().OfType<MonoBehaviour>())
                {
                    if (!AccessibleColliders(item).Any(collider => (player.interactableLayer.value & (1 << collider.gameObject.layer)) != 0))
                        errors.Add($"{item.name} ({item.GetType().Name}) has no enabled collider in the player's interaction mask.");
                }
            }
        }

        static void ValidateMenu(GameObject[] roots, string path)
        {
            var menu = Single<MainMenuUI>(roots, path);
            Require(menu.mainPanel, "main menu panel");
            Require(menu.playButton, "New Game button");
            Require(menu.settingsButton, "Settings button");
            Require(menu.quitButton, "Quit button");
            if (menu.creditsButton != null || menu.creditsPanel != null || menu.creditsBackButton != null)
            {
                Require(menu.creditsButton, "Credits button");
                Require(menu.creditsPanel, "Credits panel");
                Require(menu.creditsBackButton, "Credits back button");
            }
            if (menu.gameScene != "Morning") throw new InvalidOperationException("New Game must load Morning.");
        }

        static void ValidateManagers(GameObject[] roots, string path)
        {
            var game = Single<GameManager>(roots, path);
            Require(game.playerEconomy, "GameManager economy");
            Require(game.playerTransform, "Player transform");
            var player = Single<PlayerController>(roots, path);
            if (game.playerTransform != player.transform || game.playerEconomy != Single<PlayerEconomy>(roots, path))
                throw new InvalidOperationException("GameManager is not linked to Morning's player and economy.");
            if (!player.CompareTag("Player") || player.gameObject.layer != LayerMask.NameToLayer("Player"))
                throw new InvalidOperationException("Powar requires the Player tag and layer.");
            Require(player.GetComponent<Rigidbody>(), "player Rigidbody");
            if (!AccessibleColliders(player).Any(collider => !collider.isTrigger))
                throw new InvalidOperationException("Player requires a solid collider.");
            var input = player.GetComponent<PlayerInput>();
            Require(input, "PlayerInput");
            Require(input.actions, "player Input Actions");
            foreach (string action in new[] { "Move", "Sprint", "Sneak", "Interact", "Hide" })
                if (input.actions.FindAction(action) == null)
                    throw new InvalidOperationException($"PlayerInput is missing {action}.");
            RequireAnimator(player.GetComponent<Animator>(), player.name,
                ("Speed", AnimatorControllerParameterType.Float), ("IsSneaking", AnimatorControllerParameterType.Bool),
                ("IsHiding", AnimatorControllerParameterType.Bool), ("IsCarrying", AnimatorControllerParameterType.Bool));
            Require(game.playerTransform.GetComponent<FlashlightController>(), "Player flashlight");
            Require(game.playerTransform.GetComponent<FootstepSystem>(), "Player footsteps");
            Single<StoryManager>(roots, path);
            Single<DaySummaryUI>(roots, path);
            Single<RestaurantReputation>(roots, path);
            Single<ScreenFader>(roots, path);
            Single<DayManager>(roots, path);
            Single<AudioManager>(roots, path);
            Single<GameHUD>(roots, path);
            var night = Single<NightManager>(roots, path);
            Require(night.AlleyForager, "NightManager story forager");
            if (game.InspectorWaypoints == null || game.InspectorWaypoints.Length < 2
                || game.InspectorWaypoints.Any(point => point == null || point.gameObject.scene != game.gameObject.scene
                    || point.GetComponentInParent<Canvas>(true) != null))
                throw new InvalidOperationException("Corbo requires an arrival point and a kitchen route in Morning.");
            Single<EndingScreen>(roots, path);
            var dialogue = Single<DialogueSystem>(roots, path);
            var nodes = dialogue.dialogueAssets.Where(asset => asset != null).SelectMany(asset => asset.nodes).ToArray();
            if (dialogue.dialogueAssets.Any(asset => asset == null) || nodes.Any(node => node == null || string.IsNullOrWhiteSpace(node.id))
                || nodes.Select(node => node.id).Distinct().Count() != nodes.Length)
                throw new InvalidOperationException("Dialogue assets contain missing or duplicate node IDs.");
            var ids = new HashSet<string>(nodes.Select(node => node.id));
            foreach (var node in nodes)
                if (node.choices.Any(choice => !string.IsNullOrEmpty(choice.nextDialogueId) && !ids.Contains(choice.nextDialogueId)))
                    throw new InvalidOperationException($"Dialogue {node.id} links to an unknown next node.");
        }

        static void ValidateOrders(GameObject[] roots, string path)
        {
            var spawner = Single<ClientSpawner>(roots, path);
            Require(spawner.spawnPoint, "Customer spawn");
            Require(spawner.windowPoint, "Customer window");
            Require(spawner.exitPoint, "Customer exit");
            if (spawner.clientPrefabs.Count == 0 || spawner.clientPrefabs.Any(prefab =>
                prefab == null || prefab.GetComponent<ClientNPC>() == null))
                throw new InvalidOperationException("Customer prefabs require ClientNPC.");
            foreach (var prefab in spawner.clientPrefabs)
                RequireAnimator(prefab.GetComponentInChildren<Animator>(true), prefab.name,
                    ("IsWalking", AnimatorControllerParameterType.Bool));
            var recipeManager = Single<RecipeManager>(roots, path);
            var recipes = recipeManager.allRecipes;
            if (recipes.Count < 6 || recipes.Any(recipe => recipe == null) || recipes.Distinct().Count() != recipes.Count)
                throw new InvalidOperationException("Customer orders require at least six distinct recipes.");
            var definitions = Resources.LoadAll<IngredientData>("Ingredients");
            foreach (var recipe in recipes)
                if (recipe.requiredIngredientNames == null || recipe.requiredIngredientNames.Length == 0
                    || recipe.requiredIngredientNames.Any(name => string.IsNullOrWhiteSpace(name)
                        || !definitions.Any(ingredient => ingredient.ingredientName == name)))
                    throw new InvalidOperationException($"Recipe {recipe.name} has missing ingredient definitions.");
            var delivery = Single<DeliveryCounter>(roots, path);
            if (delivery.Spawner != spawner)
                throw new InvalidOperationException("Delivery counter is not linked to Morning's order queue.");
        }

        static void ValidateKitchen(GameObject[] roots, string path)
        {
            var dispenser = Single<PlateDispenser>(roots, path);
            if (!dispenser.isActiveAndEnabled || !dispenser.IsConfigured
                || !PrefabUtility.IsPartOfPrefabAsset(dispenser.PlatePrefab)
                || !dispenser.SpawnAnchor.IsChildOf(dispenser.transform)
                || !dispenser.VisualStackRoot.IsChildOf(dispenser.transform))
                throw new InvalidOperationException("Morning requires an active plate dispenser with a clean prefab and child anchors.");
            if (!AccessibleColliders(dispenser).Contains(dispenser.InteractionCollider)
                || !dispenser.InteractionCollider.gameObject.activeInHierarchy
                || dispenser.InteractionCollider.gameObject.layer != LayerMask.NameToLayer("Interactable"))
                throw new InvalidOperationException("Plate dispenser requires an accessible collider on the Interactable layer.");
            var stack = dispenser.VisualStackRoot;
            if (stack.GetComponentsInChildren<Renderer>(true).Length == 0
                || stack.GetComponentsInChildren<Collider>(true).Length > 0
                || stack.GetComponentsInChildren<Rigidbody>(true).Length > 0
                || stack.GetComponentsInChildren<MonoBehaviour>(true).OfType<IInteractable>().Any())
                throw new InvalidOperationException("The decorative stack requires renderers without physics or interactions.");
            if (dispenser.PlatePrefab.maxIngredients < Single<RecipeManager>(roots, path).allRecipes
                .Where(recipe => recipe != null).Select(recipe => recipe.requiredIngredientNames?.Length ?? 0).DefaultIfEmpty().Max())
                throw new InvalidOperationException("The plate prefab cannot hold the largest order.");
            var freezer = Resources.Load<GameObject>("Campaign/PF_Station_Freezer")?.GetComponent<ColdRoom>();
            if (freezer == null || freezer.parcels?.Length != 4 || freezer.parcels.Any(item => item == null)
                || freezer.grinder == null || freezer.grinder.crank == null || freezer.grinder.entrance != freezer
                || freezer.interior == null || freezer.kitchen == null
                || !freezer.GetComponentsInChildren<ColdRoom>().Any(c => c.action == ColdRoom.FreezerAction.Exit))
                throw new InvalidOperationException("Freezer, grinder or return route is incomplete.");
            var stations = All<CookingStation>(roots);
            foreach (var process in new[] { IngredientData.ProcessType.Chop, IngredientData.ProcessType.Fry, IngredientData.ProcessType.Boil })
                if (!stations.Any(station => station.stationType == process))
                    throw new InvalidOperationException($"Kitchen is missing a {process} station.");
            var dumpsters = All<Dumpster>(roots);
            if (dumpsters.Length == 0 || !All<CopNPC>(roots).Any() || !All<IngredientCabinet>(roots).Any())
                throw new InvalidOperationException("Morning requires dumpsters, police and a cupboard.");
            var economy = Single<PlayerEconomy>(roots, path);
            foreach (var dumpster in dumpsters)
                if (dumpster.searchDuration <= 0 || dumpster.maxSpoiled < dumpster.minSpoiled
                    || dumpster.spoiledIngredientPool.Any(ingredient => ingredient == null)
                    || dumpster.freshIngredientPool.Any(ingredient => ingredient == null || new IngredientPortion(ingredient).IsUnsafe)
                    || (dumpster.freshFoodChance > 0 && dumpster.freshIngredientPool.Count == 0)
                    || dumpster.spoiledIngredientPool.Any(ingredient => !new IngredientPortion(ingredient).IsUnsafe)
                    || (dumpster.spoiledIngredientPool.Count == 0 && economy.defaultSpoiledIngredient == null))
                    throw new InvalidOperationException($"{dumpster.name} has invalid loot settings.");
        }

        static void ValidateAudio(GameObject[] roots, string path)
        {
            var audio = Single<AudioManager>(roots, path);
            var entries = new SerializedObject(audio).FindProperty("sfxList");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                string key = entry.FindPropertyRelative("key").stringValue;
                if (string.IsNullOrWhiteSpace(key) || !keys.Add(key)
                    || entry.FindPropertyRelative("clip").objectReferenceValue is not AudioClip)
                    throw new InvalidOperationException($"Invalid, duplicate or clipless audio cue '{key}'.");
            }
            var required = new[] { "plate_pickup", "plate_return", "plate_place", "ingredient_pickup", "ingredient_add",
                "cook_start", "cooking_loop", "boiling_loop", "cook_done", "trash_throw", "order_success", "order_fail",
                "customer_arrive", "day_start", "night_start", "ui_confirm", "warning", "step_walk", "step_sprint",
                "step_sneak", "attack", "kill", "stealth_kill", "dumpster_open", "bribe", "inspector_fine",
                "buy_ingredients", "cabinet_open", "error", "ui_open", "battery_pickup", "flashlight_dead" };
            var missing = required.Where(key => !keys.Contains(key)).ToArray();
            if (missing.Length > 0) throw new InvalidOperationException("Missing audio cues: " + string.Join(", ", missing));
            foreach (var trash in All<TrashCan>(roots))
                if (!keys.Contains(trash.throwSfx))
                    throw new InvalidOperationException($"{trash.name} has an unknown discard audio cue.");
        }

        internal static IEnumerable<Collider> AccessibleColliders(MonoBehaviour item) =>
            item.GetComponentsInChildren<Collider>(true).Where(collider => collider.enabled
                && (collider is not MeshCollider mesh || mesh.sharedMesh != null)
                && (item is not IInteractable || collider.GetComponentInParent<IInteractable>() == item as IInteractable));

        static void RequireAnimator(Animator animator, string owner,
            params (string name, AnimatorControllerParameterType type)[] expected)
        {
            Require(animator, $"Animator on {owner}");
            Require(animator.runtimeAnimatorController, $"animation controller on {owner}");
            foreach (var parameter in expected)
                if (!AnimatorParameters(animator.runtimeAnimatorController).Any(entry => entry.name == parameter.name && entry.type == parameter.type))
                    throw new InvalidOperationException($"Animator on {owner} needs {parameter.name} ({parameter.type}).");
        }

        static AnimatorControllerParameter[] AnimatorParameters(RuntimeAnimatorController controller)
        {
            while (controller is AnimatorOverrideController overrides) controller = overrides.runtimeAnimatorController;
            return controller is UnityEditor.Animations.AnimatorController asset ? asset.parameters : Array.Empty<AnimatorControllerParameter>();
        }

        internal static T[] All<T>(GameObject[] roots) where T : Component =>
            roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        static T Single<T>(GameObject[] roots, string path) where T : Component
        {
            var found = All<T>(roots);
            if (found.Length != 1) throw new InvalidOperationException($"Expected one {typeof(T).Name} in {path}, found {found.Length}.");
            return found[0];
        }

        static void Require(Object dependency, string name)
        {
            if (dependency == null) throw new InvalidOperationException($"Missing {name}.");
        }
    }
}
