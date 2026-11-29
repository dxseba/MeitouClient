using System.Numerics;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// The pose engine's shaping steps on the target (<see cref="ArmsPose"/>): the squared chest, the uncrossed right arm, the lean carried from a
/// clip, and the parry poses.
/// </summary>
static class ArmsShapes
{
    #region Torso

    /// <summary>
    /// The spine's three bones' share of <c>square_torso</c>, from the pelvis up.
    /// </summary>
    static readonly float[] SquareWeights = [0.34f, 0.5f, 1.0f];

    /// <summary>
    /// The chest turned square to the front before the left arm copies the right one (<c>square_torso</c>): each spine bone's model rotation Q
    /// goes toward the halfway S between Q and its mirror image refl(Q) corr (which keeps the pitch and drops the yaw and roll about the body's
    /// plane) by <paramref name="square"/> x its weight (0.34, 0.5, 1.0).
    /// </summary>
    public static void SquareTorso(ArmsPose pose, float square)
    {
        var rig = pose.Rig;
        for (int k = 0; k < 3; k++)
        {
            int h = rig.Spine[k];
            if (h < 0) continue;

            var (parent, _) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.Parent[h]);
            var q = Quaternion.Normalize(parent * pose.Target[h]);
            var mirrored = Quaternion.Normalize(rig.Refl(q) * rig.Corr[h]);
            var symmetric = PoseMath.Slerp(q, mirrored, 0.5f);
            var squared = PoseMath.Slerp(q, symmetric, square * SquareWeights[k]);
            pose.Target[h] = Quaternion.Normalize(Quaternion.Inverse(parent) * squared);
        }
    }

    /// <summary>
    /// The chest keeps a clip's own lean over whatever the hips play (<c>lean_carry</c>): δ = (target root x pelvis)⁻¹ (clip root x pelvis),
    /// at least 0.1°, turns the spine by slerp(identity, δ, w). Needs the spine under the pelvis under the root.
    /// </summary>
    public static void LeanCarry(ArmsPose pose, AnimationClip clip, float time, float w)
    {
        var rig = pose.Rig;
        int spine = rig.Spine[0];
        if (spine < 0 || rig.Pelvis < 0 || rig.Root < 0 || rig.Parent[spine] != rig.Pelvis || rig.Parent[rig.Pelvis] != rig.Root) return;

        var hips = Quaternion.Normalize(Key(rig, clip, rig.Root, time) * Key(rig, clip, rig.Pelvis, time));
        Lean(pose, hips, spine, w);
    }

    /// <summary>
    /// A run stance's pelvis lean carried onto the spine, as <see cref="LeanCarry"/> (the legs stay the game's).
    /// </summary>
    public static void PelvisLean(ArmsPose pose, AnimationClip clip, float time, float w) => LeanCarry(pose, clip, time, w);

    static void Lean(ArmsPose pose, Quaternion hips, int spine, float w)
    {
        var rig = pose.Rig;
        var now = Quaternion.Normalize(pose.Target[rig.Root] * pose.Target[rig.Pelvis]);
        var delta = Quaternion.Normalize(Quaternion.Inverse(now) * hips);
        if (PoseMath.Angle(delta, Quaternion.Identity) < 0.1f * MathF.PI / 180) return;

        var turn = PoseMath.Slerp(Quaternion.Identity, delta, w);
        pose.Target[spine] = Quaternion.Normalize(turn * pose.Target[spine]);
    }

    /// <summary>
    /// A bone's local rotation as the clip poses it: binding x key (the binding where the clip has no track).
    /// </summary>
    static Quaternion Key(ArmsRig rig, AnimationClip clip, int h, float time) =>
        h < clip.Tracks.Length && clip.Tracks[h] is { } track
            ? Quaternion.Normalize(rig.BindRot[h] * PoseMath.Sample(track, time).Rotation)
            : rig.BindRot[h];

    #endregion

    #region Uncross

    /// <summary>
    /// The right hand kept off the body's middle (<c>uncross</c>), in the clavicle's parent frame: when the hand H is further in than uncross x
    /// the shoulder S (along the lateral axis), the upper arm turns about the body's up through the shoulder so the hand's lateral offset is
    /// uncross x the shoulder's, its horizontal reach kept and its forward side kept. The mirror then gives the left arm the same distance, so
    /// the blades do not cross.
    /// </summary>
    public static void Uncross(ArmsPose pose, float uncross)
    {
        var rig = pose.Rig;
        if (rig.Chain is not { } chain || uncross <= 0) return;

        var rot = pose.Target;
        var pos = pose.TargetPos;
        var clavicle = rot[rig.RClavicle];
        var arm = Quaternion.Normalize(clavicle * rot[rig.RUpper]);
        var shoulder = pos[rig.RClavicle] + Vector3.Transform(pos[rig.RUpper], clavicle);
        var elbow = shoulder + Vector3.Transform(pos[rig.RForearm], arm);
        var hand = elbow + Vector3.Transform(pos[rig.RHand], Quaternion.Normalize(arm * rot[rig.RForearm]));
        if (Vector3.Dot(chain.Lateral, hand) >= uncross * Vector3.Dot(chain.Lateral, shoulder)) return;

        var turn = Turn(chain, shoulder, hand - shoulder, uncross);
        if (turn is not { } r) return;

        rot[rig.RUpper] = Quaternion.Normalize(Quaternion.Inverse(clavicle) * r * clavicle * rot[rig.RUpper]);
    }

    /// <summary>
    /// The yaw about the body's up turning the reach <paramref name="reach"/> so its lateral part is (uncross - 1) x the shoulder's offset,
    /// within its horizontal length; null when the reach is too short.
    /// </summary>
    static Quaternion? Turn(ArmChain chain, Vector3 shoulder, Vector3 reach, float uncross)
    {
        var lateral = Vector3.Normalize(chain.Lateral);
        var flat = reach - chain.Up * Vector3.Dot(chain.Up, reach);
        float side = Vector3.Dot(lateral, flat), forward = Vector3.Dot(chain.Forward, flat);
        float length = MathF.Sqrt(side * side + forward * forward);
        if (length < 1e-4f) return null;

        float t = Math.Clamp((uncross - 1) * Vector3.Dot(lateral, shoulder), -length, length);
        float ahead = MathF.Sqrt(MathF.Max(0, length * length - t * t)) * (forward < 0 ? -1 : 1);
        return PoseMath.FromTo(flat, lateral * t + chain.Forward * ahead);
    }

    #endregion

    #region Parry

    /// <summary>
    /// The parry from a kept block pose: the left arm's bones slerped toward the kept right arm mirrored, <c>Prop1</c> toward its mirrored
    /// position (the original's <c>arms_parry_block_pose</c>).
    /// </summary>
    public static void ParryBlockPose(ArmsPose pose, (Quaternion[] Rot, Vector3[] Pos) kept, float w)
    {
        var rig = pose.Rig;
        for (int h = 0; h < rig.Count; h++)
        {
            if (rig.Side[h] != 2) continue;

            pose.Target[h] = PoseMath.Slerp(pose.Target[h], rig.MirroredRotation(h, kept.Rot[rig.Partner[h]]), w);
        }

        var at = rig.MirroredPosition(rig.Prop1, kept.Pos[rig.Prop2]);
        pose.TargetPos[rig.Prop1] = Vector3.Lerp(pose.TargetPos[rig.Prop1], at, w);
    }

    /// <summary>
    /// The parry without a kept pose (<c>arms_parry_swing</c>): the left upper arm turned so the shoulder-to-hand line points up and out to the
    /// left, along 0.75 up + 0.65 normal, slerped by the weight; <c>Prop1</c> follows the hand (it hangs below it in the human skeletons).
    /// </summary>
    public static void ParrySwing(ArmsPose pose, float w)
    {
        var rig = pose.Rig;
        if (!rig.LHandUnderUpper) return;

        var (upper, shoulder) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.LUpper);
        var (_, hand) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.LHand);
        var aim = Vector3.Normalize(0.75f * rig.Up + 0.65f * rig.Normal);
        var turn = PoseMath.Slerp(Quaternion.Identity, PoseMath.FromTo(hand - shoulder, aim), w);
        var (parent, _) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.Parent[rig.LUpper]);
        pose.Target[rig.LUpper] = Quaternion.Normalize(Quaternion.Inverse(parent) * turn * upper);
    }

    #endregion
}

