using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UpgradeUISettings))]
public sealed class UpgradeUISettingsEditor : Editor
{
    private int selected;
    private bool showPanel=true,showDiamonds,showButtons,showText,showLayout,showLabels;
    [MenuItem("Tools/Purgatory/Upgrade UI Settings")]
    public static void Open()
    {
        var asset=Resources.Load<UpgradeUISettings>("Upgrades/UpgradeUISettings");
        if(asset==null)return;
        Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);
    }
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("Edit the upgrade's presentation here. Gameplay IDs, effects and prerequisites stay unchanged. Changes also update the visible UI in Play Mode.",MessageType.Info);
        var array=serializedObject.FindProperty("upgrades");
        EditorGUILayout.LabelField("Upgrade details",EditorStyles.boldLabel);
        if(array.arraySize>0)
        {
            var names=Enumerable.Range(0,array.arraySize).Select(i=>{
                var item=array.GetArrayElementAtIndex(i);
                return item.FindPropertyRelative("displayName").stringValue+" ("+item.FindPropertyRelative("id").stringValue+")";
            }).ToArray();
            selected=Mathf.Clamp(EditorGUILayout.Popup("Upgrade",selected,names),0,array.arraySize-1);
            var perk=array.GetArrayElementAtIndex(selected);
            using(new EditorGUI.DisabledScope(true))EditorGUILayout.PropertyField(perk.FindPropertyRelative("id"),new GUIContent("Gameplay ID"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("displayName"),new GUIContent("Name"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("tier"),new GUIContent("Tier (display)"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("description"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("image"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("iconTint"));
            EditorGUILayout.PropertyField(perk.FindPropertyRelative("customDiamondColor"),new GUIContent("Custom diamond color"));
            if(perk.FindPropertyRelative("customDiamondColor").boolValue)EditorGUILayout.PropertyField(perk.FindPropertyRelative("diamondColor"));
        }
        else EditorGUILayout.HelpBox("No upgrade presentation entries have been configured.",MessageType.Warning);
        EditorGUILayout.Space();
        Group("Detail screen", "panel",ref showPanel);
        Group("Upgrade diamonds", "diamonds",ref showDiamonds);
        Group("Select / Block colors", "buttons",ref showButtons);
        Group("Text and font sizes", "text",ref showText);
        Group("Layout and spacing", "layout",ref showLayout);
        Group("Button labels and messages", "labels",ref showLabels);
        if(serializedObject.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(target);
            bool refreshed=false;
            foreach(var panel in UnityEngine.Object.FindObjectsByType<UpgradeChoicePanel>(FindObjectsInactive.Include))
                if(panel.Settings==target){panel.RefreshAppearance();refreshed=true;}
            if(refreshed){Canvas.ForceUpdateCanvases();UnityEditorInternal.InternalEditorUtility.RepaintAllViews();}
        }
    }
    private void Group(string title,string property,ref bool expanded)
    {
        expanded=EditorGUILayout.Foldout(expanded,title,true);
        if(!expanded)return;
        EditorGUI.indentLevel++;
        var group=serializedObject.FindProperty(property);
        var end=group.GetEndProperty();var item=group.Copy();bool children=true;
        while(item.NextVisible(children) && !SerializedProperty.EqualContents(item,end))
        {
            EditorGUILayout.PropertyField(item,true);children=false;
        }
        EditorGUI.indentLevel--;
    }
}
