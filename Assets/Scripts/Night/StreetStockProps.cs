using System;
using UnityEngine;

[Serializable]
public sealed class StreetStockProps
{
    [SerializeField] private Mesh box;
    [SerializeField] private Mesh produce;
    [SerializeField] private Material boards;
    [SerializeField] private Material paper;
    [SerializeField] private Material binding;
    [SerializeField] private Material tomatoes;

    public Transform Place(Transform parent, bool marketCrate, Vector3 offset = default)
    {
        if (box == null) return null;
        var stack = new GameObject(marketCrate ? "Produce crate" : "Delivery boxes").transform;
        stack.SetParent(parent, false);
        stack.SetPositionAndRotation(parent.position + parent.rotation * offset, parent.rotation);
        if (!marketCrate)
        {
            Block(stack, "Bottom carton", new Vector3(-0.10f, 0.24f, 0f), new Vector3(1.32f, 0.48f, 0.86f), paper);
            var carton = Block(stack, "Top carton", new Vector3(0.14f, 0.63f, 0.02f), new Vector3(0.84f, 0.30f, 0.67f), boards);
            carton.localRotation = Quaternion.Euler(0f, 10f, 0f);
            Block(carton, "Packing strap", new Vector3(0f, 0.50f, 0f), new Vector3(0.17f, 0.025f, 1.01f), paper);
            Block(stack, "Packing slip", new Vector3(-0.58f, 0.483f, -0.18f), new Vector3(0.18f, 0.012f, 0.19f), binding);
            return stack;
        }

        Block(stack, "Crate base", new Vector3(0f, 0.11f, 0f), new Vector3(1.34f, 0.18f, 0.86f), boards);
        foreach (int side in new[] { -1, 1 })
        {
            Block(stack, "Long slat", new Vector3(0f, 0.31f, side * 0.41f), new Vector3(1.34f, 0.26f, 0.08f), boards);
            Block(stack, "Short slat", new Vector3(side * 0.64f, 0.31f, 0f), new Vector3(0.08f, 0.26f, 0.80f), boards);
            foreach (int end in new[] { -1, 1 })
                Block(stack, "Corner cleat", new Vector3(side * 0.63f, 0.27f, end * 0.41f), new Vector3(0.13f, 0.54f, 0.11f), binding);
        }
        Block(stack, "Crate liner", new Vector3(0f, 0.22f, 0f), new Vector3(1.18f, 0.05f, 0.72f), paper);

        for (int i = 0; i < 7; i++)
        {
            float x = -0.45f + (i % 4) * 0.27f + (i >= 4 ? 0.12f : 0f);
            var piece = Block(stack, "Tomato", new Vector3(x, i % 3 == 0 ? 0.39f : 0.36f, i < 4 ? -0.16f : 0.15f),
                new Vector3(0.29f, 0.23f, 0.26f), tomatoes, produce);
            piece.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
        }
        return stack;
    }

    private Transform Block(Transform parent, string name, Vector3 position, Vector3 scale, Material material, Mesh mesh = null)
    {
        var block = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        var placement = block.transform;
        placement.SetParent(parent, false);
        placement.localPosition = position;
        placement.localScale = scale;
        block.GetComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : box;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;
        return placement;
    }
}