/// <summary>
/// The lefty's crippled right arm (the original's limp arm): after the whole body is mirrored, the upper arm, forearm and hand hang along
/// d = normalise(-up - 0.12 normal); with <c>limp_arm_swing</c> an elbow and a wrist point swing as a pendulum (substeps clamp(ceil(dt x 90),
/// 1, 8), drag max(0, 1 - 3.5 dt), gravity -up x 109, stiffness 0.643 at the elbow and 0.5 at the wrist) and the bones aim at them. A gap
/// over 0.5 s (or the first frame) starts it at rest.
/// </summary>
sealed class LimpArm
{
    const float Gravity = 109, Drag = 3.5f, ElbowStiffness = 0.643f, WristStiffness = 0.5f, Restart = 0.5f;

    Vector3 _elbow, _wrist, _elbowSpeed, _wristSpeed;
    bool _at;

    public void Step(ArmsPose pose, float gap, bool swing)
    {
        var rig = pose.Rig;
        if (rig.RForearm < 0) return;

        var down = Vector3.Normalize(-rig.Up - 0.12f * rig.Normal);
        if (!swing)
        {
            Aim(pose, rig.RUpper, down);
            Aim(pose, rig.RForearm, down);
            Aim(pose, rig.RHand, down);
            _at = false;
            return;
        }

        Swing(pose, gap, down);
    }

