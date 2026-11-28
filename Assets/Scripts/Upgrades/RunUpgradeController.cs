using UnityEngine;

[DefaultExecutionOrder(-150)]
public sealed class RunUpgradeController : MonoBehaviour
{
    public static RunUpgradeController Local { get; private set; }
    public RunPerkState State { get; } = new RunPerkState();
    [Header("Starter perk balancing")]
    [SerializeField, Min(0f)] private float agilitySpeedBonus = 1f;
    [SerializeField, Min(0f)] private float meleeRangeBonus = .75f;
    [SerializeField, Min(0f)] private float slamKnockback = .6f;
    [SerializeField, Min(0f)] private float forceKnockbackBonus = 1f;
    private WaveDirector waves;
    private GameplayHud hud;
    private CoopSession session;
    private UpgradeChoicePanel panel;
    private bool vitalityApplied;
    private string pendingChoice = "";
    private bool pendingBlock;
    private float nextChoiceSend;
    private uint shownRevision = uint.MaxValue;
    private bool wasVisible, wasPending;
    internal static RunPerkState LocalState => Local != null ? Local.State : null;
    internal static float SpeedBonus => Local != null && Local.State.Has("agility") ? Local.agilitySpeedBonus : 0f;
    internal static float RangeBonus(RunPerkState state) => state != null && state.Has("range") ? Local != null ? Local.meleeRangeBonus : .75f : 0f;
    internal static float Knockback(RunPerkState state) => (Local != null ? Local.slamKnockback : .6f) +
        (state != null && state.Has("force") ? Local != null ? Local.forceKnockbackBonus : 1f : 0f);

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
        if (waves == null || waves.UpgradeRemaining <= 0f || State.Selected.Length > 0) return;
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
    private void ApplyHealthUpgrade(bool replica)
    {
        if(State.Has("vitality") && !vitalityApplied && hud!=null)
        {
            vitalityApplied=true;hud.ApplyVitality(!replica);
        }
    }
    private void Block(string id)
    {
        if(waves==null || waves.UpgradeRemaining<=0f || State.Selected.Length>0 || State.BlockUsed || State.IsBlocked(id))return;
        if(session!=null && session.InMatch && !session.IsHost)
        {
            pendingBlock=true;pendingChoice=id;nextChoiceSend=0f;
        }
        else State.TryBlock(id);
    }
    private void OnDestroy()
    {
        if (Local == this) Local = null;
        if (panel != null) Destroy(panel.gameObject);
    }
}
