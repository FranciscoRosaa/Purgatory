using System;
using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(menuName="Purgatory/Upgrade UI Settings",fileName="UpgradeUISettings")]
public sealed class UpgradeUISettings : ScriptableObject
{
    [Serializable]
    public sealed class UpgradeVisual
    {
        public string id;
        public string displayName;
        public string tier;
        [TextArea(3,7)] public string description;
        public Texture2D image;
        public bool customDiamondColor;
        public Color diamondColor=new Color(.025f,.05f,.035f,.97f);
        public Color iconTint=Color.white;
    }
    [Serializable]
    public sealed class PanelAppearance
    {
        public Color background=new Color(.018f,.035f,.022f,.92f);
        public Color border=new Color(.05f,.08f,.05f,1f);
        public Vector2 borderSize=new Vector2(2f,-2f);
        public Color iconTint=Color.white;
    }
    [Serializable]
    public sealed class DiamondAppearance
    {
        public Color background=new Color(.025f,.05f,.035f,.97f);
        public Color border=new Color(.01f,.02f,.015f,1f);
        public Color selectedBorder=Color.white;
        [Min(0f)] public float borderWidth=2f;
        public Color iconTint=Color.white;
        public ColorBlock interactionColors=ColorBlock.defaultColorBlock;
    }
    [Serializable]
    public sealed class ButtonAppearance
    {
        public Color selectBackground=new Color(.19f,.56f,.27f,.98f);
        public Color blockBackground=new Color(.55f,.08f,.055f,.98f);
        public ColorBlock interactionColors=ColorBlock.defaultColorBlock;
    }
    [Serializable]
    public sealed class TextAppearance
    {
        [Tooltip("Leave empty to use the current built-in font.")] public Font font;
        public Color title=new Color(.95f,.96f,.92f);
        public Color tier=new Color(.95f,.96f,.92f);
        public Color description=new Color(.95f,.96f,.92f);
        public Color numbers=new Color(.95f,.96f,.92f);
        public Color buttons=new Color(.95f,.96f,.92f);
        public Color shortcuts=new Color(.95f,.96f,.92f);
        public Color messages=new Color(.95f,.96f,.92f);
        public Color outline=Color.black;
        public Vector2 outlineSize=new Vector2(1f,-1f);
        [Min(8)] public int titleSize=27;
        [Min(8)] public int tierSize=18;
        [Min(8)] public int descriptionSize=19;
        [Min(8)] public int numberSize=19;
        [Min(8)] public int buttonSize=25;
        [Min(8)] public int shortcutSize=14;
        [Min(8)] public int emptyMessageSize=23;
        [Min(8)] public int toastSize=25;
    }
    [Serializable]
    public sealed class LayoutSettings
    {
        [Min(24f)] public float diamondSize=84f;
        [Min(4f)] public float iconSize=38f;
        [Min(0f)] public float horizontalSpacing=108f;
        [Min(0f)] public float verticalSpacing=72f;
        public float topOffset=65f;
        public float numberOffset=44f;
        public Vector2 panelPosition=new Vector2(0f,-30f);
        public Vector2 panelSize=new Vector2(560f,220f);
        public Vector2 titlePosition=new Vector2(60f,78f);
        public Vector2 titleSize=new Vector2(390f,38f);
        public Vector2 tierPosition=new Vector2(-211f,78f);
        public Vector2 tierSize=new Vector2(110f,32f);
        public Vector2 descriptionPosition=new Vector2(52f,19f);
        public Vector2 descriptionSize=new Vector2(405f,70f);
        public Vector2 largeIconPosition=new Vector2(-205f,-45f);
        [Min(4f)] public float largeIconSize=98f;
        public Vector2 buttonSize=new Vector2(220f,50f);
        public Vector2 selectPosition=new Vector2(-145f,-152f);
        public Vector2 blockPosition=new Vector2(145f,-152f);
        public float shortcutOffset=-43f;
        public Vector2 emptyMessagePosition=new Vector2(0f,-90f);
        public Vector2 toastPosition=new Vector2(0f,-56f);
        [Min(.1f)] public float toastDuration=3f;
    }
    [Serializable]
    public sealed class Labels
    {
        public string select="SELECT",block="BLOCK",blockUsed="BLOCK USED";
        public string pending="WAITING...",acquired="ACQUIRED";
        public string selectShortcut="ENTER",blockShortcut="BACKSPACE";
        public string empty="No upgrades available for this run.";
        public string acquiredPrefix="UPGRADE ACQUIRED: ";
    }

    public UpgradeVisual[] upgrades=Array.Empty<UpgradeVisual>();
    public PanelAppearance panel=new PanelAppearance();
    public DiamondAppearance diamonds=new DiamondAppearance();
    public ButtonAppearance buttons=new ButtonAppearance();
    public TextAppearance text=new TextAppearance();
    public LayoutSettings layout=new LayoutSettings();
    public Labels labels=new Labels();
    [NonSerialized] private int revision;
    public int Revision=>revision;
    private void OnValidate(){revision++;}
    public UpgradeVisual Find(string id)=>Array.Find(upgrades,p=>p!=null && p.id==id);
    internal string NameFor(PerkDefinition perk)=>Find(perk.id)?.displayName ?? perk.name;
    internal string TierFor(PerkDefinition perk)=>Find(perk.id)?.tier ?? perk.rarity;
    internal string DescriptionFor(PerkDefinition perk)=>Find(perk.id)?.description ?? DefaultDescription(perk);
    internal Texture2D ImageFor(string id)
    {
        var visual=Find(id);
        return visual!=null?visual.image:PerkIconLibrary.Find(id);
    }
    internal Color ColorFor(string id)
    {
        var visual=Find(id);
        return visual!=null && visual.customDiamondColor?visual.diamondColor:diamonds.background;
    }
    internal Color TintFor(string id)=>Find(id)?.iconTint ?? Color.white;
    public static string DefaultDescription(PerkDefinition perk)
    {
        switch(perk.id)
        {
            case "vitality":return "Gain 25 maximum health and restore 25 health.";
            case "power":return "Your attacks deal 2 more damage.";
            case "force":return "Increased knockback and +2 M2 damage.";
            case "range":return "Increase M1 range and deal 2 more lunge damage.";
            case "agility":return "Move faster.";
            case "precision":return "20% critical chance. Critical hits deal 20% extra damage.";
            default:return perk.description;
        }
    }
}
