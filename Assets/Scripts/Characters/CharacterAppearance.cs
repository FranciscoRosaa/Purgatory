using UnityEngine;

public sealed class CharacterAppearance : MonoBehaviour
{
    public GameObject medievalPants, medievalShoes, nose, eyes, hair;
    public SkinnedMeshRenderer body;
    public SkinnedMeshRenderer[] shoeSoles;
    public Mesh bareBody, clothedBody, shoesBody, fullyClothedBody;
    public static readonly Color Skin = new Color32(210, 161, 127, 255);
    private static Mesh linenTunic, neutralMouth;
    private static Material[] linenMaterials, mouthMaterials;
    private WardrobeSlot pantsSlot, shoesSlot, noseSlot, eyesSlot, hairSlot, shirtSlot, mouthSlot;

    private void Awake() => Apply(1);

    public void Apply(int pants, int shoes = 1, int noseChoice = 1, int eyesChoice = 1, int hairChoice = 1,
        int shirt = 1, int mouth = 1)
    {
        SetSkin();
        if (body != null)
        {
            var mesh = pants != 0 ? (shoes != 0 ? fullyClothedBody : clothedBody) :
                (shoes != 0 ? shoesBody : bareBody);
            if (mesh != null) body.sharedMesh = mesh;
        }
        var catalog = CharacterWardrobe.Catalog;
        if (pantsSlot == null && medievalPants != null) pantsSlot = new WardrobeSlot(medievalPants, catalog?.pants);
        if (shoesSlot == null && medievalShoes != null) shoesSlot = new WardrobeSlot(medievalShoes, catalog?.shoes);
        if (noseSlot == null && nose != null) noseSlot = new WardrobeSlot(nose, catalog?.noses);
        if (eyesSlot == null && eyes != null) eyesSlot = new WardrobeSlot(eyes, catalog?.eyes);
        if (hairSlot == null && hair != null) hairSlot = new WardrobeSlot(hair, catalog?.hair);
        pantsSlot?.Apply(pants);
        shoesSlot?.Apply(shoes);
        noseSlot?.Apply(noseChoice);
        eyesSlot?.Apply(eyesChoice);
        hairSlot?.Apply(hairChoice);
        SetFeatures(shirt, mouth, catalog);
    }

    private void SetFeatures(int shirt, int mouth, CharacterWardrobe catalog)
    {
        if (body == null) return;
        if (linenTunic == null) linenTunic = Resources.Load<Mesh>("CharacterWardrobe/LinenTunic");
        if (neutralMouth == null) neutralMouth = Resources.Load<Mesh>("CharacterWardrobe/NeutralMouth");
        linenMaterials ??= LoadMaterials("LinenTunic", 4);
        mouthMaterials ??= LoadMaterials("NeutralMouth", 3);
        shirtSlot ??= CreateSlot("Linen tunic", linenTunic, linenMaterials, catalog?.shirts);
        mouthSlot ??= CreateSlot("Neutral mouth", neutralMouth, mouthMaterials, catalog?.mouths);
        shirtSlot?.Apply(shirt);
        mouthSlot?.Apply(mouth);
    }

    private static Material[] LoadMaterials(string name, int count)
    {
        var materials = new Material[count];
        for (int i = 0; i < count; i++) materials[i] = Resources.Load<Material>("CharacterWardrobe/" + name + i);
        return materials;
    }

    private WardrobeSlot CreateSlot(string name, Mesh mesh, Material[] materials, CharacterWardrobe.Variant[] variants)
    {
        var existing = body.transform.Find(name);
        if (existing != null) return new WardrobeSlot(existing.gameObject, variants);
        if (mesh == null) return null;

        var renderer = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
        renderer.transform.SetParent(body.transform, false);
        renderer.sharedMesh = mesh;
        renderer.sharedMaterials = materials;
        renderer.rootBone = body.rootBone;
        renderer.bones = body.bones;
        renderer.localBounds = body.localBounds;
        renderer.updateWhenOffscreen = body.updateWhenOffscreen;
        return new WardrobeSlot(renderer.gameObject, variants);
    }

    private void SetSkin()
    {
        if (body == null) return;
        var properties = new MaterialPropertyBlock();
        body.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", Skin);
        body.SetPropertyBlock(properties);
    }

    private sealed class WardrobeSlot
    {
        private readonly GameObject root;
        private readonly SkinnedMeshRenderer[] renderers;
        private readonly Mesh[] meshes;
        private readonly Material[][] materials;
        private readonly CharacterWardrobe.Variant[] variants;
        private int equipped = -1;

        internal WardrobeSlot(GameObject root, CharacterWardrobe.Variant[] variants)
        {
            this.root = root;
            this.variants = variants;
            renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            meshes = new Mesh[renderers.Length];
            materials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                meshes[i] = renderers[i].sharedMesh;
                materials[i] = renderers[i].sharedMaterials;
                // Co-op avatars can be cloned from a player already wearing a variant.
                if (variants == null) continue;
                foreach (var variant in variants)
                {
                    foreach (var swap in variant.meshes)
                        if (swap.replacement == meshes[i]) meshes[i] = swap.original;
                    foreach (var swap in variant.materials)
                        for (int j = 0; j < materials[i].Length; j++)
                            if (swap.replacement == materials[i][j]) materials[i][j] = swap.original;
                }
            }
        }

        internal void Apply(int choice)
        {
            if (choice != 0 && choice != equipped)
            {
                var variant = CharacterWardrobe.For(variants, choice);
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMesh = variant == null ? meshes[i] : variant.MeshFor(meshes[i]);
                    var original = materials[i];
                    var replacement = original;
                    if (variant != null)
                    {
                        replacement = new Material[original.Length];
                        for (int j = 0; j < original.Length; j++) replacement[j] = variant.MaterialFor(original[j]);
                    }
                    renderers[i].sharedMaterials = replacement;
                }
                equipped = choice;
            }
            if (root.activeSelf != (choice != 0)) root.SetActive(choice != 0);
        }
    }
}
