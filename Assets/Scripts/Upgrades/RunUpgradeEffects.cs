using System.Collections.Generic;
using UnityEngine;

// Transient, run-only data; never saved as player settings or shared between players.
internal sealed class UpgradeRuntime
{
    internal Vector3 Position, Forward=Vector3.forward;
    internal int Health=100, MaxHealth=100, AppliedHealthBonus, LastHealedWave, Hits, MeleeAttacks, Momentum, WarCryBonus;
    internal int LastMeleeDamage=10;
    internal float ShieldUntil, ParryUntil, SpecialReadyAt, WarCryUntil, ExhaustFrom, ExhaustUntil;
    internal float LastDodgeToken=float.NegativeInfinity;
    internal uint LungeResetVersion,DashResetVersion;
    internal bool EmpoweredLunge, ResetLunge, ResetDash, ExhaustPending;
    internal float LastDamageAt=float.NegativeInfinity;
    internal RunPerkState WarCryOwner;
    internal bool Stunned=>Time.time>=ExhaustFrom && Time.time<ExhaustUntil;
}

public sealed partial class RunUpgradeController
{
    [SerializeField] private UpgradeBuffSettings buffs=new UpgradeBuffSettings();
    internal static UpgradeBuffSettings Buffs=>Local!=null?Local.buffs:defaults;
    private static readonly UpgradeBuffSettings defaults=new UpgradeBuffSettings();
    internal static bool Stunned=>LocalState!=null && LocalState.Runtime.Stunned;
    private Transform player;
    private WasdBlockMovement playerMovement;
    private PlayerMeleeCombo playerMelee;
    private UpgradePlayerVfx upgradeVfx;

    internal static int HealthBonus(RunPerkState s)=>s==null?0:
        (s.Has("vitality")?Buffs.vitalityHealth:0)+(s.Has("healthpack")?Buffs.healthPackHealth:0)+
        (s.Has("juggernaut")?Buffs.juggernautHealth:0)+(s.Has("sacrifice")?Buffs.sacrificeHealth:0);
    internal static int GeneralDamage(RunPerkState s)
    {
        if(s==null)return 0;
        return (s.Has("power")?Buffs.powerDamage:0)+
            (s.Has("adrenaline") && s.Runtime.Health<s.Runtime.MaxHealth*Buffs.adrenalineHealthThreshold?Buffs.adrenalineDamage:0)+
            (Time.time<s.Runtime.WarCryUntil && (s.Runtime.WarCryOwner==null || s.Runtime.WarCryOwner.Has("warcry"))?s.Runtime.WarCryBonus:0)+
            (s.Has("momentum")?s.Runtime.Momentum*Buffs.momentumDamagePerStack:0);
    }
    internal static float AttackSpeed(RunPerkState s)=>s!=null && s.Has("haste")?Mathf.Max(1f,Buffs.hasteAttackSpeed):1f;
    internal static float SlamRadius(RunPerkState s)=>s==null?0:
        (s.Has("shatter")?Buffs.shatterRadius:0)+(s.Has("blackhole")?Buffs.blackholeRadius:0)+(s.Has("cataclysm")?Buffs.cataclysmRadius:0);
    internal static float SlamDurationMultiplier(RunPerkState s)=>(s!=null && s.Has("cataclysm")?Mathf.Max(1f,Buffs.cataclysmWindupMultiplier):1f)/AttackSpeed(s);
    internal static float SlamCooldownMultiplier(RunPerkState s)=>(s!=null && s.Has("cataclysm")?Mathf.Max(1f,Buffs.cataclysmCooldownMultiplier):1f)/AttackSpeed(s);
    internal static float LungeDistanceBonus(RunPerkState s)=>s==null?0:(s.Has("maestro")?Buffs.maestroDistance:0)+(s.Has("reaper")?Buffs.reaperDistance:0);
    internal static float LungeTimeMultiplier(RunPerkState s)=>(s!=null && s.Has("phantomstep")?Mathf.Clamp(Buffs.phantomDurationMultiplier,.05f,1f):1f)/AttackSpeed(s);
    internal static float LungeCooldownMultiplier(RunPerkState s)=>s==null?1f:
        (s.Has("maestro")?Buffs.maestroCooldownMultiplier:1f)*(s.Has("phantomstep")?Buffs.phantomCooldownMultiplier:1f)/AttackSpeed(s);
    internal static float DashTimeMultiplier(RunPerkState s)=>s!=null && s.Has("shadowstep")?Mathf.Clamp(Buffs.shadowstepDurationMultiplier,.05f,1f):1f;
    internal static float DashDistanceMultiplier(RunPerkState s)=>s!=null && s.Has("fleetfoot")?Mathf.Max(1f,Buffs.fleetfootDistanceMultiplier):1f;
    internal static float DashCooldownMultiplier(RunPerkState s)=>s==null?1f:
        (s.Has("fleetfoot")?Buffs.fleetfootCooldownMultiplier:1f)*(s.Has("shadowstep")?Buffs.shadowstepCooldownMultiplier:1f);

