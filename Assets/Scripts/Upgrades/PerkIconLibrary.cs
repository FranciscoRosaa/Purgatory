using System;
using UnityEngine;

public sealed class PerkIconLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string id;
        public Texture2D texture;
    }
    public Entry[] entries = Array.Empty<Entry>();
    private static PerkIconLibrary loaded;
    internal static Texture2D Find(string id)
    {
        if (loaded == null) loaded = Resources.Load<PerkIconLibrary>("Upgrades/PerkIcons");
        if (loaded == null) return null;
        foreach (var entry in loaded.entries) if (entry.id == id) return entry.texture;
        return null;
    }
}
