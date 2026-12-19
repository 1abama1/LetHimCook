using UnityEngine;

public sealed class CutsceneActorProxy : MonoBehaviour
{
    public CutsceneActorRole role;
    public bool isTemporaryFallbackProxy = true;
    public string intendedHeroAsset;

    private Material _bodyMaterial;
    private Material _accentMaterial;

    public static GameObject CreateStageActor(CutsceneActorCue cue, Transform parent)
    {
        var role = cue.role;
        if (cue.model != null)
            return SpawnAuthoredOrFallback(role, cue.model, cue.animatorController, cue.model.name, parent, cue.avatar);

        switch (role)
        {
            case CutsceneActorRole.Corbo:
                return SpawnAuthoredOrFallback(role, CampaignConfig.Active.InspectorModel,
                    CampaignConfig.Active.InspectorAnimator, "SK_Corbo", parent);
            case CutsceneActorRole.Vincenzo:
                return SpawnAuthoredOrFallback(role, null, null, "Bomzh1", parent);
            case CutsceneActorRole.Angelo:
                return SpawnAuthoredOrFallback(role, null, null, "Powar", parent);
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

    private static GameObject SpawnAuthoredOrFallback(CutsceneActorRole role, GameObject prefab,
        RuntimeAnimatorController controller, string intendedAsset, Transform parent, Avatar avatar = null)
    {
        if (prefab != null)
        {
            var instance = Instantiate(prefab, parent);
            instance.name = $"CutsceneActor_{role}";
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            if (role == CutsceneActorRole.Angelo)
            {
                // Keep work tools out of the staged conversations.
                foreach (var child in instance.GetComponentsInChildren<Transform>(true))
                    if (child.name == "KNIFE") child.gameObject.SetActive(false);

                // Match the facing scale on the playable Powar prefab.
                var scale = instance.transform.localScale;
                instance.transform.localScale = new Vector3(scale.x, scale.y, -Mathf.Abs(scale.z));
            }
            var anim = instance.GetComponentInChildren<Animator>();
            if (anim == null && controller != null) anim = instance.AddComponent<Animator>();
            if (anim != null)
            {
                if (controller != null) anim.runtimeAnimatorController = controller;
                if (avatar != null) anim.avatar = avatar;
                anim.applyRootMotion = false;
                anim.updateMode = AnimatorUpdateMode.UnscaledTime;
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
        var bodyMat = proxy._bodyMaterial = new Material(shader) { color = bodyColor, hideFlags = HideFlags.DontSave };
        var accentMat = proxy._accentMaterial = new Material(shader) { color = accentColor, hideFlags = HideFlags.DontSave };

        bool child = role == CutsceneActorRole.Beatrice;
        float shoulderWidth = child ? 0.28f : 0.40f;
        float headWidth = height * 0.15f;
        Primitive(PrimitiveType.Capsule, "Coat", root.transform,
            new Vector3(0f, height * 0.55f, 0f), new Vector3(shoulderWidth, height * 0.225f, 0.25f), bodyMat);
        Primitive(PrimitiveType.Capsule, "Neck", root.transform,
            new Vector3(0f, height * 0.78f, 0f), new Vector3(headWidth * 0.55f, height * 0.075f, headWidth * 0.55f), accentMat);
        Primitive(PrimitiveType.Sphere, "Head", root.transform,
            new Vector3(0f, height * 0.89f, 0f), new Vector3(headWidth, height * 0.22f, headWidth), accentMat);

        foreach (float side in new[] { -1f, 1f })
        {
            float footX = side * shoulderWidth * 0.23f;
            Primitive(PrimitiveType.Capsule, "Leg", root.transform,
                new Vector3(footX, height * 0.24f, 0f), new Vector3(shoulderWidth * 0.36f, height * 0.21f, 0.16f), bodyMat);
            Primitive(PrimitiveType.Capsule, "Shoe", root.transform,
                new Vector3(footX, height * 0.042f, 0.035f), new Vector3(shoulderWidth * 0.39f, height * 0.035f, 0.24f), bodyMat);
            var arm = Primitive(PrimitiveType.Capsule, "Sleeve", root.transform,
                new Vector3(side * shoulderWidth * 0.53f, height * 0.56f, 0f),
                new Vector3(shoulderWidth * 0.34f, height * 0.15f, 0.14f), bodyMat);
            arm.transform.localRotation = Quaternion.Euler(addHatAndCane && side > 0f ? -22f : 0f, 0f, side * 10f);
        }

        if (addHatAndCane)
        {
            Primitive(PrimitiveType.Cylinder, "FedoraBrim", root.transform,
                new Vector3(0f, height * 0.965f, 0f), new Vector3(0.39f, 0.018f, 0.35f), bodyMat);
            Primitive(PrimitiveType.Cylinder, "FedoraCrown", root.transform,
                new Vector3(0f, height, 0f), new Vector3(0.24f, 0.07f, 0.23f), bodyMat);
            Primitive(PrimitiveType.Cylinder, "Cane", root.transform,
                new Vector3(0.27f, height * 0.235f, 0.17f), new Vector3(0.025f, height * 0.235f, 0.025f), accentMat);
        }

        if (addCigaretteEmber)
        {
            var ember = Primitive(PrimitiveType.Sphere, "CigaretteEmber", root.transform,
                new Vector3(0.12f, height * 0.85f, 0.15f), Vector3.one * 0.045f, accentMat);
            var light = ember.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = accentColor;
            light.range = 1.6f;
            light.intensity = 0.55f;
        }

        return root;
    }

    private void OnDestroy()
    {
        if (_bodyMaterial != null) Destroy(_bodyMaterial);
        if (_accentMaterial != null) Destroy(_accentMaterial);
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent,
        Vector3 localPos, Vector3 localScale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (go.TryGetComponent<Collider>(out var col))
        {
            col.enabled = false;
            Destroy(col);
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
}
