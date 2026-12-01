using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public enum PlayerAction { Forward, Backward, Left, Right, Dash, PrimaryAttack, AreaAttack, Special, Lunge }

public static class PlayerBindings
{
    private const string Prefix="Purgatory.Controls.v1.";
    private static readonly string[,] Defaults={
        {"<Keyboard>/w","<Keyboard>/upArrow"},{"<Keyboard>/s","<Keyboard>/downArrow"},
        {"<Keyboard>/a","<Keyboard>/leftArrow"},{"<Keyboard>/d","<Keyboard>/rightArrow"},
        {"<Keyboard>/leftShift","<Keyboard>/rightShift"},{"<Mouse>/leftButton",""},{"<Mouse>/rightButton",""},{"<Keyboard>/f",""},{"<Mouse>/middleButton",""}};
    public static readonly string[] Labels={"Move forward","Move backward","Move left","Move right","Dodge / Dash","Primary attack (M1)","Area attack (M2)","Special","Lunge attack"};
    public static bool Blocked=>KeybindSettingsPanel.IsOpen || UpgradeChoicePanel.TestPreviewOpen || Time.frameCount<=blockedUntil;
    private static int blockedUntil=-1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInputSuppression() => blockedUntil = -1;

    public static void SuppressUntilReleaseFrame()=>blockedUntil=Time.frameCount+2;
    private static string Pref(PlayerAction action,int slot)=>Prefix+action+"."+slot;
    public static string Get(PlayerAction action,int slot)=>PlayerPrefs.GetString(Pref(action,slot),Defaults[(int)action,slot]);
    public static string Label(string path)
    {
        if(string.IsNullOrEmpty(path))return "Unassigned";
        var control=InputSystem.FindControl(path);
        if(control!=null)return control.displayName;
        return path.Substring(path.LastIndexOf('/')+1);
    }
    public static bool TrySet(PlayerAction action,int slot,string path,out string error)
    {
        if(slot<0 || slot>1 || (int)action<0 || (int)action>=Labels.Length){error="Invalid binding.";return false;}
        path=path??"";
        if(path.Length>0 && (!path.StartsWith("<Keyboard>/") && !path.StartsWith("<Mouse>/") || path.EndsWith("/escape") || path.EndsWith("/delete")))
        {error="Choose a keyboard key or mouse button.";return false;}
        if(path.Length>0)
            for(int a=0;a<Labels.Length;a++)for(int s=0;s<2;s++)
                if((a!=(int)action || s!=slot) && Get((PlayerAction)a,s)==path)
                {error="Already assigned to "+Labels[a]+". Clear that slot first.";return false;}
        PlayerPrefs.SetString(Pref(action,slot),path);PlayerPrefs.Save();error="";SuppressUntilReleaseFrame();return true;
    }
    public static void ResetDefaults()
    {
        for(int a=0;a<Labels.Length;a++)for(int s=0;s<2;s++)PlayerPrefs.DeleteKey(Pref((PlayerAction)a,s));
        PlayerPrefs.Save();SuppressUntilReleaseFrame();
    }
    public static bool Held(PlayerAction action)=>Read(action,false);
    public static bool Pressed(PlayerAction action)=>Read(action,true);
    private static bool Read(PlayerAction action,bool pressed)
    {
        if(Blocked)return false;
        for(int slot=0;slot<2;slot++)
        {
            var path=Get(action,slot);if(path.Length==0)continue;
            var control=InputSystem.FindControl(path) as ButtonControl;
            if(pressed && control!=null && control.device is Keyboard && UpgradeChoicePanel.ConsumesKey(control.name))continue;
            if(pressed && control!=null && control.device is Mouse && UnityEngine.EventSystems.EventSystem.current!=null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())continue;
            if(control!=null && (pressed?control.wasPressedThisFrame:control.isPressed))return true;
        }
        return false;
    }
}
