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

        public void Ring(Material color, Vector3 center, float bottom, float top, float height, bool forward = false, int sides = 10)
        {
            Vector3 P(int n, float r, float y)
            {
                float a = n * 2 * Mathf.PI / sides;
                Vector3 v = new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                return center + (forward ? Quaternion.Euler(-90,0,0)*v : v);
            }
            for (int i = 0; i < sides; i++)
                Quad(color,P(i,bottom,0),P(i,top,height),P(i+1,top,height),P(i+1,bottom,0));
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

    static void Food(bool pasta)
    {
        string id = pasta ? "Pasta" : "Passata";
        var shape = new Form();
        shape.Ring(enamel,Vector3.zero,0.11f,0.21f,0.09f);
        shape.Ring(frost,new(0,0.09f,0),0.21f,0.185f,0.01f);
        shape.Ring(pasta ? brass : red,new(0,0.10f,0),0.185f,0,0);
        if (pasta)
        {
            for (int i=0; i<9; i++)
                shape.Panel(i%3 == 0 ? brass : dough, new(Mathf.Sin(i)*0.065f,0.113f+i*0.006f,Mathf.Cos(i)*0.06f),new(0.21f,0.02f,0.026f),i*47);
        }
        else
        {
            for (int i=0; i<6; i++)
                shape.Panel(i%2 == 0 ? red : enamel, new(Mathf.Sin(i)*0.11f,0.106f,Mathf.Cos(i)*0.11f),new(0.052f,0.014f,0.024f),i*64);
        }
        var model = shape.Bake(id,null,Vector3.zero);
        var prefab = PrefabUtility.SaveAsPrefabAsset(model,Folder+"PF_Food_"+id+".prefab");
        var ingredient = Resources.Load<IngredientData>("Ingredients/Ing_"+id);
        ingredient.modelPrefab = prefab;
        EditorUtility.SetDirty(ingredient);
        Object.DestroyImmediate(model);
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
        Food(true); Food(false);

        var door = new Form();
        door.Panel(steel,new(0,1,0),new(1.28f,2,0.16f));
        door.Panel(ink,new(0,1,-0.09f),new(1.14f,1.85f,0.04f));
        door.Panel(frost,new(0,1,-0.13f),new(1.04f,1.76f,0.05f));
        door.Panel(enamel,new(0,1.44f,-0.17f),new(0.76f,0.34f,0.04f));
        for (int i=-1;i<2;i++) door.Panel(steel,new(0,0.45f+0.08f*i,-0.17f), new(0.65f,0.032f,0.04f));
        door.Panel(brass,new(0.32f,1,-0.22f),new(0.12f,0.38f,0.12f));
        door.Panel(ink,new(0.17f,1.12f,-0.29f),new(0.4f,0.06f,0.05f));
        var entry = Station(door.Bake("FreezerLatch",null,new(45.33f,0.49f,-43.64f)),ColdRoom.FreezerAction.Enter);
        var label = Anchor(entry.transform,"Cold storage",new(0,1.44f,-0.2f)).gameObject.AddComponent<TMPro.TextMeshPro>();
        label.text = "FREDDO";
        label.fontSize = 1.45f;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new(0.8f,0.32f);
        label.color = new Color(1,0.94f,0.7f);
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
