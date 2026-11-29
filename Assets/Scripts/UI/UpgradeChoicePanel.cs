using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public sealed class UpgradeChoicePanel : MonoBehaviour
{
    private static UpgradeChoicePanel active;
    private bool testingAllUpgrades;
    private int testPage;
    private Button previousTestPage,nextTestPage;
    private Text testPageLabel;
    public static bool TestPreviewOpen=>active!=null && active.testingAllUpgrades;
    [SerializeField] private UpgradeUISettings settings;
    public UpgradeUISettings Settings=>settings;
    private int appearanceRevision=-1;
    private Text selectShortcut,blockShortcut;
    private readonly Button[] buttons=new Button[6];
    private readonly PerkDiamondGraphic[] diamonds=new PerkDiamondGraphic[6];
    private readonly RawImage[] icons=new RawImage[6];
    private readonly Text[] numbers=new Text[6];
    private Action<string> choose,block;
    private RunPerkState state;
    private GameObject detail;
    private Text perkName,tier,description,selectLabel,blockLabel,empty,toast;
    private RawImage detailIcon;
    private Button selectButton,blockButton;
    private string previewId="";
    private bool windowOpen,pending;
    private int shownRound,announcedRound;
    private float toastUntil;
    private static readonly Color Paper=new Color(.95f,.96f,.92f);

    public static bool ConsumesKey(string key)
    {
        if(active==null || !active.windowOpen || active.state==null || active.state.Selected.Length>0 || active.state.Choices.Length==0)return false;
        return key=="enter" || key=="numpadEnter" || key=="backspace" || key=="1" || key=="2" || key=="3" || key=="4" || key=="5" || key=="6";
    }
    internal static UpgradeChoicePanel Create(Transform parent,Action<string> onChoose,Action<string> onBlock)
    {
        if(UnityEngine.Object.FindAnyObjectByType<EventSystem>()==null)
        {
            var events=new GameObject("Gameplay EventSystem",typeof(EventSystem),typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            events.transform.SetParent(parent,false);
            events.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        }
        var root=new GameObject("Round Perk Choices",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=200;
        var scale=root.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1280f,720f);scale.matchWidthOrHeight=.5f;
        var panel=root.AddComponent<UpgradeChoicePanel>();active=panel;
        panel.settings=Resources.Load<UpgradeUISettings>("Upgrades/UpgradeUISettings");
        if(panel.settings==null)panel.settings=ScriptableObject.CreateInstance<UpgradeUISettings>();
        panel.choose=onChoose;panel.block=onBlock;panel.Build();panel.RefreshAppearance();root.SetActive(false);return panel;
    }
    private void Build()
    {
        for(int i=0;i<6;i++)
        {
            int index=i;
            var r=Rect("Upgrade "+(i+1),transform,new Vector2(.5f,1f),Vector2.zero,new Vector2(84f,84f));
            diamonds[i]=r.gameObject.AddComponent<PerkDiamondGraphic>();
            buttons[i]=r.gameObject.AddComponent<Button>();buttons[i].targetGraphic=diamonds[i];NoNavigation(buttons[i]);
            buttons[i].onClick.AddListener(()=>Browse(index));
            icons[i]=Icon(r,"Upgrade Icon",Vector2.zero,38f);
            numbers[i]=Label(r,(i+1).ToString(),new Vector2(.5f,.5f),new Vector2(0f,-44f),new Vector2(32f,28f),19,TextAnchor.MiddleCenter);
        }
        detail=Rect("Upgrade Details",transform,new Vector2(.5f,.5f),new Vector2(0f,-30f),new Vector2(560f,220f)).gameObject;
        var background=detail.AddComponent<Image>();background.color=new Color(.018f,.035f,.022f,.92f);background.raycastTarget=true;
        var border=detail.AddComponent<Outline>();border.effectColor=new Color(.05f,.08f,.05f,1f);border.effectDistance=new Vector2(2f,-2f);
        tier=Label(detail.transform,"",new Vector2(.5f,.5f),new Vector2(-211f,78f),new Vector2(110f,32f),18,TextAnchor.MiddleLeft);
        perkName=Label(detail.transform,"",new Vector2(.5f,.5f),new Vector2(60f,78f),new Vector2(390f,38f),27,TextAnchor.MiddleRight);
        description=Label(detail.transform,"",new Vector2(.5f,.5f),new Vector2(52f,19f),new Vector2(405f,70f),19,TextAnchor.UpperRight);
        detailIcon=Icon(detail.transform,"Large Upgrade Icon",new Vector2(-205f,-45f),98f);
        selectButton=ActionButton("SELECT",new Vector2(-145f,-152f),new Color(.19f,.56f,.27f,.98f),SelectPreview);
        selectLabel=selectButton.GetComponentInChildren<Text>();
        blockButton=ActionButton("BLOCK",new Vector2(145f,-152f),new Color(.55f,.08f,.055f,.98f),BlockPreview);
        blockLabel=blockButton.GetComponentInChildren<Text>();
        selectShortcut=Label(selectButton.transform,"ENTER",new Vector2(.5f,.5f),new Vector2(0f,-43f),new Vector2(220f,22f),14,TextAnchor.MiddleCenter);
        blockShortcut=Label(blockButton.transform,"BACKSPACE",new Vector2(.5f,.5f),new Vector2(0f,-43f),new Vector2(220f,22f),14,TextAnchor.MiddleCenter);
        
        empty=Label(transform,"No upgrades available for this run.",new Vector2(.5f,1f),new Vector2(0f,-90f),new Vector2(650f,48f),23,TextAnchor.MiddleCenter);
        toast=Label(transform,"",new Vector2(.5f,1f),new Vector2(0f,-56f),new Vector2(760f,48f),25,TextAnchor.MiddleCenter);
        detail.SetActive(false);empty.gameObject.SetActive(false);toast.gameObject.SetActive(false);
    }
    internal void Present(RunPerkState value,float remaining,bool waiting)
    {
        state=value;pending=waiting;windowOpen=remaining>0f && state.OfferRound>0;
        if(state.Selected.Length>0 && remaining>0f)
        {
            announcedRound=state.OfferRound;windowOpen=false;toastUntil=0f;gameObject.SetActive(false);return;
        }
        if(appearanceRevision!=settings.Revision)RefreshAppearance();
        if(!windowOpen && state.Selected.Length>0 && state.OfferRound>announcedRound)
        {
            announcedRound=state.OfferRound;toastUntil=Time.unscaledTime+settings.layout.toastDuration;gameObject.SetActive(true);
            foreach(var b in buttons)b.gameObject.SetActive(false);
            detail.SetActive(false);empty.gameObject.SetActive(false);
            var acquired=PerkCatalog.Current.Find(state.Selected);
            toast.text=settings.labels.acquiredPrefix+(acquired!=null?settings.NameFor(acquired):state.Selected);
            toast.gameObject.SetActive(true);return;
        }
        gameObject.SetActive(windowOpen);if(!windowOpen)return;
        toastUntil=0f;toast.gameObject.SetActive(false);
        if(shownRound!=state.OfferRound){shownRound=state.OfferRound;previewId="";}
        if(state.Selected.Length>0){previewId=state.Selected;announcedRound=state.OfferRound;}
        if(Array.IndexOf(state.Choices,previewId)<0)previewId="";
        Render();
    }
    private void Render()
    {
        if(state==null)return;
        int count=state.Choices.Length;empty.gameObject.SetActive(count==0);
        for(int i=0;i<6;i++)
        {
            bool visible=i<count;buttons[i].gameObject.SetActive(visible);if(!visible)continue;
            string id=state.Choices[i];((RectTransform)buttons[i].transform).anchoredPosition=Position(i,count);
            diamonds[i].Configure(settings.ColorFor(id),settings.diamonds.border,settings.diamonds.selectedBorder,settings.diamonds.borderWidth);
            diamonds[i].Selected=id==previewId;SetIcon(icons[i],settings.ImageFor(id),settings.layout.iconSize);
            icons[i].color=settings.diamonds.iconTint*settings.TintFor(id);
            numbers[i].text=(i+1).ToString();buttons[i].interactable=!pending && state.Selected.Length==0;
        }
        var perk=PerkCatalog.Current.Find(previewId);detail.SetActive(perk!=null);if(perk==null)return;
        perkName.text=settings.NameFor(perk);tier.text=settings.TierFor(perk);description.text=settings.DescriptionFor(perk);
        SetIcon(detailIcon,settings.ImageFor(perk.id),settings.layout.largeIconSize);
        detailIcon.color=settings.panel.iconTint*settings.TintFor(perk.id);
        selectButton.gameObject.SetActive(!testingAllUpgrades);
        blockButton.gameObject.SetActive(!testingAllUpgrades);
        selectButton.interactable=CanAct;
        blockButton.interactable=CanAct && !state.BlockUsed;
        blockLabel.text=state.BlockUsed?settings.labels.blockUsed:settings.labels.block;
        selectLabel.text=pending?settings.labels.pending:state.Selected==perk.id?settings.labels.acquired:settings.labels.select;
    }
    private bool CanAct=>!testingAllUpgrades && windowOpen && !pending && state!=null && state.OfferOpen && state.Selected.Length==0 && Array.IndexOf(state.Choices,previewId)>=0;
    private void Browse(int index)
    {
        if(!windowOpen || pending || state==null || state.Selected.Length>0 || index>=state.Choices.Length)return;
        previewId=state.Choices[index];Render();EventSystem.current?.SetSelectedGameObject(null);
    }
    private void SelectPreview(){if(!CanAct)return;PlayerBindings.SuppressUntilReleaseFrame();pending=true;Render();choose?.Invoke(previewId);}
    private void BlockPreview(){if(!CanAct || state.BlockUsed)return;PlayerBindings.SuppressUntilReleaseFrame();pending=true;Render();block?.Invoke(previewId);}
    private void Update()
    {
        if(appearanceRevision!=settings.Revision)RefreshAppearance();
        if(toastUntil>0f && Time.unscaledTime>=toastUntil){gameObject.SetActive(false);return;}
        if(!windowOpen || pending || state==null || state.Selected.Length>0 || KeybindSettingsPanel.IsOpen)return;
        var keyboard=Keyboard.current;if(keyboard==null)return;
        if(testingAllUpgrades)
        {
            if(keyboard.leftArrowKey.wasPressedThisFrame)ChangeTestPage(-1);
            if(keyboard.rightArrowKey.wasPressedThisFrame)ChangeTestPage(1);
        }
        var keys=new[]{keyboard.digit1Key,keyboard.digit2Key,keyboard.digit3Key,keyboard.digit4Key,keyboard.digit5Key,keyboard.digit6Key};
        for(int i=0;i<keys.Length;i++)if(keys[i].wasPressedThisFrame){Browse(i);break;}
        if(keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)SelectPreview();
        else if(keyboard.backspaceKey.wasPressedThisFrame)BlockPreview();
    }
    private void OnDestroy(){if(active==this)active=null;}
    internal void SetAllUpgradesTestPreview(bool enabled)
    {
        if(enabled)
        {
            testingAllUpgrades=true;testPage=0;
            if(testPageLabel==null)
            {
                testPageLabel=Label(transform,"",new Vector2(.5f,1f),new Vector2(0f,-12f),new Vector2(500f,22f),15,TextAnchor.MiddleCenter);
                previousTestPage=TestPageButton("PREVIOUS",-240f,()=>ChangeTestPage(-1));
                nextTestPage=TestPageButton("NEXT",240f,()=>ChangeTestPage(1));
            }
            RefreshAppearance();ShowTestPage();
        }
        else
        {
            testingAllUpgrades=false;windowOpen=false;previewId="";state=null;toastUntil=0f;
            if(testPageLabel!=null){testPageLabel.gameObject.SetActive(false);previousTestPage.gameObject.SetActive(false);nextTestPage.gameObject.SetActive(false);}
            gameObject.SetActive(false);
        }
    }
    private Button TestPageButton(string caption,float x,UnityEngine.Events.UnityAction callback)
    {
        var rect=Rect(caption,transform,new Vector2(.5f,1f),new Vector2(x,-65f),new Vector2(120f,34f));
        rect.gameObject.AddComponent<Image>().color=new Color(.08f,.14f,.11f,.98f);
        var button=rect.gameObject.AddComponent<Button>();NoNavigation(button);button.onClick.AddListener(callback);
        Label(rect,caption,new Vector2(.5f,.5f),Vector2.zero,new Vector2(116f,32f),16,TextAnchor.MiddleCenter);
        return button;
    }
    private void ChangeTestPage(int delta)
    {
        int last=Mathf.Max(0,(PerkCatalog.Current.perks.Length-1)/6);
        int next=Mathf.Clamp(testPage+delta,0,last);
        if(next==testPage)return;
        testPage=next;ShowTestPage();
    }
    private void ShowTestPage()
    {
        var catalog=PerkCatalog.Current.perks;
        int start=testPage*6,count=Mathf.Min(6,catalog.Length-start);
        var ids=new string[count];for(int i=0;i<count;i++)ids[i]=catalog[start+i].id;
        var preview=new RunPerkState();
        preview.ApplyReplica(1u,0UL,"",1,"",ids,true);
        previewId="";
        Present(preview,float.PositiveInfinity,false);
        testPageLabel.gameObject.SetActive(true);previousTestPage.gameObject.SetActive(true);nextTestPage.gameObject.SetActive(true);
        testPageLabel.text="TEST PREVIEW  "+(testPage+1)+" / "+Mathf.CeilToInt(catalog.Length/6f)+"  -  "+catalog.Length+" upgrades";
        previousTestPage.interactable=testPage>0;
        nextTestPage.interactable=start+count<catalog.Length;
    }
    private Vector2 Position(int index,int count)
    {
        float spacing=settings.layout.horizontalSpacing;
        float top=-settings.layout.topOffset;
        float vertical=settings.layout.verticalSpacing;
        if(count<=3)return new Vector2((index-(count-1)*.5f)*spacing,top);
        if(index<3)return new Vector2((index-1)*spacing,top);
        if(index<5)return new Vector2((index-3-(Mathf.Min(2,count-3)-1)*.5f)*spacing,top-vertical);
        return new Vector2(0f,top-2f*vertical);
    }
    private Button ActionButton(string name,Vector2 position,Color color,UnityEngine.Events.UnityAction callback)
    {
        var r=Rect(name,detail.transform,new Vector2(.5f,.5f),position,new Vector2(220f,50f));r.gameObject.AddComponent<Image>().color=color;
        var button=r.gameObject.AddComponent<Button>();NoNavigation(button);button.onClick.AddListener(callback);
        Label(r,name,new Vector2(.5f,.5f),Vector2.zero,new Vector2(210f,48f),25,TextAnchor.MiddleCenter);return button;
    }
    private static void NoNavigation(Button button){var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;}
    private static RawImage Icon(Transform parent,string name,Vector2 position,float size)
    {
        var r=Rect(name,parent,new Vector2(.5f,.5f),position,new Vector2(size,size));var image=r.gameObject.AddComponent<RawImage>();image.raycastTarget=false;return image;
    }
    private static void SetIcon(RawImage icon,Texture2D texture,float size)
    {
        icon.texture=texture;icon.enabled=texture!=null;if(texture==null)return;
        float scale=size/Mathf.Max(texture.width,texture.height);icon.rectTransform.sizeDelta=new Vector2(texture.width*scale,texture.height*scale);
    }
    private static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;
    }
    private static Text Label(Transform parent,string text,Vector2 anchor,Vector2 position,Vector2 size,int fontSize,TextAnchor alignment)
    {
        var r=Rect(text,parent,anchor,position,size);var t=r.gameObject.AddComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=text;t.color=Paper;t.fontSize=fontSize;t.alignment=alignment;t.raycastTarget=false;
        var outline=r.gameObject.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(1f,-1f);return t;
    }
    public void RefreshAppearance()
    {
        if(settings==null || detail==null)return;
        appearanceRevision=settings.Revision;
        var layout=settings.layout;
        SetRect((RectTransform)detail.transform,layout.panelPosition,layout.panelSize);
        detail.GetComponent<Image>().color=settings.panel.background;
        var border=detail.GetComponent<Outline>();border.effectColor=settings.panel.border;border.effectDistance=settings.panel.borderSize;
        SetRect(perkName.rectTransform,layout.titlePosition,layout.titleSize);
        SetRect(tier.rectTransform,layout.tierPosition,layout.tierSize);
        SetRect(description.rectTransform,layout.descriptionPosition,layout.descriptionSize);
        detailIcon.rectTransform.anchoredPosition=layout.largeIconPosition;
        SetRect((RectTransform)selectButton.transform,layout.selectPosition,layout.buttonSize);
        SetRect((RectTransform)blockButton.transform,layout.blockPosition,layout.buttonSize);
        selectButton.GetComponent<Image>().color=settings.buttons.selectBackground;
        blockButton.GetComponent<Image>().color=settings.buttons.blockBackground;
        selectButton.colors=blockButton.colors=settings.buttons.interactionColors;
        SetRect(selectLabel.rectTransform,Vector2.zero,new Vector2(layout.buttonSize.x-10f,layout.buttonSize.y-2f));
        SetRect(blockLabel.rectTransform,Vector2.zero,new Vector2(layout.buttonSize.x-10f,layout.buttonSize.y-2f));
        SetRect(selectShortcut.rectTransform,new Vector2(0f,layout.shortcutOffset),new Vector2(layout.buttonSize.x,22f));
        SetRect(blockShortcut.rectTransform,new Vector2(0f,layout.shortcutOffset),new Vector2(layout.buttonSize.x,22f));
        selectShortcut.text=settings.labels.selectShortcut;blockShortcut.text=settings.labels.blockShortcut;
        empty.text=settings.labels.empty;empty.rectTransform.anchoredPosition=layout.emptyMessagePosition;
        toast.rectTransform.anchoredPosition=layout.toastPosition;
        Font font=settings.text.font!=null?settings.text.font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach(var label in GetComponentsInChildren<Text>(true))
        {
            label.font=font;
            var outline=label.GetComponent<Outline>();
            if(outline!=null){outline.effectColor=settings.text.outline;outline.effectDistance=settings.text.outlineSize;}
        }
        StyleText(perkName,settings.text.titleSize,settings.text.title);
        StyleText(tier,settings.text.tierSize,settings.text.tier);
        StyleText(description,settings.text.descriptionSize,settings.text.description);
        StyleText(selectLabel,settings.text.buttonSize,settings.text.buttons);
        StyleText(blockLabel,settings.text.buttonSize,settings.text.buttons);
        StyleText(selectShortcut,settings.text.shortcutSize,settings.text.shortcuts);
        StyleText(blockShortcut,settings.text.shortcutSize,settings.text.shortcuts);
        StyleText(empty,settings.text.emptyMessageSize,settings.text.messages);
        StyleText(toast,settings.text.toastSize,settings.text.messages);
        for(int i=0;i<6;i++)
        {
            ((RectTransform)buttons[i].transform).sizeDelta=Vector2.one*layout.diamondSize;
            buttons[i].colors=settings.diamonds.interactionColors;
            numbers[i].rectTransform.anchoredPosition=new Vector2(0f,-layout.numberOffset);
            StyleText(numbers[i],settings.text.numberSize,settings.text.numbers);
        }
        if(state!=null && windowOpen)Render();
        if(state!=null && toast.gameObject.activeSelf && state.Selected.Length>0)
        {
            var selected=PerkCatalog.Current.Find(state.Selected);
            if(selected!=null)toast.text=settings.labels.acquiredPrefix+settings.NameFor(selected);
        }
    }
    private static void SetRect(RectTransform rect,Vector2 position,Vector2 size)
    {rect.anchoredPosition=position;rect.sizeDelta=size;}
    private static void StyleText(Text label,int size,Color color)
    {label.fontSize=Mathf.Max(8,size);label.color=color;}

}
