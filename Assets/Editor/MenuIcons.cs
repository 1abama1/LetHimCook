using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Render stock and order sprites from the same prefabs the kitchen uses.
public static class MenuIcons
{
    const string Output = "Assets/Models/Cellar/";
    const int RenderSize = 256;
    const int IconSize = 96;

    [MenuItem("Tools/Let Him Cook/Bake menu icons")]
    public static void Bake()
    {
        var plate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tarelka (2).prefab");
        var stock = Resources.LoadAll<IngredientData>("Ingredients")
            .Append(Resources.Load<IngredientData>("Campaign/SealedBatch"));
        foreach (var ingredient in stock.Where(item => item != null && item.modelPrefab != null))
        {
            var rotation = ingredient.modelUsesWorldUnits ? Quaternion.identity : Quaternion.Euler(ingredient.playerHoldRotation);
            ingredient.sprite = BakeIcon(ingredient.name, ingredient.modelPrefab, rotation, ingredient.tintColor, null);
            EditorUtility.SetDirty(ingredient);
        }

        foreach (string id in AssetDatabase.FindAssets("t:RecipeData", new[] { "Assets/Recipes" }))
        {
            var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(AssetDatabase.GUIDToAssetPath(id));
            if (recipe.platedModel == null) continue;
            recipe.icon = BakeIcon(recipe.name, recipe.platedModel, Quaternion.identity, Color.white, plate);
            EditorUtility.SetDirty(recipe);
        }

        AssetDatabase.SaveAssets();
    }

    static Sprite BakeIcon(string id, GameObject model, Quaternion rotation, Color tint, GameObject plate)
    {
        var preview = new PreviewRenderUtility();
        Texture2D onBlack = null;
        Texture2D onWhite = null;
        Texture2D icon = null;
        try
        {
            var food = preview.InstantiatePrefabInScene(model);
            food.transform.SetPositionAndRotation(Vector3.zero, rotation);
            if (tint != Color.white)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", tint);
                block.SetColor("_Color", tint);
                foreach (var renderer in food.GetComponentsInChildren<Renderer>())
                    renderer.SetPropertyBlock(block);
            }

            Bounds bounds = BoundsOf(food);
            if (plate != null)
            {
                var dish = preview.InstantiatePrefabInScene(plate);
                dish.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-90, 0, 0));
                var plateBounds = BoundsOf(dish);
                dish.transform.localScale *= 0.58f / plateBounds.size.x;
                plateBounds = BoundsOf(dish);
                food.transform.position = new Vector3(plateBounds.center.x, plateBounds.max.y, plateBounds.center.z);
                bounds = BoundsOf(food);
                bounds.Encapsulate(plateBounds);
            }

            var camera = preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.orthographic = true;
            float size = bounds.extents.magnitude;
            camera.orthographicSize = size * 1.08f;
            camera.nearClipPlane = size * 0.1f;
            camera.farClipPlane = size * 12f;
            var direction = new Vector3(0.42f, 0.88f, -0.62f).normalized;
            camera.transform.position = bounds.center + direction * size * 5f;
            camera.transform.LookAt(bounds.center);

            preview.ambientColor = new Color(0.57f, 0.61f, 0.67f);
            preview.lights[0].intensity = 1.55f;
            preview.lights[0].transform.rotation = Quaternion.Euler(48, -32, 0);
            preview.lights[1].intensity = 0.7f;
            preview.lights[1].transform.rotation = Quaternion.Euler(29, 151, 0);

            // Reconstruct alpha from two renders so edge pixels keep the food's
            // color when the icon is shown over a light or dark UI.
            onBlack = Render(preview, Color.black);
            onWhite = Render(preview, Color.white);
            if (onBlack == null || onWhite == null) throw new InvalidDataException($"Preview unavailable for {id}");
            icon = CropSilhouette(onBlack, onWhite, id);
            string path = Output + "T_Model_" + id + ".png";
            File.WriteAllBytes(path, icon.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        finally
        {
            if (icon != null) Object.DestroyImmediate(icon);
            if (onBlack != null) Object.DestroyImmediate(onBlack);
            if (onWhite != null) Object.DestroyImmediate(onWhite);
            preview.Cleanup();
        }
    }

    static Bounds BoundsOf(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new InvalidDataException($"No renderers in {model.name}");
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    static Texture2D Render(PreviewRenderUtility preview, Color background)
    {
        preview.camera.backgroundColor = background;
        preview.BeginStaticPreview(new Rect(0, 0, RenderSize, RenderSize));
        preview.Render(true, false);
        return preview.EndStaticPreview();
    }

    static Texture2D CropSilhouette(Texture2D onBlack, Texture2D onWhite, string id)
    {
        var pixels = onBlack.GetPixels32();
        var light = onWhite.GetPixels32();
        int width = onBlack.width;
        int height = onBlack.height;
        if (pixels[0].r > 5 || light[0].r < 245)
            throw new InvalidDataException($"Preview did not preserve both backgrounds for {id}");

        int left = width, bottom = height, right = -1, top = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int index = y * width + x;
                var dark = pixels[index];
                var white = light[index];
                float alpha = Mathf.Clamp01(1f - ((white.r - dark.r) + (white.g - dark.g) + (white.b - dark.b)) / 765f);
                if (alpha < 0.04f)
                {
                    pixels[index] = new Color32(0, 0, 0, 0);
                    continue;
                }

                byte Restore(byte channel) => (byte)Mathf.Clamp(Mathf.RoundToInt(channel / alpha), 0, 255);
                pixels[index] = new Color32(Restore(dark.r), Restore(dark.g), Restore(dark.b),
                    (byte)Mathf.RoundToInt(alpha * 255f));
                left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y);
                right = Mathf.Max(right, x); top = Mathf.Max(top, y);
            }

        if (left >= right || bottom >= top || right - left > width - 4 || top - bottom > height - 4)
            throw new InvalidDataException($"Missing or clipped model silhouette for {id}");

        float scale = (IconSize - 10f) / Mathf.Max(right - left + 1, top - bottom + 1);
        var result = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
        var centered = new Color32[IconSize * IconSize];
        for (int y = 0; y < IconSize; y++)
            for (int x = 0; x < IconSize; x++)
            {
                int sx = Mathf.RoundToInt((left + right) * 0.5f + (x - (IconSize - 1) * 0.5f) / scale);
                int sy = Mathf.RoundToInt((bottom + top) * 0.5f + (y - (IconSize - 1) * 0.5f) / scale);
                if (sx >= left && sx <= right && sy >= bottom && sy <= top)
                    centered[y * IconSize + x] = pixels[sy * width + sx];
            }
        result.SetPixels32(centered);
        result.Apply();
        return result;
    }
}
