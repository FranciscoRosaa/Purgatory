using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class BuildPerkIconLibrary
{
    [MenuItem("Tools/Purgatory/Refresh Upgrade Icons")]
    public static void Build()
    {
        const string output="Assets/Resources/Upgrades/PerkIcons.asset";
        var folders=new[]{"Assets/Images/Upgrades","Assets/Imagens/Upgrades"}.Where(AssetDatabase.IsValidFolder).ToArray();
        if(folders.Length==0)return;
        var entries=AssetDatabase.FindAssets("t:Texture2D",folders)
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(path=>new PerkIconLibrary.Entry {
                id=Regex.Replace(Path.GetFileNameWithoutExtension(path).ToLowerInvariant(),"[^a-z0-9]",""),
                texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path) })
            .Where(entry=>entry.texture!=null)
            .GroupBy(entry=>entry.id).Select(group=>group.First())
            .OrderBy(entry=>entry.id).ToArray();
        var library=AssetDatabase.LoadAssetAtPath<PerkIconLibrary>(output);
        if(library==null)
        {
            library=ScriptableObject.CreateInstance<PerkIconLibrary>();
            AssetDatabase.CreateAsset(library,output);
        }
        library.entries=entries;
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
    }
}
