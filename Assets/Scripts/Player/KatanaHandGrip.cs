using UnityEngine;

[DefaultExecutionOrder(500)]
public sealed class KatanaHandGrip : MonoBehaviour
{
    [SerializeField] private Transform wrist;
    [SerializeField] private Quaternion wristRotation = Quaternion.identity;
    [SerializeField] private Transform[] fingers;
    [SerializeField] private Quaternion[] gripRotations;
    [SerializeField] private Transform bladeModel;

    private const float BladeLengthMultiplier = 1.13f;
    private const float FittedBladeAspect = 0.25f / 0.1923f;
    private const float CarryTurnLimit = 58f;
    private const float SprintTurnLimit = 78f;
    private const float AttackWristLimit = 24f;
    private static readonly Quaternion BladeFlip = Quaternion.AngleAxis(180f, Vector3.up);
    // At the grip's front third, the guard sits just past the index finger.
    private static readonly Vector3 HandleSeat = new Vector3(0f, 0.46f, 0f);
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Sprint = Animator.StringToHash("Base Layer.Sprint");
    private static readonly int LightA = Animator.StringToHash("Base Layer.Sword_Light_A");
    private static readonly int LightB = Animator.StringToHash("Base Layer.Sword_Light_B");
    private static readonly int LightC = Animator.StringToHash("Base Layer.Sword_Light_C");
    private Animator animator;
    private Quaternion animatedWrist, appliedWrist;
    private bool posed;

    internal Transform BladeModel => bladeModel;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (bladeModel != null)
        {
            var scale = bladeModel.localScale;
            scale.y = scale.x * FittedBladeAspect * BladeLengthMultiplier;
            bladeModel.localScale = scale;
        }
        CloseFingers();
        FitHandleToFist();
    }

    private void LateUpdate()
    {
        if (wrist == null || bladeModel == null) return;
        if (!posed || wrist.localRotation != appliedWrist) animatedWrist = wrist.localRotation;

        var animation = animator != null ? animator.GetCurrentAnimatorStateInfo(0) : default;
        if (animator != null && animator.IsInTransition(0))
            animation = animator.GetNextAnimatorStateInfo(0);
        int state = animator != null ? animation.fullPathHash : Idle;

        // The modeled blade runs along +Y and its sharpened bevel is on +X.
        bladeModel.localRotation = Quaternion.identity;
        if (state == Idle || state == Sprint)
        {
            wrist.localRotation = wristRotation;
            Vector3 direction = state == Sprint
                ? transform.forward * 0.82f + transform.right * 0.53f - Vector3.up * 0.21f
                : transform.forward * 0.86f + transform.right * 0.36f + Vector3.up * 0.36f;
            RotateGripToward(direction.normalized, state == Sprint ? SprintTurnLimit : CarryTurnLimit);
            Vector3 edge = Vector3.ProjectOnPlane(Vector3.down, bladeModel.up);
            float roll = Vector3.SignedAngle(bladeModel.right, edge, bladeModel.up);
            bladeModel.localRotation = Quaternion.AngleAxis(roll, Vector3.up) * BladeFlip;
        }
        else
        {
            wrist.localRotation = Quaternion.RotateTowards(wristRotation, animatedWrist, AttackWristLimit);
            bladeModel.localRotation = Quaternion.AngleAxis(SwingEdgeRoll(state, animation.normalizedTime), Vector3.up) * BladeFlip;
        }

        CloseFingers();
        appliedWrist = wrist.localRotation;
        posed = true;
    }

    private void FitHandleToFist()
    {
        if (animator == null || !animator.isHuman || wrist == null || bladeModel == null) return;
        var socket = bladeModel.parent;
        if (socket.parent != wrist) return;
        if (!TryFingerCenter(HumanBodyBones.RightIndexProximal, out var index) ||
            !TryFingerCenter(HumanBodyBones.RightMiddleProximal, out var middle) ||
            !TryFingerCenter(HumanBodyBones.RightRingProximal, out var ring) ||
            !TryFingerCenter(HumanBodyBones.RightLittleProximal, out var little)) return;

        Vector3 axis = index - little;
        if (axis.sqrMagnitude < 0.00000001f) return;
        Vector3 currentAxis = wrist.InverseTransformDirection(bladeModel.up);
        socket.localRotation = Quaternion.FromToRotation(currentAxis, axis) * socket.localRotation;
        Vector3 palm = (middle + ring) * 0.5f;
        Vector3 seat = wrist.InverseTransformPoint(bladeModel.TransformPoint(HandleSeat));
        socket.localPosition += palm - seat;
    }

    private bool TryFingerCenter(HumanBodyBones proximal, out Vector3 center)
    {
        var first = animator.GetBoneTransform(proximal);
        var bend = animator.GetBoneTransform((HumanBodyBones)((int)proximal + 1));
        var tip = animator.GetBoneTransform((HumanBodyBones)((int)proximal + 2));
        center = Vector3.zero;
        if (first == null || bend == null || tip == null) return false;
        center = wrist.InverseTransformPoint((first.position + bend.position + tip.position) / 3f);
        return true;
    }

    private void RotateGripToward(Vector3 direction, float turnLimit)
    {
        var aim = Quaternion.FromToRotation(bladeModel.up, direction) * wrist.rotation;
        wrist.localRotation = Quaternion.RotateTowards(wristRotation,
            Quaternion.Inverse(wrist.parent.rotation) * aim, turnLimit);
    }

    private static float SwingEdgeRoll(int state, float time)
    {
        float relax = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.86f, 1f, time));
        if (state == LightA || state == LightB)
            return -158f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.40f, time)) * relax;
        if (state == LightC)
            return -119f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.39f, 0.50f, time)) * relax;
        return 0f;
    }

    private void CloseFingers()
    {
        if (fingers == null || gripRotations == null || fingers.Length != gripRotations.Length) return;
        for (int i = 0; i < fingers.Length; i++)
            if (fingers[i] != null)
                fingers[i].localRotation = gripRotations[i];
    }
}
