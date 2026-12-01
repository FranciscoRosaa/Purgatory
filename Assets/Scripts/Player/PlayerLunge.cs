using UnityEngine;

public sealed partial class PlayerMeleeCombo
{
    private static readonly int LungeState = Animator.StringToHash("Base Layer.Player_Lunge");
    [Header("Lunge - middle mouse")]
    [SerializeField, Min(.1f)] private float lungeDistance = 6f;
    [SerializeField, Min(.1f)] private float lungeDuration = .45f;
    [SerializeField, Min(0f)] private float lungeCooldown = 3.5f;
    [SerializeField, Min(.1f)] private float lungeWidth = 1.5f;
    [SerializeField, Min(0)] private int lungeDamage = 18;
    private bool lunging, lungeHit;
    private float lungeStartedAt, nextLungeAt;
    internal uint LungeSequence { get; private set; }
    internal Vector3 LungeDirection { get; private set; } = Vector3.forward;
    internal float LungeDurationFor(RunPerkState s)=>Mathf.Max(.03f,lungeDuration*RunUpgradeController.LungeTimeMultiplier(s));
    internal float LungeCooldownFor(RunPerkState s)=>Mathf.Max(LungeDurationFor(s),lungeCooldown*RunUpgradeController.LungeCooldownMultiplier(s));
    internal float LungeDuration => Mathf.Max(.03f, lungeDuration*RunUpgradeController.LungeTimeMultiplier(RunUpgradeController.LocalState));
    internal bool EvadeActive=>lunging && RunUpgradeController.LocalState!=null && RunUpgradeController.LocalState.Has("evade");
    internal Vector3 LungeOrigin {get;private set;}
    internal float LungeAge=>Time.time-lungeStartedAt;
    internal float LungeCooldown => Mathf.Max(LungeDuration, lungeCooldown*RunUpgradeController.LungeCooldownMultiplier(RunUpgradeController.LocalState));
    internal float LungeProgress => LungeSequence == 0 ? 1f : Mathf.Clamp01((Time.time-lungeStartedAt)/LungeDuration);

    private bool TryBeginLunge(float now)
    {
        if (lunging || areaAttacking || movement.IsDodging || now < nextLungeAt ||
            (strike >= 0 && !recovering && !damageApplied) || !animator.HasState(0,LungeState)) return false;
        EndStrike();
        presentation?.Clear();
        LungeDirection = Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up).normalized;
        if (LungeDirection.sqrMagnitude < .01f) LungeDirection = Vector3.forward;
        LungeOrigin=transform.position;
        lunging = true;
        lungeHit = false;
        lungeStartedAt = now;
        nextLungeAt = now + LungeCooldown;
        nextAllowedAttack = Mathf.Max(nextAllowedAttack,now+LungeDuration);
        LungeSequence++;
        movement.SlowForAttack(0f,LungeDuration);
        movement.FlashAreaAttack();
        PlayLungeAnimation(animator);
        CombatAudio.PlayerLunge(transform.position);
        return true;
    }

    private void AdvanceLunge()
    {
        if ((hud != null && hud.Health <= 0) || movement.IsDashActive) { EndLunge(); return; }
        float elapsed = Mathf.Min(Time.deltaTime, Mathf.Max(0f,LungeDuration-(Time.time-lungeStartedAt-Time.deltaTime)));
        float distance = Mathf.Max(0f,lungeDistance+RunUpgradeController.LungeDistanceBonus(RunUpgradeController.LocalState)) * elapsed/LungeDuration;
        int steps = Mathf.Max(1,Mathf.CeilToInt(distance/.15f));
        bool authoritative = session == null || !session.InMatch || session.IsHost;
        for(int i=0;i<steps;i++)
        {
            Vector3 before = transform.position;
            bool moved = movement.MoveAttackStep(LungeDirection*(distance/steps));
            if(authoritative && !lungeHit) lungeHit = TryApplyLungeSegment(before,transform.position,LungeDirection);
            if(!moved) { EndLunge(); return; }
        }
        if(LungeProgress >= 1f) EndLunge();
    }

    internal bool TryApplyLungeSegment(Vector3 from, Vector3 to, Vector3 forward, RunPerkState perks = null)
    {
        CombatEnemy target = null;
        float best = float.PositiveInfinity;
        Vector3 segment = Vector3.ProjectOnPlane(to-from,Vector3.up);
        foreach(var enemy in Object.FindObjectsByType<CombatEnemy>())
        {
            Vector3 delta=Vector3.ProjectOnPlane(enemy.transform.position-from,Vector3.up);
            float along=segment.sqrMagnitude>.00001f?Mathf.Clamp01(Vector3.Dot(delta,segment)/segment.sqrMagnitude):0f;
            Vector3 closest=from+segment*along;
            if(!IsInAttackArea(enemy,closest,Mathf.Max(.1f,lungeWidth)*.5f,maxTargetHeightDifference) ||
                Vector3.Dot(delta,forward)<-.3f)continue;
            if(delta.sqrMagnitude<best){best=delta.sqrMagnitude;target=enemy;}
        }
        if(target==null)return false;
        var source=perks??RunUpgradeController.LocalState;
        if(source!=null){source.Runtime.Position=from;source.Runtime.Forward=forward;}
        if(!UpgradeCombat.Hit(target,source,UpgradeAttackKind.Lunge,Mathf.Max(0,lungeDamage)))return false;
        CombatAudio.LungeHit(target.transform.position);
        return true;
    }

    internal void PlayLungeAnimation(Animator target,float progress=0f)
    {
        if(target==null || !target.HasState(0,LungeState))return;
        float length=LungeDuration;
        foreach(var clip in target.runtimeAnimatorController.animationClips)
            if(clip.name=="Player_Lunge"){length=clip.length;break;}
        target.SetFloat("LungeAnimationSpeed",length/LungeDuration);
        target.CrossFadeInFixedTime(LungeState,.035f,0,Mathf.Clamp01(progress)*length);
    }

    private void EndLunge()
    {
        if(!lunging)return;
        lunging=false;
        movement?.ClearAttackSlow();
        if(animator!=null && animator.isActiveAndEnabled)
            animator.CrossFadeInFixedTime(animator.GetBool("IsMoving")?"Base Layer.Sprint":"Base Layer.Idle",.08f,0,0f);
    }
}
