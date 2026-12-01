using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public sealed class KeybindSettingsPanel : MonoBehaviour
{
    private static KeybindSettingsPanel active;
    public static bool IsOpen=>active!=null;
    private readonly Text[,] labels=new Text[PlayerBindings.Labels.Length,2];
    private Text hint;
    private Button back,reset;
    private int listeningAction=-1,listeningSlot,listenAfter;
    private static readonly Color Ink=new Color(.055f,.085f,.10f,.98f),Gold=new Color(1,.71f,.35f),Paper=new Color(.94f,.92f,.83f);
    public static void Show()
    {
        if(active!=null)return;
        var go=new GameObject("Controls Settings",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        active=go.AddComponent<KeybindSettingsPanel>();
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30000;
        var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        active.Build();PlayerBindings.SuppressUntilReleaseFrame();
    }
    public static void Install(Transform settings)
    {
        if(settings.Find("Controls")!=null)return;
        var template=settings.Find("Fullscreen");var go=Instantiate(template.gameObject,settings,false);go.name="Controls";
        var rect=(RectTransform)go.transform;rect.anchoredPosition=new Vector2(0,-188);rect.sizeDelta=new Vector2(588,40);
        var button=go.GetComponent<Button>();button.onClick=new Button.ButtonClickedEvent();button.onClick.AddListener(Show);
        MenuAudio.BindClick(button);
        go.GetComponentInChildren<Text>(true).text="CONTROLS / KEYBINDS";
        var back=(RectTransform)settings.Find("Back");back.anchoredPosition=new Vector2(0,-242);back.sizeDelta=new Vector2(588,48);
    }
    private void Build()
    {
        var shade=Rect("Backdrop",transform,Vector2.zero,Vector2.zero);shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;shade.sizeDelta=Vector2.zero;shade.gameObject.AddComponent<Image>().color=new Color(0,0,0,.8f);
        var panel=Rect("Controls",transform,Vector2.zero,new Vector2(940,640));panel.gameObject.AddComponent<Image>().color=Ink;
        TextAt(panel,"CONTROLS",new Vector2(-400,263),new Vector2(800,42),30,Gold);
        TextAt(panel,"Choose a slot, then press a key or mouse button.",new Vector2(-400,214),new Vector2(800,30),18,Paper);
        TextAt(panel,"ACTION",new Vector2(-400,166),new Vector2(330,28),15,Gold);
        TextAt(panel,"PRIMARY",new Vector2(-35,166),new Vector2(205,28),15,Gold);
        TextAt(panel,"SECONDARY",new Vector2(205,166),new Vector2(205,28),15,Gold);
        for(int a=0;a<PlayerBindings.Labels.Length;a++)
        {
            float y=120-a*38;
            TextAt(panel,PlayerBindings.Labels[a],new Vector2(-400,y),new Vector2(340,34),19,Paper);
            for(int s=0;s<2;s++)
            {
                int action=a,slot=s;
                var b=ButtonAt(panel,"Bind "+a+" "+s,new Vector2(s==0?65:305,y),new Vector2(215,34),()=>Listen(action,slot));
                labels[a,s]=b.GetComponentInChildren<Text>();
            }
        }
        hint=TextAt(panel,"Esc cancels a change. Delete clears the selected slot.",new Vector2(-400,-226),new Vector2(810,45),16,Paper);
        reset=ButtonAt(panel,"Restore defaults",new Vector2(-235,-282),new Vector2(330,42),()=>{PlayerBindings.ResetDefaults();hint.text="Default controls restored.";Refresh();});
        back=ButtonAt(panel,"Back to settings",new Vector2(235,-282),new Vector2(330,42),Close);
        Refresh();EventSystem.current?.SetSelectedGameObject(null);
    }
    private void Listen(int action,int slot)
    {
        listeningAction=action;listeningSlot=slot;listenAfter=Time.frameCount+1;
        hint.text="Press a key or mouse button • Esc: cancel • Delete: clear";
        back.interactable=reset.interactable=false;Refresh();EventSystem.current?.SetSelectedGameObject(null);
    }
    private void Update()
    {
        var keyboard=Keyboard.current;
        if(listeningAction<0){if(keyboard?.escapeKey.wasPressedThisFrame==true)Close();return;}
        if(Time.frameCount<=listenAfter)return;
        if(keyboard?.escapeKey.wasPressedThisFrame==true){Finish("Change cancelled.");return;}
        if(keyboard?.deleteKey.wasPressedThisFrame==true){Assign("");return;}
        if(keyboard!=null)foreach(var key in keyboard.allKeys)if(key.wasPressedThisFrame){Assign("<Keyboard>/"+key.name);return;}
        var mouse=Mouse.current;if(mouse==null)return;
        foreach(var name in new[]{"leftButton","rightButton","middleButton","forwardButton","backButton"})
            if(((UnityEngine.InputSystem.Controls.ButtonControl)mouse[name]).wasPressedThisFrame){Assign("<Mouse>/"+name);return;}
    }
    private void Assign(string path)
    {
        if(PlayerBindings.TrySet((PlayerAction)listeningAction,listeningSlot,path,out var error))Finish("Controls saved.");
        else hint.text=error+" Press another key or Esc.";
    }
    private void Finish(string message){listeningAction=-1;back.interactable=reset.interactable=true;hint.text=message;PlayerBindings.SuppressUntilReleaseFrame();Refresh();}
    private void Refresh(){for(int a=0;a<PlayerBindings.Labels.Length;a++)for(int s=0;s<2;s++)labels[a,s].text=a==listeningAction && s==listeningSlot?"PRESS A KEY…":PlayerBindings.Label(PlayerBindings.Get((PlayerAction)a,s));}
    public void Close(){PlayerBindings.SuppressUntilReleaseFrame();active=null;Destroy(gameObject);}
    private void OnDestroy(){if(active==this)active=null;PlayerBindings.SuppressUntilReleaseFrame();}
    private static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;}
    private static Text TextAt(Transform parent,string text,Vector2 position,Vector2 size,int fontSize,Color color)
    {var r=Rect(text,parent,position+Vector2.right*size.x*.5f,size);var t=r.gameObject.AddComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=text;t.fontSize=fontSize;t.color=color;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;return t;}
    private static Button ButtonAt(Transform parent,string name,Vector2 position,Vector2 size,UnityEngine.Events.UnityAction action)
    {
        var r=Rect(name,parent,position,size);r.gameObject.AddComponent<Image>().color=new Color(.17f,.24f,.27f);
        var b=r.gameObject.AddComponent<Button>();var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
        b.onClick.AddListener(action);
        MenuAudio.BindClick(b);
        var t=TextAt(r,name,new Vector2(-size.x*.5f,0),size,18,Paper);t.alignment=TextAnchor.MiddleCenter;
        return b;
    }
}
