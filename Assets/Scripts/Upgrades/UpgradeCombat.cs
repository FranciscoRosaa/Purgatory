using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

internal enum UpgradeAttackKind { Melee, Slam, Lunge, Special, Secondary }

internal static class UpgradeCombat
{
    internal static RunPerkState Source { get; private set; }
    internal static UpgradeAttackKind Kind { get; private set; }
    private static bool forceCritical,raw;
    private static int resolvedDamage;
    private static bool resolvedCritical;
    internal static IDisposable Begin(RunPerkState source,UpgradeAttackKind kind)=>new Scope(source,kind,false,false);
    private sealed class Scope:IDisposable
    {
        private readonly RunPerkState previous;private readonly UpgradeAttackKind previousKind;
        private readonly bool previousForced,previousRaw,previousCrit;private readonly int previousDamage;
        internal Scope(RunPerkState s,UpgradeAttackKind k,bool forced,bool unmodified)
        {
            previous=Source;previousKind=Kind;previousForced=forceCritical;previousRaw=raw;previousDamage=resolvedDamage;previousCrit=resolvedCritical;
            Source=s;Kind=k;forceCritical=forced;raw=unmodified;resolvedDamage=0;resolvedCritical=false;
        }
        public void Dispose(){Source=previous;Kind=previousKind;forceCritical=previousForced;raw=previousRaw;resolvedDamage=previousDamage;resolvedCritical=previousCrit;}
    }
    internal static int Roll(CombatEnemy target,int baseDamage,int health,out byte hit)
    {
        var s=Source;var b=RunUpgradeController.Buffs;int critical=0;int amount;
        if(raw)amount=Mathf.Max(0,baseDamage);
        else if(s==null)
        {
            float roll=UnityEngine.Random.value;critical=roll<.05f?2:roll<.15f?1:0;
            amount=Mathf.RoundToInt(baseDamage*(critical==2?1.44f:critical==1?1.16f:1f));
        }
        else
        {
            int bonus=RunUpgradeController.GeneralDamage(s);
            if(Kind==UpgradeAttackKind.Slam)bonus+=(s.Has("force")?b.forceDamage:0)+(s.Has("shatter")?b.shatterDamage:0)+
                (s.Has("bruteforce")?b.bruteForceDamage:0)+(s.Has("blackhole")?b.blackholeDamage:0)+(s.Has("cataclysm")?b.cataclysmDamage:0);
            if(Kind==UpgradeAttackKind.Lunge)bonus+=(s.Has("range")?b.rangeDamage:0)+(s.Has("maestro")?b.maestroDamage:0)+
                (s.Has("reaper")?b.reaperDamage:0)+(s.Has("phantomstep")?b.phantomStepDamage:0)+(s.Runtime.EmpoweredLunge?b.reaperEmpoweredDamage:0);
            if(s.Has("riposte") && target.UpgradeAttackWarning){bonus+=b.riposteDamage;UpgradeFx.Burst(target.transform.position,Color.yellow);}
            Vector3 toward=Vector3.ProjectOnPlane(s.Runtime.Position-target.transform.position,Vector3.up).normalized;
            if(s.Has("assassin") && Vector3.Dot(target.UpgradeFacing,toward)<-.25f){bonus+=b.assassinDamage;UpgradeFx.Slash(target.transform.position,s.Runtime.Forward,2f,.25f,Color.white);}
            if(s.Has("giantslayer"))bonus+=Mathf.Clamp((target.HealthLimit-b.giantslayerHealthBaseline)/Mathf.Max(1,b.giantslayerHealthStep),0,b.giantslayerDamageCap);
            s.Runtime.Hits++;
            bool guaranteed=forceCritical || s.Has("rhythm") && s.Runtime.Hits%Mathf.Max(1,b.rhythmHits)==0;
            float chance=s.Has("precision")?b.precisionChance+(s.Has("deadeye")?b.deadeyeChance:0):.15f;
            float critBonus=s.Has("precision")?b.precisionBonus+(s.Has("deadeye")?b.deadeyeBonus:0):.16f;
            float critRoll=UnityEngine.Random.value;
            if(guaranteed || critRoll<Mathf.Clamp01(chance))critical=1;
            if(!s.Has("precision") && !guaranteed && critRoll<.05f){critical=2;critBonus=.44f;}
            amount=Mathf.Max(0,Mathf.RoundToInt((baseDamage+bonus)*(critical>0?1f+critBonus:1f)));
            if(critical>0 && s.Has("bane") && health<target.HealthLimit*b.baneExecuteThreshold)
                amount=target is GiantKing?amount+b.baneBossDamage:health;
        }
        amount=Mathf.Clamp(amount,0,health);resolvedDamage=amount;resolvedCritical=critical>0;
        hit=(byte)(Mathf.Min(amount,63)|(critical<<6));return amount;
    }
    internal static bool Strike(CombatEnemy target,RunPerkState s,UpgradeAttackKind kind,Action apply,bool forced=false)
    {
        if(!PlayerMeleeCombo.IsInAttackArea(target,target!=null?target.transform.position:Vector3.zero,.1f,4f))return false;
        using(new Scope(s,kind,forced,false))
        {
            int before=target.Health;apply();int dealt=before-target.Health;
            if(dealt<=0)return false;
            bool crit=resolvedCritical;
            if(s!=null && kind!=UpgradeAttackKind.Secondary)
            {
                if(kind==UpgradeAttackKind.Lunge)
                {
                    s.Runtime.EmpoweredLunge=false;
                    if(target.Health<=0 && s.Has("reaper"))RunUpgradeController.EmpowerLunge(s);
                }
                if(crit && s.Has("overload"))
                {
                    foreach(var other in Object.FindObjectsByType<CombatEnemy>())
                        if(PlayerMeleeCombo.IsInAttackArea(other,target.transform.position,RunUpgradeController.Buffs.overloadRadius,4f))RawHit(other,RunUpgradeController.Buffs.overloadDamage);
                    UpgradeFx.Ring(target.transform.position,RunUpgradeController.Buffs.overloadRadius,Color.cyan);
                }
                if(kind==UpgradeAttackKind.Melee && (s.Has("chain") || s.Has("cascade")))
                    Chain(s,target,dealt,s.Has("cascade")?2:1,RunUpgradeController.Buffs.chainDamageMultiplier,null);
                if(kind==UpgradeAttackKind.Melee && s.Has("force"))EnemyUpgradeImpulse.Apply(target,s.Runtime.Position,RunUpgradeController.Knockback(s),s);
            }
            return true;
        }
    }
    internal static bool Hit(CombatEnemy target,RunPerkState s,UpgradeAttackKind kind,int amount,bool forced=false)
        =>Strike(target,s,kind,()=>target.ApplyAreaStrike(Mathf.Max(1,amount)),forced);
    internal static void RawHit(CombatEnemy target,int amount)
    {
        if(target==null || amount<=0 || !PlayerMeleeCombo.IsInAttackArea(target,target.transform.position,.1f,4f))return;
        using(new Scope(null,UpgradeAttackKind.Secondary,false,true))target.ApplyAreaStrike(amount);
    }
    private static void Chain(RunPerkState s,CombatEnemy primary,int damage,int count,float multiplier,HashSet<CombatEnemy> excluded)
    {
        var used=excluded??new HashSet<CombatEnemy>();used.Add(primary);
        var candidates=new List<CombatEnemy>();
        foreach(var e in Object.FindObjectsByType<CombatEnemy>())
            if(!used.Contains(e) && PlayerMeleeCombo.IsInAttackArea(e,primary.transform.position,RunUpgradeController.Buffs.chainRadius,4f))candidates.Add(e);
        candidates.Sort((a,b)=>(a.transform.position-primary.transform.position).sqrMagnitude.CompareTo((b.transform.position-primary.transform.position).sqrMagnitude));
        for(int i=0;i<Mathf.Min(count,candidates.Count);i++)
        {var e=candidates[i];used.Add(e);RawHit(e,Mathf.Max(1,Mathf.RoundToInt(damage*multiplier)));UpgradeFx.Link(primary.transform.position,e.transform.position,Color.white);}
    }
    internal static void CascadeArea(RunPerkState s,CombatEnemy[] struck,int damage,int[] damages=null)
    {
        if(s==null || !s.Has("cascade"))return;
        var excluded=new HashSet<CombatEnemy>(struck);
        for(int i=0;i<struck.Length;i++)if(struck[i]!=null)Chain(s,struck[i],damages!=null?damages[i]:damage,1,RunUpgradeController.Buffs.cascadeSecondaryMultiplier,excluded);
    }
    internal static bool Slash(RunPerkState s,Vector3 origin,Vector3 forward,float distance,float width,int damage,UpgradeAttackKind kind)
    {
        forward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        UpgradeFx.Slash(origin,forward,distance,width,Color.white);
        bool hit=false;var struck=new List<CombatEnemy>();var damages=new List<int>();
        foreach(var e in Object.FindObjectsByType<CombatEnemy>())
        {
            Vector3 d=Vector3.ProjectOnPlane(e.transform.position-origin,Vector3.up);float along=Vector3.Dot(d,forward);
            if(along<0f || along>distance || (d-forward*along).magnitude>width*.5f || !PlayerMeleeCombo.IsInAttackArea(e,origin,distance+width,4f))continue;
            int before=e.Health;
            if (Hit(e, s, kind, damage))
            {
                if (!hit)
                    CombatAudio.LungeHit(e.transform.position);
                hit = true;
                struck.Add(e);
                damages.Add(before - e.Health);
            }
        }
        if(struck.Count>1)CascadeArea(s,struck.ToArray(),damage,damages.ToArray());
        return hit;
    }
}
