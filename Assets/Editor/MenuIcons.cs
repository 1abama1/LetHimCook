using System.IO;
using UnityEditor;
using UnityEngine;

// Original point-filtered menu art. The same ingredients carry through to
// the order bubbles, where a crock, a pasta nest and ragù need distinct shapes.
public static class MenuIcons
{
    static readonly Color32 ink = new(44, 29, 25, 255), sauce = new(186, 48, 24, 255),
        tomato = new(242, 86, 43, 255), red = new(115, 28, 22, 255), herb = new(71, 122, 51, 255),
        gold = new(229, 166, 60, 255), light = new(255, 230, 154, 255), edge = new(153, 85, 28, 255),
        leaf = new(147, 179, 66, 255), ivory = new(238, 223, 187, 255), shadow = new(144, 150, 143, 255);
    static Texture2D sheet;

    static void Box(int x, int y, int w, int h, Color color)
    {
        for (int i = x; i < x+w; i++)
            for (int j = y; j < y+h; j++) sheet.SetPixel(i,j,color);
    }

    static void Oval(int x, int y, int w, int h, Color color)
    {
        for (int i=-w; i<=w; i++)
            for (int j=-h; j<=h; j++)
                if (i*i*h*h + j*j*w*w <= w*w*h*h) sheet.SetPixel(x+i,y+j,color);
    }

    static void Basil(int x, int y)
    {
        Oval(x-2,y+1,3,2,herb);
        Oval(x+2,y+2,2,3,leaf);
        Box(x-2,y,4,1,herb);
    }

    static Sprite Paint(string name)
    {
        sheet = new Texture2D(32,32,TextureFormat.RGBA32,false);
        sheet.SetPixels32(new Color32[1024]);
        if (name == "Passata")
        {
            Box(10,2,12,27,ink);
            Box(8,4,16,19,ink);
            Box(9,5,14,17,red);
            Box(10,6,11,17,sauce);
            Box(11,22,10,3,sauce);
            Box(9,25,14,4,ink);
            Box(10,26,12,2,gold);
            Box(11,27,6,1,light);
            Box(11,5,3,18,tomato);
            Box(12,17,1,5,light);
            Box(9,8,14,10,ivory);
            Oval(16,12,4,3,sauce);
            Box(14,12,1,2,tomato);
            Box(14,15,5,1,herb);
        }
        else if (name == "Semolina")
        {
            for (int i=0; i<6; i++)
            {
                int x=3*i+3, y=4+(i*7)%4;
                for (int k=0; k<21; k++)
                {
                    Box(x+k/3,y+k,4,1,edge);
                    Box(x+k/3+1,y+k,2,1,gold);
                    Box(x+k/3+1,y+k,1,1,light);
                }
                Oval(x+7,y+21,2,1,gold);
                Box(x+7,y+21,1,1,ink);
            }
            Box(6,13,18,5,red);
            Box(7,15,17,2,sauce);
            Box(10,16,6,1,tomato);
        }
        else
        {
            Oval(16,12,15,9,ink);
            Oval(16,13,14,9,shadow);
            Oval(16,15,14,8,ivory);
            Oval(16,15,12,6,shadow);
            if (name != "Salsa")
            {
                for (int i=0; i<5; i++)
                {
                    int x=15+i%3,y=13+2*i;
                    Oval(x,y,11-i,4,edge);
                    Oval(x,y+1,10-i,3,gold);
                    Oval(x,y+1,8-i,2,light);
                    Oval(x,y+1,6-i,1,edge);
                }
            }
            if (name != "Pasta")
            {
                Oval(16,16,11,name=="Salsa" ? 6 : 4,red);
                Oval(16,18,10,5,sauce);
                Oval(12,19,4,2,tomato);
                Box(12,20,3,1,light);
                Oval(19,15,3,1,tomato);
                if (name=="Ragu")
                    for(int i=0;i<5;i++)
                    {
                        int x=9+3*i, y=16+(5*i)%6;
                        Oval(x,y,2,2,ink);
                        Oval(x,y+1,2,1,edge);
                    }
            }
            Basil(18,22);
        }
        string path = "Assets/Models/Cellar/T_" + name + ".png";
        File.WriteAllBytes(path,sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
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

    [MenuItem("Tools/Let Him Cook/Bake menu icons")]
    public static void Bake()
    {
        foreach (var id in new[] {"Pasta","Passata"})
        {
            var item = AssetDatabase.LoadAssetAtPath<IngredientData>("Assets/Resources/Ingredients/Ing_"+id+".asset");
            item.sprite = Paint(id=="Pasta" ? "Semolina" : id);
            if (item.sprite == null) throw new InvalidDataException(id);
            EditorUtility.SetDirty(item);
        }
        foreach (var id in new[] {"Pasta","Salsa","Ragu"})
        {
            var dish = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Recipes/Recipe_"+id+".asset");
            dish.icon = Paint(id);
            if (dish.icon == null) throw new InvalidDataException(id);
            EditorUtility.SetDirty(dish);
        }
        AssetDatabase.SaveAssets();
    }
}
