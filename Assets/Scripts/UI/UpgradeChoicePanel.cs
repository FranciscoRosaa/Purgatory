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
    private readonly PerkCard[] cards=new PerkCard[6];
    private Action<string> choose,block;
    private RunPerkState state;
    private GameObject detail;
    private Text perkName,tier,description,selectLabel,blockLabel,empty,toast;
    private RawImage detailIcon;
    private Button selectButton,blockButton;
    private ButtonMotion selectFeedback,blockFeedback;
    private PanelMotion detailMotion,emptyMotion,toastMotion;
    private string previewId="";
    private string displayedPerk="";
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
        for(int i=0;i<cards.Length;i++)
        {
            var r=Rect("Upgrade "+(i+1),transform,new Vector2(.5f,1f),Vector2.zero,new Vector2(84f,84f));
            var face=Rect("Diamond",r,new Vector2(.5f,.5f),Vector2.zero,Vector2.zero);
            face.anchorMin=Vector2.zero;face.anchorMax=Vector2.one;
            var diamond=face.gameObject.AddComponent<PerkDiamondGraphic>();
            var button=face.gameObject.AddComponent<Button>();button.targetGraphic=diamond;NoNavigation(button);
            var card=new PerkCard(new PanelMotion(r),button,diamond,Icon(face,"Upgrade Icon",Vector2.zero,38f),
                Label(face,"",new Vector2(.5f,.5f),new Vector2(0f,-44f),new Vector2(32f,28f),19,TextAnchor.MiddleCenter));
            card.Number.name="Shortcut";
            cards[i]=card;
            button.onClick.AddListener(()=>{if(state!=null)Browse(Array.IndexOf(state.Choices,card.Id));});
            card.Motion.Hide();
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
        selectFeedback=new ButtonMotion(selectButton);
        blockFeedback=new ButtonMotion(blockButton);
        detailMotion=new PanelMotion((RectTransform)detail.transform);
        emptyMotion=new PanelMotion(empty.rectTransform);
        toastMotion=new PanelMotion(toast.rectTransform);
        detailMotion.Hide();emptyMotion.Hide();toastMotion.Hide();
    }
    internal void Present(RunPerkState value,float remaining,bool waiting)
    {
        if(appearanceRevision!=settings.Revision)RefreshAppearance();
        state=value;pending=waiting;
        if(remaining<=0f || state.OfferRound<=0 || state.Selected.Length>0)
        {
            if(windowOpen)CloseOffer(state.Selected);
            if(state.Selected.Length>0 && state.OfferRound>announcedRound)ShowAcquired();
            return;
        }

        if(!windowOpen || shownRound!=state.OfferRound)
        {
            shownRound=state.OfferRound;
            previewId=displayedPerk="";
            toastUntil=0f;
            toastMotion.Hide();detailMotion.Hide();emptyMotion.Hide();
            foreach(var card in cards){card.Id="";card.Motion.Hide();}
            gameObject.SetActive(true);
        }
        windowOpen=true;
        if(Array.IndexOf(state.Choices,previewId)<0)previewId="";
        Render();
    }

    internal void HideForDefeat()
    {
        windowOpen = false;
        gameObject.SetActive(false);
    }

    private void CloseOffer(string selected)
    {
        windowOpen=false;
        foreach(var card in cards)
        {
            if(!card.Motion.IsShowing)continue;
            bool acquired=card.Id==selected;
            card.Diamond.Selected=acquired;
            card.Motion.To(card.Motion.Rect.anchoredPosition+Vector2.up*(acquired?12f:22f),
                acquired?1.16f:.9f,0f,acquired?.28f:.19f,acquired?.05f:0f);
        }
        if(detailMotion.IsShowing)detailMotion.To(settings.layout.panelPosition+Vector2.down*16f,.98f,0f,.17f);
        if(emptyMotion.IsShowing)emptyMotion.To(settings.layout.emptyMessagePosition+Vector2.up*8f,1f,0f,.16f);
    }

    private void ShowAcquired()
    {
        announcedRound=state.OfferRound;
        toastUntil=Time.unscaledTime+.2f+settings.layout.toastDuration;
        var acquired=PerkCatalog.Current.Find(state.Selected);
        toast.text=settings.labels.acquiredPrefix+(acquired!=null?settings.NameFor(acquired):state.Selected);
        gameObject.SetActive(true);
        toastMotion.Place(settings.layout.toastPosition+Vector2.down*12f,.96f,0f);
        toastMotion.To(settings.layout.toastPosition,1f,1f,.21f,.2f);
    }

    private void Render()
    {
        if(state==null)return;
        int count=state.Choices.Length;
        if(count==0)
        {
            if(!emptyMotion.IsShowing)emptyMotion.Place(settings.layout.emptyMessagePosition+Vector2.up*10f,1f,0f);
            emptyMotion.To(settings.layout.emptyMessagePosition,1f,1f,.2f);
        }
        else if(emptyMotion.IsShowing)emptyMotion.To(settings.layout.emptyMessagePosition,1f,0f,.15f);

        foreach(var card in cards)
        {
            if(card.Id.Length==0 || Array.IndexOf(state.Choices,card.Id)>=0)continue;
            if(card.Motion.IsShowing && state.IsBlocked(card.Id))
                card.Motion.To(card.Motion.Rect.anchoredPosition+Vector2.down*18f,.75f,0f,.22f);
            else if(card.Motion.IsShowing)card.Motion.Hide();
        }
        for(int i=0;i<count && i<cards.Length;i++)
        {
            string id=state.Choices[i];
            var card=Array.Find(cards,c=>c.Id==id);
            bool entering=card==null;
            Vector2 position=Position(i,count);
            if(entering)
            {
                card=Array.Find(cards,c=>!c.Motion.Rect.gameObject.activeSelf)
                    ?? Array.Find(cards,c=>!c.Motion.IsShowing);
                card.Id=id;
                card.Feedback.Reset();
                card.Motion.Place(position+new Vector2(-position.x*.14f,26f),.86f,0f);
            }
            card.Motion.To(position,1f,1f,.25f,entering?i*.042f:0f);
            card.Diamond.Configure(settings.ColorFor(id),settings.diamonds.border,settings.diamonds.selectedBorder,settings.diamonds.borderWidth);
            card.Feedback.Previewed=card.Diamond.Selected=id==previewId;
            SetIcon(card.Icon,settings.ImageFor(id),settings.layout.iconSize);
            card.Icon.color=settings.diamonds.iconTint*settings.TintFor(id);
            card.Number.text=(i+1).ToString();card.Button.interactable=!pending;
        }
        var perk=PerkCatalog.Current.Find(previewId);
        if(perk==null)
        {
            displayedPerk="";
            if(detailMotion.IsShowing)detailMotion.To(settings.layout.panelPosition+Vector2.down*12f,.98f,0f,.17f);
            return;
        }
        if(displayedPerk!=previewId)
        {
            detailMotion.Place(settings.layout.panelPosition+Vector2.down*12f,.98f,detailMotion.IsShowing?.55f:0f);
            displayedPerk=previewId;
        }
        detailMotion.To(settings.layout.panelPosition,1f,1f,.2f);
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
        if(!windowOpen || pending || state==null || state.Selected.Length>0 || index<0 || index>=state.Choices.Length)return;
        previewId=state.Choices[index];Render();EventSystem.current?.SetSelectedGameObject(null);
    }
    private void SelectPreview(){if(!CanAct)return;PlayerBindings.SuppressUntilReleaseFrame();pending=true;Render();choose?.Invoke(previewId);}
    private void BlockPreview(){if(!CanAct || state.BlockUsed)return;PlayerBindings.SuppressUntilReleaseFrame();pending=true;Render();block?.Invoke(previewId);}
    private void Update()
    {
        if(appearanceRevision!=settings.Revision)RefreshAppearance();
        float now=Time.unscaledTime;
        if(toastUntil>0f && now>=toastUntil)
        {
            toastUntil=0f;
            toastMotion.To(settings.layout.toastPosition+Vector2.up*10f,1f,0f,.22f);
        }
        bool visible=detailMotion.Tick(now) | emptyMotion.Tick(now) | toastMotion.Tick(now);
        foreach(var card in cards)
        {
            visible|=card.Motion.Tick(now);
            card.Feedback.Tick();
            if(!card.Motion.Rect.gameObject.activeSelf)card.Id="";
        }
        selectFeedback.Tick();blockFeedback.Tick();
        if(!windowOpen && !visible){gameObject.SetActive(false);return;}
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
            testingAllUpgrades=false;
            if(windowOpen)CloseOffer("");
            previewId="";state=null;toastUntil=0f;
            if(testPageLabel!=null){testPageLabel.gameObject.SetActive(false);previousTestPage.gameObject.SetActive(false);nextTestPage.gameObject.SetActive(false);}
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
        windowOpen=false;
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
        detailMotion.Rect.sizeDelta=layout.panelSize;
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
        empty.text=settings.labels.empty;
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
        foreach(var card in cards)
        {
            card.Motion.Rect.sizeDelta=Vector2.one*layout.diamondSize;
            card.Button.colors=settings.diamonds.interactionColors;
            card.Number.rectTransform.anchoredPosition=new Vector2(0f,-layout.numberOffset);
            StyleText(card.Number,settings.text.numberSize,settings.text.numbers);
        }
        if(state!=null && windowOpen)Render();
        if(state!=null && toast.gameObject.activeSelf && state.Selected.Length>0)
        {
            var selected=PerkCatalog.Current.Find(state.Selected);
            if(selected!=null)toast.text=settings.labels.acquiredPrefix+settings.NameFor(selected);
            if(toastMotion.IsShowing)toastMotion.To(layout.toastPosition,1f,1f,.2f);
        }
    }
    private static void SetRect(RectTransform rect,Vector2 position,Vector2 size)
    {rect.anchoredPosition=position;rect.sizeDelta=size;}
    private static void StyleText(Text label,int size,Color color)
    {label.fontSize=Mathf.Max(8,size);label.color=color;}

    private sealed class PerkCard
    {
        public readonly PanelMotion Motion;
        public readonly ButtonMotion Feedback;
        public readonly Button Button;
        public readonly PerkDiamondGraphic Diamond;
        public readonly RawImage Icon;
        public readonly Text Number;
        public string Id="";

        public PerkCard(PanelMotion motion,Button button,PerkDiamondGraphic diamond,RawImage icon,Text number)
        {
            Motion=motion;Button=button;Diamond=diamond;Icon=icon;Number=number;
            Feedback=new ButtonMotion(button);
        }
    }

    private sealed class PanelMotion
    {
        public readonly RectTransform Rect;
        public bool IsShowing=>targetAlpha>0f;
        private readonly CanvasGroup group;
        private Vector2 fromPosition,targetPosition;
        private float fromScale,targetScale,fromAlpha,targetAlpha;
        private float start,duration;

        public PanelMotion(RectTransform rect)
        {
            Rect=rect;
            group=rect.gameObject.AddComponent<CanvasGroup>();
        }

        public void Place(Vector2 position,float scale,float alpha)
        {
            duration=0f;
            targetAlpha=-1f;
            Apply(position,scale,alpha);
        }

        public void To(Vector2 position,float scale,float alpha,float seconds,float delay=0f)
        {
            if(position==targetPosition && scale==targetScale && alpha==targetAlpha)return;
            fromPosition=Rect.anchoredPosition;
            fromScale=Rect.localScale.x;
            fromAlpha=group.alpha;
            targetPosition=position;targetScale=scale;targetAlpha=alpha;
            start=Time.unscaledTime+delay;
            duration=seconds;
            group.blocksRaycasts=IsShowing && group.alpha>=.65f;
            Rect.gameObject.SetActive(true);
        }

        public bool Tick(float now)
        {
            if(duration>0f)
            {
                float t=Mathf.Clamp01((now-start)/duration);
                float eased=IsShowing?1f-Mathf.Pow(1f-t,3f):t*t;
                Apply(Vector2.Lerp(fromPosition,targetPosition,eased),Mathf.Lerp(fromScale,targetScale,eased),
                    Mathf.Lerp(fromAlpha,targetAlpha,eased));
                if(t>=1f)
                {
                    duration=0f;
                    if(!IsShowing)Hide();
                }
            }
            return Rect.gameObject.activeSelf;
        }

        public void Hide()
        {
            duration=0f;targetAlpha=0f;
            group.alpha=0f;group.blocksRaycasts=false;
            Rect.gameObject.SetActive(false);
        }

        private void Apply(Vector2 position,float scale,float alpha)
        {
            Rect.anchoredPosition=position;
            Rect.localScale=new Vector3(scale,scale,1f);
            group.alpha=alpha;
            group.blocksRaycasts=IsShowing && alpha>=.65f;
        }
    }

    private sealed class ButtonMotion
    {
        private readonly Button button;
        private bool hovered,pressed;
        public bool Previewed;

        public ButtonMotion(Button button)
        {
            this.button=button;
            var trigger=button.gameObject.AddComponent<EventTrigger>();
            Add(EventTriggerType.PointerEnter,_=>hovered=true);
            Add(EventTriggerType.PointerExit,_=>hovered=pressed=false);
            Add(EventTriggerType.PointerDown,data=>
            {
                if(data is PointerEventData pointer && pointer.button==PointerEventData.InputButton.Left && button.IsInteractable())
                    pressed=true;
            });
            Add(EventTriggerType.PointerUp,_=>pressed=false);

            void Add(EventTriggerType type,UnityEngine.Events.UnityAction<BaseEventData> handler)
            {
                var entry=new EventTrigger.Entry{eventID=type};
                entry.callback.AddListener(handler);
                trigger.triggers.Add(entry);
            }
        }

        public void Reset()
        {
            hovered=pressed=Previewed=false;
            button.transform.localScale=Vector3.one;
        }

        public void Tick()
        {
            if(!button.gameObject.activeInHierarchy){Reset();return;}
            float target=Previewed?1.045f:1f;
            if(button.IsInteractable() && hovered)target=pressed?1f:1.08f;
            float scale=Mathf.MoveTowards(button.transform.localScale.x,target,1.1f*Time.unscaledDeltaTime);
            button.transform.localScale=new Vector3(scale,scale,1f);
        }
    }
}
