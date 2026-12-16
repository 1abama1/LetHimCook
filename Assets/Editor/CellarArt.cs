using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Bake low-poly food and cellar props once. Gameplay instantiates only saved assets.
public static class CellarArt
{
    const string Folder = "Assets/Models/Cellar/";
    static Material steel, enamel, ink, brass, red, frost, dough;
    static Material Finish(string name, string hex)
    {
        string path = Folder + "M_" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        ColorUtility.TryParseHtmlString("#" + hex, out var color);
        material.color = color;
        material.SetFloat("_Smoothness", 0.24f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // One mesh per prop with flat normals and material slots shared across the set.
    sealed class Form
    {
        readonly List<Vector3> points = new();
        readonly List<Material> colors = new();
        readonly List<List<int>> faces = new();
        void Quad(Material color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int index = colors.IndexOf(color);
            if (index < 0) { index = colors.Count; colors.Add(color); faces.Add(new()); }
            int n = points.Count;
            points.AddRange(new[]{a,b,c,d});
            faces[index].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        }

        public void Panel(Material color, Vector3 center, Vector3 size, float angle = 0)
        {
            var rotation = Quaternion.Euler(0,angle,0);
            Vector3 P(int x, int y, int z) => center + rotation * Vector3.Scale(size * 0.5f, new Vector3(x,y,z));
            for (int k = -1; k <= 1; k += 2)
            {
                Quad(color,P(k,-1,-k),P(k,1,-k),P(k,1,k),P(k,-1,k));
                Quad(color,P(-k,k,-1),P(-k,k,1),P(k,k,1),P(k,k,-1));
                Quad(color,P(-k,-1,k),P(k,-1,k),P(k,1,k),P(-k,1,k));
            }
        }

        public void Ring(Material color, Vector3 center, float bottom, float top, float height, bool forward = false, int sides = 10, bool inward = false)
        {
            Vector3 P(int n, float r, float y)
            {
                float a = n * 2 * Mathf.PI / sides;
                Vector3 v = new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                return center + (forward ? Quaternion.Euler(-90,0,0)*v : v);
            }
            for (int i = 0; i < sides; i++)
            {
                var a = P(i, bottom, 0);
                var b = P(i, top, height);
                var c = P(i + 1, top, height);
                var d = P(i + 1, bottom, 0);
                if (inward) Quad(color, d, c, b, a);
                else Quad(color, a, b, c, d);
            }
        }

        public GameObject Bake(string id, Transform parent, Vector3 position)
        {
            var go = new GameObject(id, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var path = Folder + "SM_" + id + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.subMeshCount = colors.Count;
            for (int i=0; i<faces.Count; i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = colors.ToArray();
            return go;
        }
    }

    public static void BakeChoppedTomatoVisuals()
    {
        foreach (bool unsafeStock in new[] { false, true })
        {
            var skin = unsafeStock ? Finish("BruisedTomatoSkin", "627337") : Finish("TomatoSkin", "A62D21");
            var flesh = unsafeStock ? Finish("BruisedTomatoFlesh", "A5AA63") : Finish("TomatoFlesh", "F07052");
            var seeds = Finish("TomatoSeeds", "FFDA91");
            var chopped = new Form();
            // Five separate wedges, with a dark skin and visible cut faces.
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 0.4f;
                var center = new Vector3(Mathf.Sin(angle) * 0.092f, 0, Mathf.Cos(angle) * 0.092f);
                float yaw = angle * Mathf.Rad2Deg;
                chopped.Panel(skin, center + Vector3.up * 0.021f, new(0.08f, 0.042f, 0.070f), yaw);
                chopped.Panel(flesh, center + Vector3.up * 0.043f, new(0.070f, 0.012f, 0.057f), yaw);
                var inset = Quaternion.Euler(0, yaw, 0) * new Vector3(0.013f, 0.051f, -0.006f);
                chopped.Panel(seeds, center + inset, new(0.012f, 0.004f, 0.008f), yaw + 24f);
                chopped.Panel(seeds, center + new Vector3(-inset.x, inset.y, -inset.z), new(0.009f, 0.004f, 0.008f), yaw - 17f);
            }
            string variant = unsafeStock ? "Poisonous" : "Fresh";
            var ingredient = Resources.Load<IngredientData>("Ingredients/Ing_Tomato_" + variant);
            ingredient.choppedModelPrefab = SaveFood(chopped, "ChoppedTomato_" + variant);
            EditorUtility.SetDirty(ingredient);
        }
        AssetDatabase.SaveAssets();
    }

    static GameObject SaveFood(Form shape, string id)
    {
        var model = shape.Bake(id, null, Vector3.zero);
        var prefab = PrefabUtility.SaveAsPrefabAsset(model, Folder + "PF_Food_" + id + ".prefab");
        Object.DestroyImmediate(model);
        return prefab;
    }

    static void Portion(bool pasta)
    {
        string id = pasta ? "Pasta" : "Passata";
        var shape = new Form();
        if (pasta)
        {
            shape.Ring(enamel, Vector3.zero, 0.11f, 0.19f, 0.085f);
            shape.Ring(frost, new(0, 0.085f, 0), 0.19f, 0.165f, 0.008f);
            shape.Ring(brass, new(0, 0.093f, 0), 0.165f, 0.07f, 0.038f);
            Noodles(shape, 0.105f);
        }
        else
        {
            shape.Ring(red, Vector3.zero, 0.097f, 0.097f, 0.21f, sides: 8);
            shape.Ring(frost, new(0, 0.065f, 0), 0.099f, 0.099f, 0.08f, sides: 8);
            shape.Ring(steel, new(0, 0.21f, 0), 0.103f, 0.103f, 0.025f, sides: 8);
            shape.Ring(steel, new(0, 0.235f, 0), 0.103f, 0, 0, sides: 8);
        }
        var ingredient = Resources.Load<IngredientData>("Ingredients/Ing_" + id);
        ingredient.modelPrefab = SaveFood(shape, id);
        ingredient.modelUsesWorldUnits = true;
        EditorUtility.SetDirty(ingredient);
    }

    static void Noodles(Form shape, float y)
    {
        for (int i = 0; i < 15; i++)
        {
            float angle = i * 2.39996f;
            float radius = 0.108f * Mathf.Sqrt(i / 15f);
            var center = new Vector3(Mathf.Cos(angle) * radius, y + 0.007f * (i % 4), Mathf.Sin(angle) * radius);
            shape.Panel(i % 3 == 0 ? brass : dough, center, new(0.13f, 0.018f, 0.022f), i * 47f);
        }
    }

    static void Dish(string recipeId, Form shape)
    {
        var recipe = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Recipes/Recipe_" + recipeId + ".asset");
        recipe.platedModel = SaveFood(shape, "Dish_" + recipeId);
        EditorUtility.SetDirty(recipe);
    }

    public static void BakeVodkaVisuals()
    {
        BakeVodkaModels();
        AssetDatabase.SaveAssets();
    }

    static void BakeVodkaModels()
    {
        var glass = Finish("VodkaBottleGlass", "285267");
        var rim = Finish("VodkaGlassRim", "BFDDE0");
        var liquid = Finish("VodkaLiquid", "6A9FAE");
        var label = Finish("VodkaLabel", "D6C29A");
        var seal = Finish("VodkaSeal", "813B2D");

        var bottle = new Form();
        bottle.Ring(glass, Vector3.zero, 0.091f, 0.111f, 0.027f, sides: 8);
        bottle.Ring(glass, new(0, 0.027f, 0), 0.111f, 0.111f, 0.191f, sides: 8);
        bottle.Ring(label, new(0, 0.075f, 0), 0.112f, 0.112f, 0.095f, sides: 8);
        bottle.Ring(seal, new(0, 0.12f, 0), 0.113f, 0.113f, 0.018f, sides: 8);
        bottle.Ring(glass, new(0, 0.218f, 0), 0.111f, 0.048f, 0.058f, sides: 8);
        bottle.Ring(glass, new(0, 0.276f, 0), 0.048f, 0.048f, 0.082f, sides: 8);
        bottle.Ring(seal, new(0, 0.358f, 0), 0.055f, 0.055f, 0.035f, sides: 8);
        bottle.Ring(label, new(0, 0.393f, 0), 0.055f, 0, 0, sides: 8);
        var ingredient = Resources.Load<IngredientData>("Ingredients/Ing_Vodka");
        ingredient.modelPrefab = SaveFood(bottle, "VodkaBottle");
        ingredient.modelUsesWorldUnits = true;
        EditorUtility.SetDirty(ingredient);

        var shot = new Form();
        shot.Ring(glass, Vector3.zero, 0.074f, 0.109f, 0.131f, sides: 8);
        shot.Ring(rim, new(0, 0.131f, 0), 0.109f, 0.092f, 0.008f, sides: 8);
        // Face inward from the rim toward the visible liquid surface.
        shot.Ring(glass, new(0, 0.107f, 0), 0.085f, 0.092f, 0.032f, sides: 8, inward: true);
        shot.Ring(liquid, new(0, 0.107f, 0), 0.085f, 0, 0, sides: 8);
        Dish("Vodka", shot);
    }

    public static void BakeFoodVisuals()
    {
        enamel = Finish("Enamel", "215D22");
        steel = Finish("Zinc", "57666B");
        ink = Finish("Olive", "111401");
        brass = Finish("Brass", "B78D4E");
        red = Finish("SanMarzano", "A82015");
        frost = Finish("Frost", "ACBEC0");
        dough = Finish("Semolina", "EDD19A");
        var crust = Finish("BunCrust", "D89346");
        var seared = Finish("SearedPatty", "673B29");
        var lettuce = Finish("Lettuce", "70A54D");
        var cucumber = Finish("CucumberFlesh", "AED47B");
        var sauce = Finish("SimmeredTomato", "BF3722");

        Portion(true);
        Portion(false);

        var burger = new Form();
        burger.Ring(crust, Vector3.zero, 0.135f, 0.16f, 0.04f);
        burger.Ring(seared, new(0, 0.04f, 0), 0.16f, 0.161f, 0.041f);
        burger.Ring(red, new(0, 0.081f, 0), 0.162f, 0.162f, 0.017f);
        burger.Ring(lettuce, new(0, 0.098f, 0), 0.168f, 0.168f, 0.012f);
        burger.Ring(crust, new(0, 0.11f, 0), 0.164f, 0.137f, 0.052f);
        burger.Ring(crust, new(0, 0.162f, 0), 0.137f, 0.069f, 0.026f);
        burger.Ring(crust, new(0, 0.188f, 0), 0.069f, 0f, 0.008f);
        for (int i = 0; i < 7; i++)
            burger.Panel(dough, new(Mathf.Cos(i * 2.4f) * 0.052f, 0.191f, Mathf.Sin(i * 2.4f) * 0.052f),
                new(0.02f, 0.006f, 0.008f), i * 31f);
        Dish("Burger", burger);

        var salad = new Form();
        for (int i = 0; i < 9; i++)
        {
            float angle = i * 2.39996f;
            float radius = 0.121f * Mathf.Sqrt(i / 9f);
            var center = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            salad.Panel(lettuce, center + Vector3.up * 0.019f, new(0.095f, 0.038f, 0.068f), i * 39f);
            salad.Ring(enamel, center + Vector3.up * 0.035f, 0.04f, 0.042f, 0.014f, sides: 7);
            salad.Ring(cucumber, center + Vector3.up * 0.049f, 0.042f, 0, 0.003f, sides: 7);
            if (i % 2 == 0)
                salad.Panel(sauce, center + new Vector3(0.024f, 0.052f, 0.026f), new(0.052f, 0.037f, 0.035f), i * 42f);
        }
        Dish("Salad", salad);

        BakeVodkaModels();
        BakeChoppedTomatoVisuals();

        var pasta = new Form();
        pasta.Ring(dough, Vector3.zero, 0.135f, 0.088f, 0.057f);
        pasta.Ring(brass, new(0, 0.057f, 0), 0.088f, 0, 0.02f);
        Noodles(pasta, 0.047f);
        Dish("Pasta", pasta);

        var salsa = new Form();
        salsa.Ring(enamel, Vector3.zero, 0.11f, 0.179f, 0.066f);
        salsa.Ring(frost, new(0, 0.066f, 0), 0.179f, 0.157f, 0.008f);
        salsa.Ring(sauce, new(0, 0.066f, 0), 0.156f, 0.065f, 0.007f);
        salsa.Ring(red, new(0, 0.073f, 0), 0.065f, 0, 0.006f);
        for (int i = 0; i < 5; i++)
            salsa.Panel(lettuce, new(Mathf.Cos(i * 2.4f) * 0.08f, 0.077f, Mathf.Sin(i * 2.4f) * 0.08f),
                new(0.026f, 0.008f, 0.013f), i * 63f);
        Dish("Salsa", salsa);

        var ragu = new Form();
        ragu.Ring(dough, Vector3.zero, 0.148f, 0.116f, 0.049f);
        ragu.Ring(brass, new(0, 0.049f, 0), 0.116f, 0, 0.012f);
        Noodles(ragu, 0.05f);
        ragu.Ring(sauce, new(0.018f, 0.061f, -0.013f), 0.093f, 0.069f, 0.023f, sides: 7);
        ragu.Ring(sauce, new(0.018f, 0.084f, -0.013f), 0.069f, 0, 0.013f, sides: 7);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 2.39996f;
            float radius = 0.07f * Mathf.Sqrt(i / 8f);
            ragu.Panel(i % 4 == 0 ? lettuce : seared,
                new(0.018f + Mathf.Cos(angle) * radius, 0.097f, -0.013f + Mathf.Sin(angle) * radius),
                new(0.033f, 0.023f, 0.026f), i * 48f);
        }
        Dish("Ragu", ragu);
        AssetDatabase.SaveAssets();
    }

    static Transform Anchor(Transform parent, string name, Vector3 pos, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(0,yaw,0);
        return t;
    }
    static BoxCollider Box(GameObject go, Vector3 pos, Vector3 size)
    {
        var c = go.AddComponent<BoxCollider>();
        c.center = pos; c.size = size;
        return c;
    }
    static ColdRoom Station(GameObject obj, ColdRoom.FreezerAction action)
    {
        obj.layer = LayerMask.NameToLayer("Interactable");
        Box(obj, new(0,0.88f,0), new(1.1f,1.55f,0.58f)).isTrigger = true;
        var part = obj.AddComponent<ColdRoom>();
        part.action = action;
        return part;
    }

    public static void Bake()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Models/Cellar")) AssetDatabase.CreateFolder("Assets/Models","Cellar");
        steel = Finish("Zinc","57666B"); enamel = Finish("Enamel","215D22");
        ink = Finish("Olive","111401"); brass = Finish("Brass","B78D4E");
        red = Finish("SanMarzano","A82015"); frost = Finish("Frost","ACBEC0"); dough = Finish("Semolina","EDD19A");
        BakeFoodVisuals();

        var access = Anchor(null, "Freezer access", new(45.33f, 0.49f, -43.64f));
        var entry = Station(access.gameObject, ColdRoom.FreezerAction.Enter);
        entry.kitchen = Anchor(entry.transform,"Kitchen return",new(0,0,-1.05f),180);
        var room = Anchor(entry.transform,"Walk-in",new(0,0,80));
        entry.interior = Anchor(room,"Inside",new(0,0,-0.45f));
        var shell = new Form();
        shell.Panel(steel,new(0,-0.10f,0),new(5,0.2f,4));
        for (int n = -2;n<=2;n++)
        {
            shell.Panel(frost,new(n,1.2f,2),new(0.97f,2.4f,0.10f));
            shell.Panel(ink,new(n,0.01f,0),new(0.034f,0.015f,3.9f));
        }
        for(int i=-1;i<=1;i+=2)
        {
            shell.Panel(steel,new(2.5f*i,0.74f,0),new(0.15f,1.48f,4));
            Box(room.gameObject,new(2.5f*i,1,0),new(0.18f,3,4));
            Box(room.gameObject,new(0,1,2*i),new(5,3,0.14f));
        }
        shell.Panel(ink,new(0,2.12f,1.8f),new(4.8f,0.08f,0.09f));
        shell.Panel(steel,new(-1.35f,0.72f,1.49f),new(1.9f,0.12f,0.77f));
        shell.Panel(steel,new(-1.35f,1.24f,1.49f),new(1.9f,0.12f,0.77f));
        shell.Panel(brass,new(0,0.04f,-1.77f),new(1.6f,0.05f,0.38f));
        shell.Bake("Locker",room,Vector3.zero);
        Box(room.gameObject,new(0,-0.1f,0),new(5,0.2f,4));
        Box(room.gameObject,new(0,0.4f,1.58f),new(5,0.8f,1));
        var exit = Station(Anchor(room,"Return",new(0,0,-1.7f)).gameObject,ColdRoom.FreezerAction.Exit);
        exit.entrance = entry;
        var lamp = Anchor(room,"Cold bulb",new(0,3,0)).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.range = 6; lamp.intensity = 6; lamp.color = new(0.68f,0.86f,1f);
        var parcel = new Form();
        parcel.Panel(dough,new(0,0.12f,0),new(0.64f,0.24f,0.39f));
        parcel.Panel(brass,new(0,0.12f,0),new(0.06f,0.26f,0.41f));
        parcel.Panel(red,new(0,0.13f,-0.21f),new(0.12f,0.12f,0.03f));
        entry.parcels = new GameObject[4];
        for (int i=0;i<4;i++)
        {
            var package = i==0 ? parcel.Bake("Parcel",room,Vector3.zero) : Object.Instantiate(entry.parcels[0],room);
            package.transform.localPosition = new(-1.72f+0.8f*(i%2),0.79f+(i/2)*0.52f,1.5f);
            entry.parcels[i] = package;
        }
        // Reuse the team's existing non-interactive LOOKOUT grinder, fitted to the cold room.
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/LOOKOUT.fbx").transform.Find("MEATGRINDER");
        var machine = Anchor(room,"Grinder",new(0.64f,0,1.18f));
        var model = Anchor(machine,"LOOKOUT grinder",Vector3.zero);
        model.localRotation = Quaternion.Euler(0,90,0) * source.rotation;
        model.localScale = source.lossyScale;
        model.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        var renderer = model.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        model.localScale *= 1.55f / renderer.bounds.size.x;
        model.position += machine.position - renderer.bounds.center + Vector3.up * renderer.bounds.extents.y;
        var grinder = Station(machine.gameObject,ColdRoom.FreezerAction.Grind);
        var handle = new Form();
        handle.Panel(brass,new(0,0.16f,0),new(0.065f,0.38f,0.06f));
        handle.Ring(red,new(0,0.34f,0),0.052f,0.052f,0.18f,true);
        grinder.crank = handle.Bake("Crank",grinder.transform,new(0,0.68f,-0.40f)).transform;
        grinder.entrance = entry;
        entry.grinder = grinder;
        PrefabUtility.SaveAsPrefabAsset(entry.gameObject,"Assets/Resources/Campaign/PF_Station_Freezer.prefab");
        Object.DestroyImmediate(entry.gameObject);
        AssetDatabase.SaveAssets();
    }
}
