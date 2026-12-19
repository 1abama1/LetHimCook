using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

namespace LetHimCook.Editor
{
    public static class ProductionAudit
    {
        public static void Verify()
        {
            Inspect();
            CellarArt.Bake();
            CampaignStudy.Run();
            DemoConfiguration.Configure();
            DemoConfiguration.Configure();
            DemoBuild.ValidateDemo();
        }

        [MenuItem("Tools/Let Him Cook/Report scene inventory")]
        public static void Inspect()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (setup.Any(s => UnityEngine.SceneManagement.SceneManager.GetSceneByPath(s.path).isDirty))
                throw new InvalidOperationException("Save scene changes before auditing.");
            using var log = new StreamWriter("Logs/scene-inventory.txt");
            log.WriteLine($"{Application.unityVersion} {EditorUserBuildSettings.activeBuildTarget} {GraphicsSettings.defaultRenderPipeline}");
            try
            {
                foreach (var file in Directory.GetFiles("Assets/Scenes", "*.unity"))
                {
                    var scene = EditorSceneManager.OpenScene(file);
                    var objects = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                    var parts = objects.SelectMany(t => t.GetComponents<Component>()).ToArray();
                    log.WriteLine($"SCENE {scene.name} objects {objects.Length} missing scripts {parts.Count(c => c == null)} null materials {parts.OfType<Renderer>().Sum(r => r.sharedMaterials.Count(m => m == null))}");
                    foreach (var g in parts.Where(c => c != null).GroupBy(c => c.GetType().Name).OrderBy(g => g.Key))
                        log.Write($"{g.Key}={g.Count()} ");
                    log.WriteLine();
                    foreach (var t in objects)
                    {
                        log.WriteLine($"NODE {t.parent?.name}/{t.name} {t.position:F2} {LayerMask.LayerToName(t.gameObject.layer)} {t.tag}");
                        foreach (var c in t.GetComponents<Collider>())
                            log.WriteLine($"COL {t.name} {c.GetType().Name} trigger {c.isTrigger} {c.bounds.center:F2} {c.bounds.size:F2}");
                        if (t.TryGetComponent(out Camera camera))
                            log.WriteLine($"CAM {camera.name} ortho {camera.orthographic} size {camera.orthographicSize} fov {camera.fieldOfView} {t.eulerAngles}");
                        if (t.TryGetComponent(out Animator animator))
                            log.WriteLine($"ANIM {t.name} {animator.runtimeAnimatorController} rootMotion {animator.applyRootMotion}");
                        if (t.TryGetComponent(out Rigidbody body))
                            log.WriteLine($"BODY {t.name} {body.collisionDetectionMode} {body.interpolation} kinematic {body.isKinematic}");
                        foreach (var component in t.GetComponents<MonoBehaviour>().Where(m => m != null))
                        {
                            var it = new SerializedObject(component).GetIterator();
                            while (it.Next(true))
                                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && it.objectReferenceInstanceIDValue != 0)
                                    log.WriteLine($"BROKEN {t.name} {component.GetType().Name} {it.propertyPath}");
                        }
                    }
                }
                foreach (var path in AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)))
                    foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (obj is Mesh mesh) log.WriteLine($"MESH {path} {mesh.name} {mesh.triangles.Length/3} tris {mesh.bindposes.Length} bones");
                        if (obj is AnimationClip clip) log.WriteLine($"CLIP {path} {clip.name} {clip.length:F2}s");
                    }
            }
            finally
            {
                if (setup.Any(s => s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
