using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LetHimCook.Editor
{
    // Hard-edged profiles, measured in metres. Each moving part has its own pivot.
    public static class CastBuilder
    {
        const string Folder = "Assets/Models/StoryCast";
        enum Ink { InkBlack, Suit, Lapel, Wine, Linen, Gold, Chestnut, Skin,
                   Shadow, Rose, Eye, Jacket, Apron, Skirt, Socks, Teal,
                   Knit, Plum, Hair, Cherry, Sand, Wood, Brass, Ash }
        static readonly string[] Palette = {
            "221D24","353242","554E59","812B35","F4E3BE","F5BA56","512C25","EBA477",
            "B66B4D","D37659","FFF0D3","265653","E6C49C","79423E","ECDFC2","80DB9A",
            "A35340","59394C","392127","B23133","D49A4A","63382A","BB7E37","ABA8A0"
        };

        static Material MakeFabric()
        {
            var image = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            var pixels = new Color32[1024 * 1024];
            for (int tile = 0; tile < Palette.Length; tile++)
            {
                ColorUtility.TryParseHtmlString("#" + Palette[tile], out var dye);
                for (int v = 0; v < 128; v++)
                for (int u = 0; u < 128; u++)
                {
                    var ink = (Ink)tile;
                    float light = .84f + (v / 16) * .022f;
                    if (ink == Ink.Suit && (u + 4) % 23 < 2) light += .58f;
                    if (ink == Ink.Knit && ((u / 6 + v / 4) & 1) == 0) light += .09f;
                    if (ink == Ink.Apron && (v < 10 || v > 116)) light -= .17f;
                    var color = dye * light;
                    if (ink == Ink.Skirt)
                    {
                        int x = (u + (v/40 % 2)*19) % 40 - 20, y = v % 40 - 20;
                        if (Mathf.Abs(x) < 3 && Mathf.Abs(y) < 7 || Mathf.Abs(y) < 3 && Mathf.Abs(x) < 7)
                            color = new Color(.95f, .72f, .46f);
                    }
                    color.a = 1;
                    pixels[(tile / 8 * 128 + v) * 1024 + tile % 8 * 128 + u] = color;
                }
            }
            image.SetPixels32(pixels);
            string path = Folder + "/Trattoria.png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Trattoria.mat");
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, Folder + "/Trattoria.mat");
            }
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            mat.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        sealed class Part
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> indices = new();
            readonly Vector3 pivot;

            public Part(float x, float y, float z = 0) => pivot = new Vector3(x, y, z);

            Vector2 Tex(Ink c, float u, float v) =>
                new(((int)c % 8 + .035f + u*.93f)/8, ((int)c / 8 + .035f + v*.93f)/8);

            public void Face(Ink c, Vector3 a, Vector3 b, Vector3 d, Vector3 e)
            {
                int first = vertices.Count;
                vertices.Add(a-pivot); vertices.Add(b-pivot); vertices.Add(d-pivot); vertices.Add(e-pivot);
                uv.Add(Tex(c,0,0)); uv.Add(Tex(c,1,0)); uv.Add(Tex(c,1,1)); uv.Add(Tex(c,0,1));
                indices.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
            }

            public void Shape(Ink c, float x, float z, int sides, params (float y, float rx, float rz)[] rings)
            {
                Vector3 Point(int k, int j)
                {
                    float a = (j-.5f)*2*Mathf.PI/sides;
                    var r = rings[k];
                    return new Vector3(x+r.rx*Mathf.Sin(a), r.y, z+r.rz*Mathf.Cos(a));
                }
                for (int i=0; i<sides; i++)
                {
                    int end = rings.Length-1;
                    for (int k=0; k<end; k++)
                        Face(c, Point(k,i), Point(k,i+1), Point(k+1,i+1), Point(k+1,i));
                    if (i == 0 || i == sides-1) continue;
                    Cap(c, Point(0,0), Point(0,i+1), Point(0,i));
                    Cap(c, Point(end,0), Point(end,i), Point(end,i+1));
                }
            }

            void Cap(Ink c, Vector3 a, Vector3 b, Vector3 d)
            {
                int first = vertices.Count;
                vertices.Add(a-pivot); vertices.Add(b-pivot); vertices.Add(d-pivot);
                uv.Add(Tex(c,0,0)); uv.Add(Tex(c,1,0)); uv.Add(Tex(c,.5f,1));
                indices.AddRange(new[]{first,first+1,first+2});
            }

            public void Block(Ink c, float x, float y, float z, float w, float h, float d)
            {
                float rx=w*.707107f, rz=d*.707107f;
                Shape(c,x,z,4,(y-h*.5f,rx,rz),(y+h*.5f,rx,rz));
            }

            public int Bake(GameObject root, Material mat, string name)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root.transform,false);
                part.transform.localPosition = pivot;
                string path = $"{Folder}/{root.name}_{name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh) mesh.Clear();
                else
                {
                    mesh = new Mesh { name = root.name + "_" + name };
                    AssetDatabase.CreateAsset(mesh, path);
                }
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                part.GetComponent<MeshRenderer>().sharedMaterial = mat;
                return indices.Count/3;
            }
        }

        static GameObject Build(CutsceneActorRole role, Material mat)
        {
            bool boss = role == CutsceneActorRole.Pasquale, ghost = role == CutsceneActorRole.Lorenzo;
            bool child = role == CutsceneActorRole.Beatrice, family = child || role == CutsceneActorRole.Felicia;
            Ink coat = boss ? Ink.Suit : ghost ? Ink.Jacket : child ? Ink.Plum : Ink.Knit;
            Ink hair = child ? Ink.Chestnut : ghost ? Ink.InkBlack : Ink.Hair;
            Ink skin = ghost ? Ink.Ash : Ink.Skin;
            var root = new GameObject("SK_" + role);
            try
            {
                var body = new Part(0,0);
                var head = new Part(0,1.18f);
                var left = new Part(-.27f,1.035f);
                var right = new Part(.27f,1.035f);
                foreach (int side in new[]{-1,1})
                {
                    float x = .128f*side;
                    body.Shape(Ink.InkBlack,x,.05f,8,(.01f,.123f,.21f),(.082f,.126f,.215f),(.15f,.102f,.159f));
                    body.Shape(family ? Ink.Socks : coat,x,0,6,(.123f,.096f,.107f),(.34f,.105f,.12f),(.68f,.129f,.137f));
                    var arm = side<0 ? left : right;
                    float a = .29f*side;
                    arm.Shape(coat,a,0,6,(.655f,.082f,.09f),(.955f,.11f,.114f),(1.086f,.087f,.101f));
                    arm.Shape(Ink.Linen,a,0,6,(.617f,.081f,.088f),(.668f,.087f,.089f));
                    arm.Shape(skin,a,.018f,7,(.504f,.05f,.058f),(.565f,.086f,.088f),(.631f,.069f,.071f));
                    arm.Block(skin,a-side*.063f,.572f,.056f,.049f,.075f,.052f);
                }
                if (family)
                {
                    body.Shape(child ? Ink.Plum : Ink.Skirt,0,0,10,(.32f,.352f,.264f),(.39f,.331f,.254f),(.8f,.228f,.172f));
                    body.Shape(coat,0,0,8,(.67f,.252f,.186f),(.91f,.24f,.18f),(1.054f,.292f,.169f),(1.125f,.141f,.141f));
                    body.Face(Ink.Apron,new(-.198f,.415f,.264f),new(.198f,.415f,.264f),new(.128f,.816f,.183f),new(-.128f,.816f,.183f));
                    body.Block(Ink.Apron,0,.883f,.17f,.253f,.253f,.033f);
                    body.Block(Ink.Wine,0,.765f,.186f,.435f,.046f,.027f);
                    for (int i=0; i<2; i++) body.Block(Ink.Brass,0,.875f+i*.078f,.19f,.032f,.032f,.02f);
                }
                else
                {
                    body.Shape(coat,0,0,8,(.54f,.31f,.218f),(.77f,.27f,.195f),(1.063f,.357f,.198f),(1.154f,.156f,.145f));
                    body.Face(Ink.Linen,new(-.04f,.813f,.2f),new(.04f,.813f,.2f),new(.15f,1.126f,.166f),new(-.15f,1.126f,.166f));
                    for (int side=-1;side<=1;side+=2)
                    {
                        float x = .14f*side;
                        body.Face(Ink.Lapel,new(x-.077f,.878f,.209f),new(x+.077f,.878f,.209f),
                            new(x+.084f,1.087f,.178f),new(x-.084f,1.087f,.178f));
                    }
                    body.Shape(boss ? Ink.Wine : Ink.Teal,0,.203f,4,(.842f,.024f,.014f),(.927f,.061f,.018f),(1.075f,.033f,.015f),(1.105f,.061f,.017f));
                    body.Block(Ink.Linen,-.191f,.969f,.212f,.09f,.027f,.022f);
                    for (int i=0; i<3; i++) body.Block(Ink.Brass,0,.624f+i*.085f,.206f,.027f,.027f,.016f);
                }
                body.Shape(skin,0,0,8,(1.065f,.123f,.106f),(1.265f,.105f,.111f));
                head.Shape(skin,0,0,10,(1.16f,.145f,.15f),(1.244f,.252f,.228f),(1.414f,.298f,.269f),(1.575f,.263f,.239f),(1.676f,.17f,.172f));
                head.Shape(hair,0,-.014f,10,(1.51f,.296f,.282f),(1.614f,.289f,.274f),(1.717f,.197f,.19f),(1.738f,.115f,.097f));
                head.Shape(hair,0,-.149f,8,(family ? 1.188f : 1.312f,.216f,.117f),(1.47f,.303f,.164f),(1.61f,.256f,.145f));
                foreach (int side in new[]{-1,1})
                {
                    float x = side*.108f;
                    head.Shape(skin,side*.272f,0,6,(1.304f,.035f,.042f),(1.387f,.058f,.069f),(1.441f,.04f,.041f));
                    head.Block(hair,side*.246f,1.464f,.114f,.063f,.174f,.079f);
                    head.Block(ghost ? Ink.Teal : Ink.Eye,x,1.405f,.252f,.102f,.063f,.022f);
                    head.Block(Ink.InkBlack,x,1.406f,.267f,.044f,.062f,.018f);
                    head.Block(Ink.Eye,x-.011f,1.424f,.278f,.014f,.014f,.009f);
                    float tilt = family ? -.012f : .023f;
                    head.Face(hair,new(x-.071f,1.451f-side*tilt,.272f),new(x+.071f,1.451f+side*tilt,.272f),
                        new(x+.071f,1.477f+side*tilt,.272f),new(x-.071f,1.477f-side*tilt,.272f));
                    if (family) head.Block(Ink.Rose,side*.167f,1.346f,.222f,.06f,.024f,.018f);
                }
                head.Shape(ghost ? Ink.Ash : Ink.Shadow,0,.248f,5,(1.316f,.058f,.069f),(1.349f,.062f,.072f),(1.42f,.024f,.029f));
                head.Block(Ink.Wine,0,1.259f,.23f,.112f,.019f,.014f);
                if (boss)
                {
                    head.Shape(Ink.InkBlack,0,.016f,12,(1.537f,.415f,.389f),(1.573f,.412f,.377f));
                    head.Shape(Ink.Lapel,0,0,10,(1.56f,.321f,.309f),(1.808f,.265f,.262f),(1.839f,.188f,.171f));
                    head.Shape(Ink.Wine,0,0,10,(1.575f,.331f,.32f),(1.643f,.317f,.304f));
                    head.Block(Ink.Gold,-.22f,1.617f,.224f,.056f,.044f,.04f);
                    head.Block(Ink.Hair,0,1.293f,.252f,.221f,.044f,.053f);
                    right.Shape(Ink.Wood,.292f,.067f,6,(.014f,.017f,.017f),(.57f,.026f,.026f));
                    right.Block(Ink.Gold,.29f,.572f,.092f,.126f,.045f,.06f);
                    right.Block(Ink.Brass,.29f,.04f,.067f,.039f,.055f,.039f);
                    left.Block(Ink.Linen,-.287f,.444f,.092f,.227f,.295f,.018f);
                    left.Block(Ink.Wine,-.287f,.423f,.104f,.23f,.027f,.013f);
                    left.Block(Ink.Brass,-.284f,.423f,.118f,.049f,.049f,.016f);
                }
                else if (ghost)
                {
                    head.Block(Ink.Linen,.133f,1.257f,.306f,.029f,.028f,.196f);
                    head.Block(Ink.Cherry,.133f,1.257f,.411f,.032f,.032f,.035f);
                    head.Block(Ink.Hair,-.076f,1.54f,.252f,.094f,.093f,.055f);
                }
                else if (child)
                {
                    for (int side=-1; side<=1; side+=2)
                    {
                        head.Shape(hair,side*.294f,-.112f,7,(1.17f,.064f,.067f),(1.365f,.104f,.113f),(1.524f,.071f,.08f));
                        head.Block(Ink.Cherry,side*.268f,1.516f,.005f,.129f,.077f,.141f);
                    }
                    // A stitched rabbit held by the middle of its blue-green waistcoat.
                    left.Shape(Ink.Jacket,-.292f,.152f,6,(.412f,.074f,.062f),(.599f,.09f,.079f));
                    left.Shape(Ink.Sand,-.292f,.163f,8,(.577f,.068f,.062f),(.676f,.119f,.107f),(.741f,.078f,.081f));
                    for (int side=-1;side<=1;side+=2)
                    {
                        left.Block(Ink.Sand,-.292f+.047f*side,.807f,.163f,.055f,.168f,.04f);
                        left.Block(Ink.InkBlack,-.292f+.039f*side,.673f,.267f,.025f,.028f,.017f);
                    }
                    right.Block(Ink.Linen,.284f,.447f,.092f,.291f,.243f,.011f);
                    right.Block(Ink.Knit,.284f,.446f,.102f,.135f,.079f,.008f);
                    right.Block(Ink.Jacket,.284f,.437f,.108f,.036f,.064f,.008f);
                    right.Block(Ink.Cherry,.284f,.497f,.107f,.193f,.029f,.008f);
                    right.Block(Ink.Sand,.367f,.532f,.105f,.044f,.044f,.008f);
                }
                else
                {
                    head.Shape(Ink.Chestnut,0,-.276f,9,(1.394f,.096f,.094f),(1.557f,.164f,.145f),(1.68f,.092f,.088f));
                    head.Shape(Ink.Wine,0,0,10,(1.591f,.298f,.284f),(1.645f,.28f,.262f));
                    for (int side=-1;side<=1;side+=2)
                        head.Block(Ink.Gold,.298f*side,1.30f,.036f,.04f,.081f,.04f);
                    left.Block(Ink.Linen,-.27f,.557f,.119f,.31f,.14f,.18f);
                    left.Block(Ink.Apron,-.27f,.48f,.116f,.311f,.048f,.181f);
                    left.Block(Ink.Wine,-.207f,.55f,.212f,.02f,.167f,.009f);
                }

                int count = body.Bake(root,mat,"Body") + head.Bake(root,mat,"Head")
                    + left.Bake(root,mat,"Left") + right.Bake(root,mat,"Right");
                if (count > 2000) throw new InvalidOperationException($"{role} exceeds triangle budget ({count})");
                Debug.Log($"Cast: {role} {count} triangles");
                root.transform.localScale = Vector3.one * (child ? .71f : family ? .95f : ghost ? 1.03f : 1);
                root.AddComponent<StageGesture>().role = role;
                return PrefabUtility.SaveAsPrefabAsset(root,$"{Folder}/{root.name}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [MenuItem("Tools/Let Him Cook/Rebuild Story Cast")]
        public static void Generate()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models", "StoryCast");
            var material = MakeFabric();
            var models = new Dictionary<CutsceneActorRole, GameObject>();
            foreach (var role in new[]{CutsceneActorRole.Pasquale, CutsceneActorRole.Felicia,
                         CutsceneActorRole.Beatrice, CutsceneActorRole.Lorenzo})
                models.Add(role,Build(role,material));
            foreach (var definition in Resources.LoadAll<CutsceneDefinition>("Cutscenes"))
            {
                for (int i = 0; i < definition.actorCues.Length; i++)
                {
                    if (!models.TryGetValue(definition.actorCues[i].role, out var model)) continue;
                    definition.actorCues[i].model = model;
                    EditorUtility.SetDirty(definition);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
