using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LetHimCook.Editor
{
    // Each part is measured in metres around the joint that moves it.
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
                    var color = dye * Mathf.Lerp(.90f, 1f, v / 127f);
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
            readonly Dictionary<int, Vector3> sideNormals = new();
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
                int end = rings.Length - 1;
                Vector3 Normal(int ring, int side)
                {
                    var around = Point(ring, side + 1) - Point(ring, side - 1);
                    var up = Point(Mathf.Min(ring + 1, end), side) - Point(Mathf.Max(ring - 1, 0), side);
                    return Vector3.Cross(around, up).normalized;
                }

                for (int side = 0; side < sides; side++)
                {
                    for (int ring = 0; ring < end; ring++)
                    {
                        int first = vertices.Count;
                        Face(c, Point(ring, side), Point(ring, side + 1),
                            Point(ring + 1, side + 1), Point(ring + 1, side));
                        if (sides == 4) continue;
                        sideNormals.Add(first, Normal(ring, side));
                        sideNormals.Add(first + 1, Normal(ring, side + 1));
                        sideNormals.Add(first + 2, Normal(ring + 1, side + 1));
                        sideNormals.Add(first + 3, Normal(ring + 1, side));
                    }
                    if (side == 0 || side == sides - 1) continue;
                    Cap(c, Point(0, 0), Point(0, side + 1), Point(0, side));
                    Cap(c, Point(end, 0), Point(end, side), Point(end, side + 1));
                }
            }

            public void Round(Ink c, float x, float y, float z, float rx, float ry, float rz,
                int sides = 8, int bands = 4)
            {
                int first = vertices.Count;
                for (int ring = 0; ring <= bands; ring++)
                {
                    float v = ring / (float)bands;
                    float pitch = Mathf.PI * (v - .5f);
                    for (int side = 0; side <= sides; side++)
                    {
                        float u = side / (float)sides;
                        float yaw = (side - .5f) * 2f * Mathf.PI / sides;
                        float radial = Mathf.Cos(pitch);
                        var unit = new Vector3(Mathf.Sin(yaw) * radial, Mathf.Sin(pitch), Mathf.Cos(yaw) * radial);
                        vertices.Add(new Vector3(x + unit.x * rx, y + unit.y * ry, z + unit.z * rz) - pivot);
                        uv.Add(Tex(c, u, v));
                        sideNormals.Add(vertices.Count - 1, new Vector3(unit.x / rx, unit.y / ry, unit.z / rz).normalized);
                    }
                }

                int stride = sides + 1;
                for (int ring = 0; ring < bands; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int bottom = first + ring * stride + side;
                    int top = bottom + stride;
                    if (ring != 0) indices.AddRange(new[] { bottom, bottom + 1, top + 1 });
                    if (ring != bands - 1) indices.AddRange(new[] { bottom, top + 1, top });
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

            public int Bake(GameObject root, Material mat, string name, Transform parent = null)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(parent == null ? root.transform : parent, false);
                part.transform.localPosition = parent == null ? pivot : pivot - parent.localPosition;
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
                var normals = mesh.normals;
                foreach (var normal in sideNormals) normals[normal.Key] = normal.Value;
                mesh.normals = normals;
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
                    body.Shape(Ink.InkBlack, x, .06f, 8, (.015f, .102f, .153f), (.044f, .134f, .183f),
                        (.109f, .13f, .177f), (.17f, .078f, .09f));
                    body.Shape(family ? Ink.Socks : coat,x,0,6,(.123f,.096f,.107f),(.34f,.105f,.12f),(.68f,.129f,.137f));
                    var arm = side<0 ? left : right;
                    float a = .29f*side;
                    arm.Shape(coat, a, 0, 8, (.632f, .068f, .076f), (.69f, .089f, .10f),
                        (.966f, .114f, .112f), (1.056f, .093f, .096f), (1.107f, .047f, .05f));
                    arm.Shape(Ink.Linen, a, 0, 6, (.615f, .075f, .083f), (.667f, .088f, .094f));
                    arm.Round(skin, a - side * .014f, .561f, .029f, .092f, .081f, .08f, 8, 3);
                }
                if (family)
                {
                    body.Shape(child ? Ink.Plum : Ink.Skirt, 0, 0, 10, (.33f, .29f, .225f),
                        (.379f, .321f, .249f), (.58f, .281f, .222f), (.8f, .228f, .172f));
                    body.Shape(coat,0,0,8,(.67f,.252f,.186f),(.91f,.24f,.18f),(1.054f,.292f,.169f),(1.125f,.141f,.141f));
                    body.Face(Ink.Apron,new(-.198f,.415f,.264f),new(.198f,.415f,.264f),new(.128f,.816f,.183f),new(-.128f,.816f,.183f));
                    body.Round(Ink.Apron, 0, .883f, .164f, .134f, .139f, .048f, 8, 3);
                    body.Block(Ink.Wine,0,.765f,.186f,.435f,.046f,.027f);
                    for (int i=0; i<2; i++) body.Block(Ink.Brass,0,.875f+i*.078f,.19f,.032f,.032f,.02f);
                }
                else
                {
                    body.Shape(coat, 0, 0, 10, (.53f, .249f, .171f), (.65f, .302f, .217f),
                        (.92f, .319f, .2f), (1.066f, .312f, .196f), (1.15f, .166f, .128f));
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
                float eyeY = ghost ? 1.479f : 1.483f;
                float eyeX = child ? .125f : .116f;
                float faceWidth = child ? .344f : boss ? .333f : .321f;
                head.Round(skin, 0, 1.431f, 0, faceWidth, .274f, .286f, 12, 7);
                head.Round(hair, 0, 1.577f, -.059f, faceWidth + .014f, .182f, .234f, 10, 5);
                head.Round(hair, 0, family ? 1.402f : 1.492f, -.16f,
                    faceWidth - .009f, family ? .229f : .153f, .154f, 8, 4);
                foreach (int side in new[] { -1, 1 })
                {
                    head.Round(skin, side * (faceWidth - .011f), 1.411f, .011f, .058f, .077f, .063f, 8, 3);
                    if (family)
                        head.Round(Ink.Rose, side * .185f, 1.399f, .228f, .062f, .031f, .024f, 8, 3);
                }
                head.Round(skin, 0, 1.412f, .271f, boss ? .074f : .058f, .048f, .067f, 8, 4);

                if (boss)
                {
                    head.Round(Ink.InkBlack, 0, 1.65f, .01f, .421f, .046f, .356f, 12, 4);
                    head.Shape(Ink.Lapel, 0, -.008f, 12, (1.647f, .308f, .272f),
                        (1.822f, .271f, .244f), (1.867f, .215f, .199f));
                    head.Shape(Ink.Wine, 0, -.008f, 12, (1.653f, .313f, .277f), (1.701f, .304f, .266f));
                    head.Round(Ink.Hair, -.058f, 1.362f, .271f, .087f, .03f, .041f, 8, 3);
                    head.Round(Ink.Hair, .058f, 1.362f, .271f, .087f, .03f, .041f, 8, 3);
                    right.Shape(Ink.Wood,.292f,.067f,6,(.014f,.017f,.017f),(.57f,.026f,.026f));
                    right.Block(Ink.Gold,.29f,.572f,.092f,.126f,.045f,.06f);
                    right.Block(Ink.Brass,.29f,.04f,.067f,.039f,.055f,.039f);
                    left.Block(Ink.Linen,-.287f,.444f,.092f,.227f,.295f,.018f);
                    left.Block(Ink.Wine,-.287f,.423f,.104f,.23f,.027f,.013f);
                    left.Block(Ink.Brass,-.284f,.423f,.118f,.049f,.049f,.016f);
                }
                else if (ghost)
                {
                    head.Round(Ink.Linen, .095f, 1.337f, .297f, .018f, .018f, .087f, 6, 3);
                    head.Round(Ink.Cherry, .095f, 1.337f, .38f, .019f, .019f, .016f, 6, 3);
                    head.Round(hair, -.10f, 1.644f, .127f, .205f, .089f, .133f, 10, 4);
                }
                else if (child)
                {
                    for (int side=-1; side<=1; side+=2)
                    {
                        head.Round(hair, side * .302f, 1.348f, -.092f, .104f, .164f, .109f, 8, 4);
                        head.Round(Ink.Cherry, side * .295f, 1.473f, -.071f, .105f, .045f, .097f, 6, 3);
                    }
                    // A stitched rabbit held by the middle of its blue-green waistcoat.
                    left.Shape(Ink.Jacket,-.292f,.152f,6,(.412f,.074f,.062f),(.599f,.09f,.079f));
                    left.Shape(Ink.Sand,-.292f,.163f,8,(.577f,.068f,.062f),(.676f,.119f,.107f),(.741f,.078f,.081f));
                    for (int side=-1;side<=1;side+=2)
                    {
                        left.Block(Ink.Sand,-.292f+.047f*side,.807f,.163f,.055f,.168f,.04f);
                        left.Block(Ink.InkBlack,-.292f+.039f*side,.673f,.267f,.025f,.028f,.017f);
                    }
                }
                else
                {
                    head.Round(hair, 0, 1.545f, -.26f, .168f, .145f, .146f, 8, 4);
                    head.Shape(Ink.Wine, 0, -.005f, 10, (1.619f, .303f, .236f),
                        (1.65f, .286f, .225f), (1.674f, .253f, .197f));
                    for (int side=-1;side<=1;side+=2)
                        head.Round(Ink.Gold, .306f * side, 1.355f, .048f, .024f, .033f, .024f, 6, 3);
                    left.Block(Ink.Linen,-.27f,.557f,.119f,.31f,.14f,.18f);
                    left.Block(Ink.Apron,-.27f,.48f,.116f,.311f,.048f,.181f);
                    left.Block(Ink.Wine,-.207f,.55f,.212f,.02f,.167f,.009f);
                }

                int count = body.Bake(root,mat,"Body") + head.Bake(root,mat,"Head")
                    + left.Bake(root,mat,"Left") + right.Bake(root,mat,"Right");
                if (child)
                {
                    // Pivot at the fingers so the picture stays upright as the wrist turns.
                    var paper = new Part(.284f, .561f, .029f);
                    paper.Block(Ink.Linen,.284f,.653f,.105f,.39f,.296f,.011f);
                    paper.Block(Ink.Knit,.284f,.643f,.115f,.193f,.108f,.008f);
                    paper.Block(Ink.Jacket,.284f,.624f,.121f,.052f,.074f,.008f);
                    paper.Block(Ink.Cherry,.284f,.708f,.12f,.237f,.036f,.008f);
                    paper.Block(Ink.Sand,.403f,.753f,.12f,.046f,.046f,.008f);
                    count += paper.Bake(root, mat, "Drawing", root.transform.Find("Right"));
                }
                count += BuildFace(root, mat, hair, eyeX, eyeY, ghost, child);
                if (count > 2000) throw new InvalidOperationException($"{role} exceeds triangle budget ({count})");
                Debug.Log($"Cast: {role} {count} triangles");
                root.transform.localScale = Vector3.one * (child ? .71f : family ? .95f : ghost ? 1.03f : 1);
                root.AddComponent<StageGesture>().role = role;
                return PrefabUtility.SaveAsPrefabAsset(root,$"{Folder}/{root.name}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static int BuildFace(GameObject root, Material mat, Ink browInk, float eyeX, float eyeY,
            bool ghost, bool child)
        {
            Transform head = root.transform.Find("Head");
            int triangles = 0;
            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "Left" : "Right";
                float x = side * eyeX;
                float y = eyeY + (ghost ? side * .008f : 0f);
                var eye = new Part(x, y, .264f);
                eye.Round(ghost ? Ink.Teal : Ink.Eye, x, y, .26f, .075f, child ? .078f : .065f, .036f, 8, 4);
                eye.Round(Ink.InkBlack, x + side * .004f, y - .003f, .288f, .034f, .046f, .018f, 8, 4);
                eye.Round(Ink.Eye, x - .009f, y + .014f, .303f, .013f, .014f, .007f, 6, 3);
                triangles += eye.Bake(root, mat, "Eye" + suffix, head);

                float browY = y + (child ? .098f : .09f);
                var brow = new Part(x, browY, .226f);
                brow.Round(browInk, x, browY, .231f, .079f, .021f, .023f, 8, 3);
                triangles += brow.Bake(root, mat, "Brow" + suffix, head);
            }

            const float lipY = 1.32f;
            var mouth = new Part(0, lipY, .248f);
            mouth.Round(Ink.Wine, 0, lipY, .252f, child ? .08f : .071f, .037f, .025f, 8, 4);
            mouth.Round(Ink.Shadow, 0, lipY - .012f, .273f, .039f, .011f, .005f, 6, 3);
            return triangles + mouth.Bake(root, mat, "Mouth", head);
        }

        // The cook's mouth occupies a diagonal strip in the original 256px atlas.
        // Bake alternate cels once, leaving the playable model and its material untouched.
        static void BakeAngeloExpression(string name, bool speaking)
        {
            var atlas = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                atlas.LoadImage(File.ReadAllBytes("Assets/Models/Cook/RGB.png"));
                if (atlas.width != 256 || atlas.height != 256)
                    throw new InvalidDataException("Check the cook's face UVs against the atlas.");
                Color lip = new Color32(61, 28, 23, 255);
                for (int y = 49; y <= 68; y++)
                for (int x = 74; x <= 90; x++)
                {
                    float dx = x - 82f, dy = y - 58f;
                    float across = .62f * dx - .785f * dy;
                    float down = .785f * dx + .62f * dy;
                    if (Mathf.Abs(across) > 8.5f || down < -3f || down > 5.7f) continue;
                    Color cheek = Color.Lerp(atlas.GetPixel(76, 255 - 54),
                        atlas.GetPixel(88, 255 - 63), (down + 5f) / 12f);
                    float distance = speaking
                        ? new Vector2(across * .65f, down - 1f).magnitude - 2.65f
                        : Mathf.Abs(down - across * across * .033f) + Mathf.Max(0f, Mathf.Abs(across) - 5.7f) - .88f;
                    atlas.SetPixel(x, 255 - y, Color.Lerp(lip, cheek, Mathf.SmoothStep(0, 1, distance + .36f)));
                }
                string path = $"Assets/Resources/{name}.png";
                File.WriteAllBytes(path, atlas.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            finally { Object.DestroyImmediate(atlas); }
        }

        [MenuItem("Tools/Let Him Cook/Rebuild Story Cast")]
        public static void Generate()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models", "StoryCast");
            BakeAngeloExpression("AngeloWorried", false);
            BakeAngeloExpression("AngeloTalking", true);
            var material = MakeFabric();
            foreach (var role in new[] { CutsceneActorRole.Pasquale, CutsceneActorRole.Felicia,
                         CutsceneActorRole.Beatrice, CutsceneActorRole.Lorenzo })
                Build(role, material);
            AssetDatabase.SaveAssets();
        }
    }
}
