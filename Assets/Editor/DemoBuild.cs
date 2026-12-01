using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LetHimCook.Editor
{
    public static class DemoBuild
    {
        const string Menu = "Assets/Scenes/MainMenu.unity";
        const string Gameplay = "Assets/Scenes/Morning.unity";
        const string Output = "Builds/Windows/LetHimCook-Demo/LetHimCook.exe";

        [MenuItem("Tools/Let Him Cook/Validate Demo")]
        public static void ValidateDemo()
        {
            var enabled = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (!enabled.SequenceEqual(new[] { Menu, Gameplay }))
                throw new InvalidOperationException("The enabled scenes must be MainMenu followed by Morning.");

            ValidateConfiguration(CampaignConfig.ShowcaseResource);
            ValidateConfiguration(CampaignConfig.StandardResource);

            foreach (var path in enabled)
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { ValidateScene(scene); }
                finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
            }

            Debug.Log("Validated both campaign assets and the MainMenu and Morning scenes.");
        }

        [MenuItem("Tools/Let Him Cook/Build Windows x64")]
        public static void BuildWindows()
        {
            ValidateDemo();
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Menu, Gameplay },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows build {report.summary.result} ({report.summary.totalErrors} errors).");
            Debug.Log($"Windows x64 build written to {Path.GetFullPath(Output)}");
        }

        static void ValidateConfiguration(string path)
        {
            var config = Resources.Load<CampaignConfig>(path);
            if (config == null) throw new InvalidOperationException($"Missing campaign asset {path}.");
            if (config.StartingInventory == null || config.StartingInventory.Length != 5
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

        static void ValidateScene(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var item in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) > 0)
                    throw new InvalidOperationException($"Missing script on {item.name} in {scene.path}.");
            if (All<EventSystem>(roots).Count(system => system.isActiveAndEnabled) != 1)
                throw new InvalidOperationException($"Expected one active EventSystem in {scene.path}.");
            if (scene.path == Menu)
            {
                var menu = Single<MainMenuUI>(roots, scene.path);
                Require(menu.playButton, "New Game button");
                Require(menu.settingsButton, "Settings button");
                Require(menu.creditsButton, "Credits button");
                Require(menu.quitButton, "Quit button");
                if (menu.gameScene != "Morning") throw new InvalidOperationException("New Game must load Morning.");
                return;
            }

            var game = Single<GameManager>(roots, scene.path);
            Require(game.playerEconomy, "GameManager economy");
            Require(game.playerTransform, "Player transform");
            Require(game.playerTransform.GetComponent<PlayerController>(), "Player controller");
            Require(game.playerTransform.GetComponent<FlashlightController>(), "Player flashlight");
            Require(game.playerTransform.GetComponent<FootstepSystem>(), "Player footsteps");
            Single<StoryManager>(roots, scene.path);
            Single<PlayerEconomy>(roots, scene.path);
            Single<ScreenFader>(roots, scene.path);
            Single<DayManager>(roots, scene.path);
            var night = Single<NightManager>(roots, scene.path);
            Require(night.AlleyForager, "NightManager story forager");
            Single<EndingScreen>(roots, scene.path);
            Single<DialogueSystem>(roots, scene.path);

            var spawner = Single<ClientSpawner>(roots, scene.path);
            Require(spawner.spawnPoint, "Customer spawn");
            Require(spawner.windowPoint, "Customer window");
            Require(spawner.exitPoint, "Customer exit");
            if (spawner.clientPrefabs.Count == 0 || spawner.clientPrefabs.Any(prefab =>
                prefab == null || prefab.GetComponent<ClientNPC>() == null))
                throw new InvalidOperationException("Customer prefabs require ClientNPC.");
            var recipeManager = Single<RecipeManager>(roots, scene.path);
            if (recipeManager.allRecipes.Count != 3 || recipeManager.allRecipes.Any(recipe => recipe == null))
                throw new InvalidOperationException("The three core recipes must be registered.");
            Require(Single<DeliveryCounter>(roots, scene.path).plateReturnAnchor, "Plate return anchor");
            if (!All<Countertop>(roots).Any(counter => counter.autoSpawnPlate && counter.defaultPlatePrefab != null))
                throw new InvalidOperationException("Kitchen requires a reusable plate.");
            if (!All<CookingStation>(roots).Any(station => station.stationType == IngredientData.ProcessType.Fry)
                || !All<CookingStation>(roots).Any(station => station.stationType == IngredientData.ProcessType.Boil))
                throw new InvalidOperationException("Kitchen requires a fryer and a boiler.");
            if (!All<Dumpster>(roots).Any() || !All<CopNPC>(roots).Any() || !All<IngredientCabinet>(roots).Any())
                throw new InvalidOperationException("Morning requires dumpsters, police and a cupboard.");
        }

        static T[] All<T>(GameObject[] roots) where T : Component =>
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
