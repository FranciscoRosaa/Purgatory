using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class WasdBlockMovement : MonoBehaviour
{
    internal const float PerfectDodgeWindow = 0.10f;

    [SerializeField, Min(0f)] private float speed = 5f;
    [SerializeField, Min(0.01f)] private float dashSpeed = 22f;
    [SerializeField, Min(0.01f)] private float dashDuration = 0.15f;
    [SerializeField, Min(0f)] private float dashCooldown = 0.55f;
    [SerializeField] private Collider[] walkableGround;
    [SerializeField] private BoxCollider movementBoundary;
    [SerializeField, Min(0.01f)] private float turnSharpness = 12f;
    [SerializeField] private Material dashWindMaterial;

    private static readonly int RollState = Animator.StringToHash("Base Layer.Roll");

    private Vector3 dashDirection;
    private Vector3 dashOrigin;
    private float dashStartedAt;
    private float dashTimeLeft;
    private float nextDashTime;
    private bool dashedThisFrame;
    private Vector3 knockbackDirection;
    private float knockbackTimeLeft;
    private const float KnockbackDuration = 0.26f;
    private const float KnockbackDistance = 1.65f;

    private Transform characterVisual;
    private Quaternion targetRotation;
    private Animator characterAnimator;
    private Vector3 previousPosition;
    private DashPresentation dashPresentation;
    private float attackSlowUntil;
    private float attackSpeedMultiplier = 1f;

    internal bool UsesDashGrounding { get; private set; }
    internal bool IsDashActive => dashTimeLeft > 0f || dashedThisFrame || UsesDashGrounding;
    internal bool IsDodging => IsDashActive || (GetComponent<PlayerMeleeCombo>()?.EvadeActive ?? false);
    internal float DodgeWindowDuration=>GetComponent<PlayerMeleeCombo>() is PlayerMeleeCombo melee && melee.EvadeActive?melee.LungeDuration:DashDuration;
    internal void ResetDashCooldown()=>nextDashTime=Time.time;

    internal Material WindMaterial => dashWindMaterial;
    internal Collider[] WalkableGround => walkableGround;
    internal BoxCollider MovementBoundary => movementBoundary;
    internal byte MeleeFlashSequence { get; private set; }
    internal bool ControlsLocked => transitioning || defeated;
    private bool transitioning, defeated;

    internal void SetTransitioning(bool value)
    {
        if (transitioning == value) return;
        transitioning = value;
        if (value) ResetActions();
    }

    internal void SetDefeated(bool value)
    {
        if (defeated == value) return;
        defeated = value;
        if (value) ResetActions();
    }

    private void ResetActions()
    {
        WarpTo(transform.position);
        ClearAttackSlow();
        GetComponent<PlayerMeleeCombo>()?.CancelCombat();
    }
    internal float BaseDashReach=>dashSpeed*dashDuration;
    internal float BaseDashDuration=>dashDuration;
    internal float DashReach => dashSpeed * dashDuration * RunUpgradeController.DashDistanceMultiplier(RunUpgradeController.LocalState);
    internal float DashDuration => Mathf.Max(.02f,dashDuration * RunUpgradeController.DashTimeMultiplier(RunUpgradeController.LocalState));
    internal bool IsAttackSlowed => Time.time < attackSlowUntil;
    internal float CurrentMoveSpeed => (speed + RunUpgradeController.SpeedBonus) * (IsAttackSlowed ? attackSpeedMultiplier : 1f) * (RunUpgradeController.Stunned?0f:1f);

    internal void SlowForAttack(float multiplier, float duration)
    {
        attackSpeedMultiplier = Mathf.Clamp01(multiplier);
        attackSlowUntil = Time.time + Mathf.Max(0f, duration);
    }

    internal void ClearAttackSlow() => attackSlowUntil = 0f;

    internal void SetEnvironment(Collider[] ground, BoxCollider boundary)
    {
        walkableGround=ground;
        movementBoundary=boundary;
    }

    internal void WarpTo(Vector3 position)
    {
        dashTimeLeft=0f;knockbackTimeLeft=0f;dashedThisFrame=false;UsesDashGrounding=false;
        dashPresentation?.Reset();
        transform.position=position;
        previousPosition=position;
    }


    internal void FlashAreaAttack() => dashPresentation?.FlashMelee();

    internal void ApplySprintKnockback(Vector3 direction)
    {
        if (ControlsLocked) return;
        direction.y = 0f;
        knockbackDirection = direction.normalized;
        knockbackTimeLeft = KnockbackDuration;
        dashTimeLeft = 0f;
        dashedThisFrame = false;
        dashPresentation?.FlashMelee();
    }

    internal Vector3 ClampToMovementBoundary(Vector3 position, float inset = 0f)
    {
        if (movementBoundary == null || !movementBoundary.enabled)
            return position;

        var sample = position;
        sample.y = movementBoundary.bounds.center.y;
        Vector3 constrained;
        if (inset > 0f)
        {
            Transform boundary = movementBoundary.transform;
            Vector3 local = boundary.InverseTransformPoint(sample) - movementBoundary.center;
            Vector3 halfSize = movementBoundary.size * 0.5f;
            Vector3 scale = boundary.lossyScale;
            float width = Mathf.Max(0f, halfSize.x - inset / Mathf.Abs(scale.x));
            float depth = Mathf.Max(0f, halfSize.z - inset / Mathf.Abs(scale.z));
            local.x = Mathf.Clamp(local.x, -width, width);
            local.z = Mathf.Clamp(local.z, -depth, depth);
            constrained = boundary.TransformPoint(local + movementBoundary.center);
        }
        else
        {
            constrained = movementBoundary.ClosestPoint(sample);
        }
        constrained.y = position.y;
        return constrained;
    }

    internal void FlashMelee()
    {
        dashPresentation?.FlashMelee();
        MeleeFlashSequence++;
    }

    internal bool TryGetDash(out Vector3 origin, out float age)
    {
        var melee=GetComponent<PlayerMeleeCombo>();
        if(melee!=null && melee.EvadeActive){origin=melee.LungeOrigin;age=melee.LungeAge;return true;}
        origin = dashOrigin;
        age = Time.time - dashStartedAt;
        return dashTimeLeft > 0f || dashedThisFrame;
    }

    private void Awake()
    {
        characterVisual = transform.Find("Player_Character");
        targetRotation = characterVisual != null ? characterVisual.rotation : Quaternion.identity;
        characterAnimator = characterVisual != null ? characterVisual.GetComponent<Animator>() : null;
        if (characterVisual != null)
            dashPresentation = new DashPresentation(characterVisual, transform, dashWindMaterial);
        transform.position = ClampToMovementBoundary(transform.position);
        previousPosition = transform.position;
    }

    private void LateUpdate()
    {
        if (characterVisual == null || ControlsLocked)
            return;

        bool rolling = characterAnimator != null && characterAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == RollState;
        UsesDashGrounding = rolling || dashedThisFrame;
        if (dashTimeLeft > 0f || rolling)
        {
            characterVisual.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);
        }
        else
        {
            float blend = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
            characterVisual.rotation = Quaternion.Slerp(characterVisual.rotation, targetRotation, blend);
        }

        if (characterAnimator != null)
            characterAnimator.SetBool("IsMoving", (transform.position - previousPosition).sqrMagnitude > 0.000001f);
        previousPosition = transform.position;

        float groundHeight = transform.position.y;
        if (UsesDashGrounding)
            TryGetGroundHeight(transform.position, out groundHeight);
        dashPresentation.Update(transform.position, dashDirection, groundHeight, rolling, dashedThisFrame);
    }

    private void OnDisable()
    {
        dashTimeLeft = 0f;
        knockbackTimeLeft = 0f;
        dashedThisFrame = false;
        UsesDashGrounding = false;
        ClearAttackSlow();
        dashPresentation?.Reset();
    }

    private void OnDestroy() => dashPresentation?.Dispose();

    private void Update()
    {
        dashedThisFrame = false;
        if (ControlsLocked) return;
        var state=RunUpgradeController.LocalState;
        if(state!=null && state.Runtime.ResetDash){state.Runtime.ResetDash=false;ResetDashCooldown();}
        if(RunUpgradeController.Stunned)return;
        if (knockbackTimeLeft > 0f)
        {
            float before = knockbackTimeLeft / KnockbackDuration;
            knockbackTimeLeft = Mathf.Max(0f, knockbackTimeLeft - Time.deltaTime);
            float after = knockbackTimeLeft / KnockbackDuration;
            float distance = KnockbackDistance * (before * before - after * after);
            int steps = Mathf.CeilToInt(distance / 0.2f);
            for (int i = 0; i < steps; i++)
            {
                if (!TryMove(knockbackDirection * (distance / steps), false))
                {
                    knockbackTimeLeft = 0f;
                    break;
                }
            }
            return;
        }
        if (dashTimeLeft > 0f)
        {
            AdvanceDash();
            return;
        }

        bool forward = PlayerBindings.Held(PlayerAction.Forward);
        bool backward = PlayerBindings.Held(PlayerAction.Backward);
        bool left = PlayerBindings.Held(PlayerAction.Left);
        bool right = PlayerBindings.Held(PlayerAction.Right);
        bool dashPressed = PlayerBindings.Pressed(PlayerAction.Dash);

#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
        float x = (right ? 1f : 0f) - (left ? 1f : 0f);
        float z = (forward ? 1f : 0f) - (backward ? 1f : 0f);
        var view = Camera.main;
        var screenRight = view != null
            ? Vector3.ProjectOnPlane(view.transform.right, Vector3.up).normalized
            : Vector3.right;
        var screenForward = Vector3.Cross(screenRight, Vector3.up);
        var direction = (screenRight * x + screenForward * z).normalized;
        if (direction == Vector3.zero)
            return;

        if (dashPressed && Time.time >= nextDashTime && !IsAttackSlowed)
        {
            BeginDash(direction);
            return;
        }

        TryMove(direction * (CurrentMoveSpeed * Time.deltaTime));
#endif
    }

    private void BeginDash(Vector3 direction)
    {
        dashDirection = direction;
        dashOrigin = transform.position;
        dashStartedAt = Time.time;
        dashTimeLeft = DashDuration;
        nextDashTime = Time.time + DashDuration + dashCooldown*RunUpgradeController.DashCooldownMultiplier(RunUpgradeController.LocalState);
        if (characterVisual != null)
            characterVisual.rotation = Quaternion.LookRotation(direction, Vector3.up);
        if (characterAnimator != null && characterAnimator.HasState(0, RollState))
            characterAnimator.Play(RollState, 0, 0f);
        dashPresentation?.Begin(transform.position, direction);
        CombatAudio.Dash(dashOrigin);
        AdvanceDash();
    }

    private void AdvanceDash()
    {
        float elapsed = Mathf.Min(Time.deltaTime, dashTimeLeft);
        dashTimeLeft -= elapsed;
        dashedThisFrame = elapsed > 0f;
        float distance = DashReach * elapsed / DashDuration;
        // Check the ground along the dash, even when one frame covers a long distance.
        const float maxStep = 0.2f;
        int steps = Mathf.CeilToInt(distance / maxStep);
        if (steps == 0)
            return;

        Vector3 offset = dashDirection * (distance / steps);
        for (int i = 0; i < steps; i++)
        {
            if (TryMove(offset))
                continue;
            dashTimeLeft = 0f;
            break;
        }
    }

    internal bool MoveAttackStep(Vector3 offset)
    {
        if (offset.sqrMagnitude > 0f)
        {
            targetRotation = Quaternion.LookRotation(offset, Vector3.up);
            if (characterVisual != null) characterVisual.rotation = targetRotation;
        }
        return TryMove(offset, false);
    }

    private bool TryMove(Vector3 offset, bool faceMovement = true)
    {
        if (faceMovement && characterVisual != null && offset.sqrMagnitude > 0f)
            targetRotation = Quaternion.LookRotation(offset, Vector3.up);

        Vector3 nextPosition = ClampToMovementBoundary(transform.position + offset);
        if ((nextPosition - transform.position).sqrMagnitude < 0.0000001f)
            return false;

        if (!TryGetGroundHeight(nextPosition, out float groundHeight))
            return false;

        nextPosition.y = groundHeight;
        if (LibraryWorld.Active != null && LibraryWorld.Active.BlocksMovement(nextPosition)) return false;
        transform.position = nextPosition;
        return true;
    }

    internal bool TryGetGroundHeight(Vector3 position, out float height)
    {
        height = position.y;
        if (walkableGround == null || walkableGround.Length == 0)
            return true;

        var ray = new Ray(position + Vector3.up, Vector3.down);
        foreach (var ground in walkableGround)
        {
            if (ground != null && ground.Raycast(ray, out var hit, 2f))
            {
                height = hit.point.y;
                return true;
            }
        }

        return false;
    }
}