    void Swing(ArmsPose pose, float gap, Vector3 down)
    {
        var rig = pose.Rig;
        var (_, shoulder) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.RUpper);
        float upper = pose.TargetPos[rig.RForearm].Length(), lower = pose.TargetPos[rig.RHand].Length();
        if (!_at || gap > Restart)
        {
            (_elbow, _wrist) = (shoulder + down * upper, shoulder + down * (upper + lower));
            (_elbowSpeed, _wristSpeed, _at) = (Vector3.Zero, Vector3.Zero, true);
        }

        float dt = MathF.Min(gap, 0.25f);
        int steps = Math.Clamp((int)MathF.Ceiling(dt * 90), 1, 8);
        for (int i = 0; i < steps; i++) Substep(shoulder, -rig.Up * Gravity, dt / steps, upper, lower);

        Aim(pose, rig.RUpper, _elbow - shoulder);
        Aim(pose, rig.RForearm, _wrist - _elbow);
        Aim(pose, rig.RHand, _wrist - _elbow);
    }

    void Substep(Vector3 shoulder, Vector3 gravity, float h, float upper, float lower)
    {
        if (h <= 0) return;

        float drag = MathF.Max(0, 1 - Drag * h);
        var (elbow, wrist) = (_elbow, _wrist);
        _elbowSpeed = _elbowSpeed * drag + gravity * h;
        _wristSpeed = _wristSpeed * drag + gravity * h;
        _elbow += _elbowSpeed * h;
        _wrist += _wristSpeed * h;
        _elbow = Vector3.Lerp(_elbow, shoulder + Along(_elbow - shoulder) * upper, ElbowStiffness);
        _wrist = Vector3.Lerp(_wrist, _elbow + Along(_wrist - _elbow) * lower, WristStiffness);
        _elbowSpeed = (_elbow - elbow) / h;
        _wristSpeed = (_wrist - wrist) / h;
    }

    static Vector3 Along(Vector3 v) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : Vector3.UnitY * -1;

    /// <summary>
    /// Turns bone <paramref name="h"/> in model space so the line to its child points along <paramref name="direction"/>.
    /// </summary>
    static void Aim(ArmsPose pose, int h, Vector3 direction)
    {
        var rig = pose.Rig;
        int child = h == rig.RUpper ? rig.RForearm : h == rig.RForearm ? rig.RHand : rig.Prop2;
        if (child < 0 || direction.LengthSquared() < 1e-10f) return;

        var (q, _) = PoseMath.Model(rig, pose.Target, pose.TargetPos, h);
        var (parent, _) = PoseMath.Model(rig, pose.Target, pose.TargetPos, rig.Parent[h]);
        var now = Vector3.Transform(pose.TargetPos[child], q);
        var turned = PoseMath.FromTo(now, direction) * q;
        pose.Target[h] = Quaternion.Normalize(Quaternion.Inverse(parent) * turned);
    }
}
