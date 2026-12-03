using System;
using UnityEngine;

internal sealed class CharacterWardrobe : ScriptableObject
{
    [Serializable]
    internal sealed class Variant
    {
        public string label;
        public MeshSwap[] meshes;
        public MaterialSwap[] materials;

        internal Mesh MeshFor(Mesh original)
        {
            foreach (var swap in meshes)
                if (swap.original == original) return swap.replacement;
            return original;
        }

        internal Material MaterialFor(Material original)
        {
            foreach (var swap in materials)
                if (swap.original == original) return swap.replacement;
            return original;
        }
    }

    [Serializable]
    internal struct MeshSwap
    {
        public Mesh original, replacement;
    }

    [Serializable]
    internal struct MaterialSwap
    {
        public Material original, replacement;
    }

    [SerializeField] internal Variant[] shoes, pants, shirts, mouths, noses, eyes, hair;

    private static CharacterWardrobe catalog;

    internal static CharacterWardrobe Catalog
    {
        get
        {
            if (catalog == null) catalog = Resources.Load<CharacterWardrobe>("CharacterWardrobe/Variants");
            return catalog;
        }
    }

    internal static Variant For(Variant[] variants, int choice) =>
        variants != null && choice >= 2 && choice - 2 < variants.Length ? variants[choice - 2] : null;
}
