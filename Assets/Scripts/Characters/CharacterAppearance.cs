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
    private SkinnedMeshRenderer shirtRenderer, mouthRenderer;

    private void Awake()
    {
        SetSkin();
        SetFeatures(true, true);
    }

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
        if (medievalPants != null) medievalPants.SetActive(pants != 0);
        if (medievalShoes != null) medievalShoes.SetActive(shoes != 0);
        if (nose != null) nose.SetActive(noseChoice != 0);
        if (eyes != null) eyes.SetActive(eyesChoice != 0);
        if (hair != null) hair.SetActive(hairChoice != 0);
        SetFeatures(shirt != 0, mouth != 0);
    }

    private void SetFeatures(bool shirt, bool mouth)
    {
        if (body == null) return;
        if (linenTunic == null) linenTunic = Resources.Load<Mesh>("CharacterWardrobe/LinenTunic");
        if (neutralMouth == null) neutralMouth = Resources.Load<Mesh>("CharacterWardrobe/NeutralMouth");
        linenMaterials ??= LoadMaterials("LinenTunic", 4);
        mouthMaterials ??= LoadMaterials("NeutralMouth", 3);
        SetGarment(ref shirtRenderer, "Linen tunic", linenTunic, linenMaterials, shirt);
        SetGarment(ref mouthRenderer, "Neutral mouth", neutralMouth, mouthMaterials, mouth);
    }

    private static Material[] LoadMaterials(string name, int count)
    {
        var materials = new Material[count];
        for (int i = 0; i < count; i++) materials[i] = Resources.Load<Material>("CharacterWardrobe/" + name + i);
        return materials;
    }

    private void SetGarment(ref SkinnedMeshRenderer renderer, string name, Mesh mesh, Material[] materials, bool worn)
    {
        if (renderer == null)
        {
            var existing = body.transform.Find(name);
            if (existing != null) renderer = existing.GetComponent<SkinnedMeshRenderer>();
        }
        if (renderer == null && worn && mesh != null)
        {
            renderer = new GameObject(name).AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(body.transform, false);
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            renderer.rootBone = body.rootBone;
            renderer.bones = body.bones;
            renderer.localBounds = body.localBounds;
            renderer.updateWhenOffscreen = body.updateWhenOffscreen;
        }
        if (renderer != null && renderer.gameObject.activeSelf != worn) renderer.gameObject.SetActive(worn);
    }

    private void SetSkin()
    {
        if (body == null) return;
        var properties = new MaterialPropertyBlock();
        body.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", Skin);
        body.SetPropertyBlock(properties);
    }
}
