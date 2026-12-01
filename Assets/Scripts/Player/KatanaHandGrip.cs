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
    private const float CarryTurnLimit = 72f;
    private const float AttackWristLimit = 24f;
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Sprint = Animator.StringToHash("Base Layer.Sprint");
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
        CenterHandle();
    }

    private void LateUpdate()
    {
        if (wrist == null || bladeModel == null) return;
        if (!posed || wrist.localRotation != appliedWrist) animatedWrist = wrist.localRotation;

        var state = animator != null ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash : Idle;
        if (animator != null && animator.IsInTransition(0))
            state = animator.GetNextAnimatorStateInfo(0).fullPathHash;

        if (state == Idle || state == Sprint)
        {
            wrist.localRotation = wristRotation;
            Vector3 direction = state == Sprint
                ? -transform.forward * 0.63f + transform.right * 0.67f - Vector3.up * 0.38f
                : transform.forward * 0.56f + transform.right * 0.75f - Vector3.up * 0.35f;
            RotateGripToward(direction.normalized);
        }
        else
            wrist.localRotation = Quaternion.RotateTowards(wristRotation, animatedWrist, AttackWristLimit);

        CloseFingers();
        appliedWrist = wrist.localRotation;
        posed = true;
    }

    private void CenterHandle()
    {
        if (animator == null || !animator.isHuman || wrist == null || bladeModel == null) return;
        var socket = bladeModel.parent;
        if (socket.parent != wrist) return;
        var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var ring = animator.GetBoneTransform(HumanBodyBones.RightRingProximal);
        var middleBend = animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate);
        var ringBend = animator.GetBoneTransform(HumanBodyBones.RightRingIntermediate);
        if (middle == null || ring == null || middleBend == null || ringBend == null) return;
        Vector3 baseOfFingers = (middle.position + ring.position) * 0.5f;
        Vector3 bentFingers = (middleBend.position + ringBend.position) * 0.5f;
        Vector3 grasp = wrist.InverseTransformPoint(Vector3.Lerp(baseOfFingers, bentFingers, 0.62f));
        socket.localPosition = grasp;
    }

    private void RotateGripToward(Vector3 direction)
    {
        var aim = Quaternion.FromToRotation(bladeModel.up, direction) * wrist.rotation;
        wrist.rotation = Quaternion.RotateTowards(wrist.rotation, aim, CarryTurnLimit);

        // Roll the grip and fingers with the katana, keeping the cutting edge below the spine.
        Vector3 edge = Vector3.ProjectOnPlane(Vector3.down, bladeModel.up);
        if (edge.sqrMagnitude < 0.001f) return;
        float twist = Vector3.SignedAngle(bladeModel.right, edge, bladeModel.up);
        wrist.rotation = Quaternion.AngleAxis(Mathf.Clamp(twist, -27f, 27f), bladeModel.up) * wrist.rotation;
    }

    private void CloseFingers()
    {
        if (fingers == null || gripRotations == null || fingers.Length != gripRotations.Length) return;
        for (int i = 0; i < fingers.Length; i++)
            if (fingers[i] != null)
                fingers[i].localRotation = gripRotations[i];
    }
}
