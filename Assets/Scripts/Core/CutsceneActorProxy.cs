using UnityEngine;

public sealed class CutsceneActorProxy : MonoBehaviour
{
    public CutsceneActorRole role;
    public bool isTemporaryFallbackProxy = true;
    public string intendedHeroAsset;

    public static GameObject CreateStageActor(CutsceneActorRole role, Transform parent)
    {
        switch (role)
        {
            case CutsceneActorRole.Corbo:
                return SpawnAuthoredOrFallback(role, CampaignConfig.Active.InspectorModel,
                    CampaignConfig.Active.InspectorAnimator, "SK_Corbo", parent);
            case CutsceneActorRole.Vincenzo:
                return SpawnAuthoredOrFallback(role, LoadAssetModel("Assets/Models/Bomg/Bomzh1.fbx"),
                    null, "Bomzh1", parent);
            case CutsceneActorRole.Angelo:
                return SpawnAuthoredOrFallback(role, LoadAssetModel("Assets/Models/Cook/Powar.fbx"),
                    null, "Powar", parent);
            case CutsceneActorRole.Pasquale:
                return CreateFallbackProxy(role, "SK_Pasquale (Pinstripes, fedora, cane)", parent,
                    1.85f, new Color(0.11f, 0.10f, 0.12f), new Color(0.72f, 0.56f, 0.30f), addHatAndCane: true);
            case CutsceneActorRole.Lorenzo:
                return CreateFallbackProxy(role, "SK_Lorenzo (1940s suit, green eye glow, cigarette)", parent,
                    1.80f, new Color(0.06f, 0.07f, 0.08f), new Color(0.26f, 0.78f, 0.42f), addCigaretteEmber: true);
            case CutsceneActorRole.Felicia:
                return CreateFallbackProxy(role, "SK_Felicia (Cardigan, floral dress)", parent,
                    1.65f, new Color(0.45f, 0.28f, 0.24f), new Color(0.84f, 0.72f, 0.60f));
            case CutsceneActorRole.Beatrice:
                return CreateFallbackProxy(role, "SK_Beatrice (Age 8 pinafore, cloth doll)", parent,
                    1.25f, new Color(0.56f, 0.52f, 0.44f), new Color(0.88f, 0.78f, 0.66f));
            default:
                return CreateFallbackProxy(role, "Temporary Proxy", parent, 1.7f, Color.gray, Color.white);
        }
    }

    private static GameObject LoadAssetModel(string assetPath)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
#else
        return null;
#endif
    }

    private static GameObject SpawnAuthoredOrFallback(CutsceneActorRole role, GameObject prefab,
        RuntimeAnimatorController controller, string intendedAsset, Transform parent)
    {
        if (prefab != null)
        {
            var instance = Instantiate(prefab, parent);
            instance.name = $"CutsceneActor_{role}";
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            var anim = instance.GetComponentInChildren<Animator>();
            if (anim != null && controller != null)
            {
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
            }
            var marker = instance.AddComponent<CutsceneActorProxy>();
            marker.role = role;
            marker.isTemporaryFallbackProxy = false;
            marker.intendedHeroAsset = intendedAsset;
            return instance;
        }
        return CreateFallbackProxy(role, intendedAsset, parent, 1.75f, new Color(0.22f, 0.24f, 0.26f), Color.white);
    }

    private static GameObject CreateFallbackProxy(CutsceneActorRole role, string intendedAsset, Transform parent,
        float height, Color bodyColor, Color accentColor, bool addHatAndCane = false, bool addCigaretteEmber = false)
    {
        // Explicit temporary silhouette proxy until dedicated hero SK_ rigs are delivered.
        var root = new GameObject($"CutsceneActorProxy_{role}");
        root.transform.SetParent(parent, false);

        var proxy = root.AddComponent<CutsceneActorProxy>();
        proxy.role = role;
        proxy.isTemporaryFallbackProxy = true;
        proxy.intendedHeroAsset = intendedAsset;

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var bodyMat = new Material(shader) { color = bodyColor, hideFlags = HideFlags.DontSave };
        var accentMat = new Material(shader) { color = accentColor, hideFlags = HideFlags.DontSave };

        float torsoHeight = height * 0.52f;
        var torso = Primitive(PrimitiveType.Capsule, "SilhouetteTorso", root.transform,
            new Vector3(0f, torsoHeight * 0.65f, 0f), new Vector3(0.42f, torsoHeight * 0.55f, 0.30f), bodyMat);
        torso.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        var head = Primitive(PrimitiveType.Sphere, "SilhouetteHead", root.transform,
            new Vector3(0f, height * 0.86f, 0f), Vector3.one * (height * 0.16f), accentMat);
        head.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        if (addHatAndCane)
        {
            Primitive(PrimitiveType.Cylinder, "FedoraBrim", root.transform,
                new Vector3(0f, height * 0.94f, 0f), new Vector3(0.42f, 0.02f, 0.42f), bodyMat);
            Primitive(PrimitiveType.Cylinder, "CaneProxy", root.transform,
                new Vector3(0.32f, height * 0.25f, 0.18f), new Vector3(0.03f, height * 0.25f, 0.03f), accentMat);
        }

        if (addCigaretteEmber)
        {
            var ember = Primitive(PrimitiveType.Sphere, "CigaretteEmber", root.transform,
                new Vector3(0.14f, height * 0.82f, 0.20f), Vector3.one * 0.045f, accentMat);
            var light = ember.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = accentColor;
            light.range = 1.6f;
            light.intensity = 1.4f;
        }

        return root;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent,
        Vector3 localPos, Vector3 localScale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (go.TryGetComponent<Collider>(out var col)) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
}
