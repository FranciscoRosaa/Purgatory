using UnityEngine;

[DefaultExecutionOrder(-150)]
public sealed partial class RunUpgradeController : MonoBehaviour
{
    public static RunUpgradeController Local { get; private set; }
    public RunPerkState State { get; } = new RunPerkState();
    private bool testPreviewVisible, previewPausedSolo;
    private float timeScaleBeforePreview;
    private bool TestPreviewEnabled=>GameCheats.PreviewAllUpgrades;
    private WaveDirector waves;
    private GameplayHud hud;
    private CoopSession session;
    private UpgradeChoicePanel panel;
    private string pendingChoice = "";
    private bool pendingBlock;
    private float nextChoiceSend;
    private uint shownRevision = uint.MaxValue;
    private bool wasVisible, wasPending;
    private int heardUpgradeRound;
    internal static RunPerkState LocalState => Local != null ? Local.State : null;
    internal static float SpeedBonus => LocalState==null?0f:
        (LocalState.Has("agility")?Buffs.agilitySpeed:0f)+(LocalState.Has("momentum")?LocalState.Runtime.Momentum*Buffs.momentumSpeedPerStack:0f);
    internal static float RangeBonus(RunPerkState state)=>state!=null && state.Has("range")?Buffs.meleeRange:0f;
    internal static float Knockback(RunPerkState state)=>Buffs.baseKnockback+
        (state!=null && state.Has("force")?Buffs.forceKnockback:0f)+(state!=null && state.Has("bruteforce")?Buffs.bruteForceKnockback:0f);

    internal void Initialize(WaveDirector director, GameplayHud gameplayHud)
    {
        Local = this;
        waves = director;
        hud = gameplayHud;
        session = FindAnyObjectByType<CoopSession>();
        if (hud != null) panel = UpgradeChoicePanel.Create(hud.transform, Choose, Block);
    }
    private void Update()
    {
        if (waves == null) return;
        bool preview=TestPreviewEnabled;
        bool pauseSolo=preview && (session==null || !session.InMatch);
        if(pauseSolo && !previewPausedSolo)
        {
            timeScaleBeforePreview=Time.timeScale;Time.timeScale=0f;previewPausedSolo=true;
        }
        else if(!pauseSolo)RestorePreviewTimeScale();
        float remaining = waves.UpgradeRemaining;
        int round = remaining > 0f ? waves.Stage == WaveDirector.WaveStage.Complete ? waves.CurrentWave : waves.CurrentWave - 1 : 0;
        bool replica = session != null && session.InMatch && !session.IsHost;
        if (!replica)
        {
            if (round > 0) State.OpenOffer(round);
            if (remaining <= 0f) State.FinishOffer();
        }
        ApplyHealthUpgrade(replica);
        if (session != null && session.InMatch)
        {
            session.TickUpgradeChoices(round, remaining);
            session.TryAdvanceAfterUpgradeChoices();
        }
        else if(remaining>0f && ReadyForNextWave(State,round))
        {
            State.FinishOffer();waves.CompleteUpgradeIntermission();
        }
        remaining=waves.UpgradeRemaining;
        if (replica && pendingChoice.Length > 0)
        {
            if (State.Selected.Length > 0 || !State.OfferOpen || (pendingBlock && (State.IsBlocked(pendingChoice) || State.BlockUsed))) pendingChoice = "";
            else if (Time.unscaledTime >= nextChoiceSend)
            {
                session.RequestUpgrade(State.OfferRound, pendingChoice, pendingBlock);
                nextChoiceSend = Time.unscaledTime + .2f;
            }
        }
        if (hud != null && hud.Health <= 0 && !preview)
        {
            panel?.HideForDefeat();
            shownRevision = uint.MaxValue;
            wasVisible = false;
            return;
        }
        if(preview && panel!=null)
        {
            if(!testPreviewVisible)panel.SetAllUpgradesTestPreview(true);
            testPreviewVisible=true;
            return;
        }
        if(testPreviewVisible)
        {
            panel?.SetAllUpgradesTestPreview(false);testPreviewVisible=false;shownRevision=uint.MaxValue;
        }
        if (State.Selected.Length > 0 && State.OfferRound > heardUpgradeRound)
        {
            heardUpgradeRound = State.OfferRound;
            CombatAudio.UpgradeChosen();
        }
        bool visible = remaining > 0f && State.OfferRound > 0 && State.Selected.Length==0;
        bool pending = pendingChoice.Length > 0;
        if (panel != null && (shownRevision != State.Revision || visible != wasVisible || pending != wasPending))
        {
            panel.Present(State,remaining,pending);
            waves.RefreshUpgradePresentation();
            shownRevision = State.Revision; wasVisible = visible; wasPending = pending;
        }
    }
    private void Choose(string id)
    {
        if (TestPreviewEnabled || waves == null || waves.UpgradeRemaining <= 0f || State.Selected.Length > 0) return;
        if (session != null && session.InMatch && !session.IsHost)
        {
            pendingBlock = false;
            pendingChoice = id;
            nextChoiceSend = 0f;
        }
        else if(State.TryChoose(id))
        {
            State.FinishOffer();
            ApplyHealthUpgrade(false);
            panel?.Present(State,waves.UpgradeRemaining,false);
            waves.RefreshUpgradePresentation();
            if(session!=null && session.InMatch)session.TryAdvanceAfterUpgradeChoices();
            else waves.CompleteUpgradeIntermission();
        }
    }
    internal static bool ReadyForNextWave(RunPerkState state,int round)=>
        round>0 && state.OfferRound==round && (state.Selected.Length>0 || state.Choices.Length==0);
    private void ApplyHealthUpgrade(bool replica)=>TickBuffs(replica);
    private void Block(string id)
    {
        if(TestPreviewEnabled || waves==null || waves.UpgradeRemaining<=0f || State.Selected.Length>0 || State.BlockUsed || State.IsBlocked(id))return;
        if(session!=null && session.InMatch && !session.IsHost)
        {
            pendingBlock=true;pendingChoice=id;nextChoiceSend=0f;
        }
        else State.TryBlock(id);
    }
    private void RestorePreviewTimeScale()
    {
        if(!previewPausedSolo)return;
        if(Mathf.Approximately(Time.timeScale,0f))Time.timeScale=timeScaleBeforePreview;
        previewPausedSolo=false;
    }
    private void OnDisable()
    {
        RestorePreviewTimeScale();
        if(testPreviewVisible){panel?.SetAllUpgradesTestPreview(false);testPreviewVisible=false;shownRevision=uint.MaxValue;}
    }
    private void OnDestroy()
    {
        upgradeVfx?.Dispose();
        if (Local == this) Local = null;
        if (panel != null) Destroy(panel.gameObject);
    }
}