    private void TickBuffs(bool replica)
    {
        if(player==null)
        {
            playerMovement=FindAnyObjectByType<WasdBlockMovement>();
            if(playerMovement!=null){player=playerMovement.transform;playerMelee=player.GetComponent<PlayerMeleeCombo>();upgradeVfx=new UpgradePlayerVfx(player);}
        }
        if(player!=null)
        {
            State.Runtime.Position=player.position;
            var visual=player.Find("Player_Character");State.Runtime.Forward=visual!=null?visual.forward:player.forward;
        }
        if(hud!=null)
        {
            int desired=HealthBonus(State),delta=desired-State.Runtime.AppliedHealthBonus;
            if(delta!=0){hud.ChangeMaxHealth(delta,!replica);State.Runtime.AppliedHealthBonus=desired;}
            State.Runtime.Health=hud.Health;State.Runtime.MaxHealth=hud.MaxHealth;
            if(!replica && waves.UpgradeRemaining>0f && waves.UpgradeRound>State.Runtime.LastHealedWave)
            {
                State.Runtime.LastHealedWave=waves.UpgradeRound;
                if(State.Has("survivor") && hud.Health>0)hud.SetHealth(hud.Health+buffs.survivorHeal);
            }
        }
        if(State.Runtime.WarCryOwner!=null && !State.Runtime.WarCryOwner.Has("warcry")){State.Runtime.WarCryUntil=0f;State.Runtime.ExhaustPending=false;}
        if(!replica && State.Runtime.WarCryUntil<=Time.time && State.Runtime.ExhaustPending)
        {
            State.Runtime.ExhaustPending=false;
            State.Runtime.ExhaustFrom=Time.time;State.Runtime.ExhaustUntil=Time.time+buffs.warCryExhaustion;
        }
        if(!TestPreviewEnabled && !Stunned && hud!=null && hud.Health>0 &&
            playerMovement!=null && !playerMovement.ControlsLocked && PlayerBindings.Pressed(PlayerAction.Special))
        {
            if(replica)session.RequestSpecial();
            else ActivateSpecial(State);
        }
        upgradeVfx?.Update(State);
    }
    internal static bool ActivateSpecial(RunPerkState s)
    {
        if(s==null || s.Runtime.Health<=0 || s.Runtime.Stunned || Time.time<s.Runtime.SpecialReadyAt)return false;
        var r=s.Runtime;var b=Buffs;
        switch(s.ActiveSpecial)
        {
            case "parry":
                r.ParryUntil=Time.time+b.parryWindow;r.SpecialReadyAt=Time.time+b.parryCooldown;
                UpgradeFx.Ring(r.Position,1.5f,Color.cyan);
                CombatAudio.MagicCharge(r.Position);
                break;
            case "warcry":
                r.SpecialReadyAt=Time.time+b.warCryCooldown;
                var allies=new List<RunPerkState>();
                if(Local!=null && Local.session!=null)Local.session.UpgradeAlliesInRange(s,b.warCryRadius,allies);
                int bonus=Mathf.Max(0,b.warCryDamage-allies.Count*b.warCryAllyPenalty);
                ApplyWarCry(s,bonus,s);foreach(var ally in allies)ApplyWarCry(ally,bonus,s);
                UpgradeFx.Ring(r.Position,b.warCryRadius,new Color(1f,.55f,.1f));
                CombatAudio.AreaAttack(r.Position);
                break;
            case "eclipse":
                r.SpecialReadyAt=Time.time+b.eclipseCooldown;EmpowerLunge(s);UpgradeFx.Ring(r.Position,2f,Color.red);
                CombatAudio.MagicCast(r.Position);
                break;
            case "cleave":
                r.SpecialReadyAt=Time.time+b.cleaveCooldown;
                CombatAudio.PlayerLunge(r.Position);
                UpgradeCombat.Slash(s,r.Position,r.Forward,b.cleaveDistance,b.cleaveWidth,r.LastMeleeDamage+b.cleaveDamage,UpgradeAttackKind.Special);break;
            default:return false;
        }
        return true;
    }
    private static void ApplyWarCry(RunPerkState s,int bonus,RunPerkState owner)
    {s.Runtime.WarCryOwner=owner;s.Runtime.WarCryBonus=bonus;s.Runtime.WarCryUntil=Time.time+Buffs.warCryDuration;s.Runtime.ExhaustPending=true;}
    internal static void EmpowerLunge(RunPerkState s){s.Runtime.EmpoweredLunge=true;s.Runtime.ResetLunge=true;s.Runtime.LungeResetVersion++;}
    internal static void NotifyDodge(RunPerkState s,float token,float age,float duration)
    {
        if(s==null || Mathf.Abs(token-s.Runtime.LastDodgeToken)<.001f)return;
        s.Runtime.LastDodgeToken=token;
        if(s.Has("untouchable")){s.Runtime.ResetDash=true;s.Runtime.DashResetVersion++;}
        if(s.Has("momentum"))s.Runtime.Momentum=Mathf.Min(Buffs.momentumMaxStacks,s.Runtime.Momentum+1);
        if(s.Has("perfectdodge") && age<=duration*.5f && Time.time>=s.Runtime.ShieldUntil)
        {s.Runtime.ShieldUntil=Time.time+Buffs.perfectDodgeShieldDuration;UpgradeFx.Ring(s.Runtime.Position,1.6f,Color.cyan);}
    }
    internal static bool TryDefend(RunPerkState s,CombatEnemy attacker)
    {
        if(s==null)return false;
        if(Time.time<s.Runtime.ShieldUntil)return true;
        if(s.Has("parry") && Time.time<s.Runtime.ParryUntil)
        {
            s.Runtime.ParryUntil=0f;s.Runtime.SpecialReadyAt=Time.time;
            if(attacker!=null)UpgradeCombat.RawHit(attacker,s.Runtime.LastMeleeDamage+GeneralDamage(s));
            CombatAudio.ParryImpact(s.Runtime.Position);
            UpgradeFx.Ring(s.Runtime.Position,2f,Color.cyan);return true;
        }
        return false;
    }
    internal static void TookDamage(RunPerkState s,int damage,CombatEnemy attacker)
    {
        if(s==null || damage<=0)return;
        s.Runtime.Momentum=0;s.Runtime.LastDamageAt=Time.time;
        if(!s.Has("thorns"))return;
        var center=attacker!=null?attacker.transform.position:s.Runtime.Position;
        foreach(var enemy in Object.FindObjectsByType<CombatEnemy>())
            if(enemy==attacker || PlayerMeleeCombo.IsInAttackArea(enemy,center,Buffs.thornsRadius,4f))
                UpgradeCombat.RawHit(enemy,Mathf.RoundToInt(damage*Buffs.thornsMultiplier));
        UpgradeFx.Ring(center,Buffs.thornsRadius,new Color(1f,.75f,.3f));
    }
}
