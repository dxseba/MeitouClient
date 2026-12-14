using System.Numerics;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// One character's pose engine (the original's per-frame pose, run in bone-local space after the game's clips are blended and before the
/// model-space transforms are derived; <see cref="ArmsHook"/>). Each frame, in game time:
/// <list type="number">
/// <item>dt from the game clock (0 to 0.25 s, 0 on the first frame); the game's local pose is read (<c>cur</c>);</item>
/// <item>the mode from the request (swap becomes hold with <c>swap_strikes</c> 0); a new blend starts when the mode, the stance, the attack
/// clip or the reaction changes: from the last output over 0.35 s with an attack clip, else <c>blend_ms</c>, at least 0.25 s into the mirror;
/// a clip replaced mid-blend over max((1 - t) x duration, 0.1 s); weighted by smoothstep;</item>
/// <item>in a block the right arm's pose furthest from the held guard is kept, and on leaving a block that deviates more than 0.3 joins a ring
/// of 4 (the parry pose's);</item>
/// <item>the target by mode (<see cref="Target"/>), then the layers (<see cref="ArmsLayers"/>);</item>
/// <item>out = slerp(snapshot, target, w) per bone, the props' positions lerped, the root's position the game's plus what a full-body clip
/// added, that carry decaying by max(0, 1 - 4 dt) a frame;</item>
/// <item>a component past 1e5 (or not a number), or a prop 40 units off its binding, resets the state to the game's pose.</item>
/// </list>
/// The pose arrays are the scratch's own; the state is the character's, touched only by the thread posing it.
/// </summary>
sealed class ArmsPose
{
    #region State

    const float AttackBlend = 0.35f, MirrorBlendFloor = 0.25f, RestartFloor = 0.1f, MaxDt = 0.25f;
    const float KeptPoseDeviation = 0.3f, ResetMagnitude = 1e5f, PropRange = 40;
    const int KeptPoses = 4;

    public readonly ArmsRig Rig;
    public readonly Quaternion[] Cur, Target, Held;
    public readonly Vector3[] CurPos, TargetPos, HeldPos;
    readonly Quaternion[] _snap, _out, _writeMemory, _peak;
    readonly Vector3[] _snapPos, _outPos, _peakPos;
    readonly List<(Quaternion[] Rot, Vector3[] Pos)> _kept = [];
    readonly ArmsLayers _layers;
    readonly LimpArm _limp = new();

    /// <summary>
    /// Whether the guard has been held (a mirrored guard in the combat stance) and the kept block poses exist.
    /// </summary>
    public bool HasHeld { get; private set; }

    /// <summary>
    /// The game clock the character was last posed at.
    /// </summary>
    public double LastPosed { get; private set; } = double.NaN;

    bool _first = true;
    PoseMode _mode;
    bool _armed;
    int _attack = -1;
    byte _reaction;
    float _t = 1, _duration = 0.08f;
    int _keptNext;
    float _peakDeviation;
    bool _inBlock;
    Vector3 _carry;
    long _requestTick = long.MinValue;
    double _requestSeen;

    public ArmsPose(ArmsRig rig)
    {
        Rig = rig;
        int n = rig.Count;
        (Cur, Target, Held, _snap, _out, _writeMemory, _peak) = (new Quaternion[n], new Quaternion[n], new Quaternion[n], new Quaternion[n],
            new Quaternion[n], new Quaternion[n], new Quaternion[n]);
        (CurPos, TargetPos, HeldPos, _snapPos, _outPos, _peakPos) = (new Vector3[n], new Vector3[n], new Vector3[n], new Vector3[n],
            new Vector3[n], new Vector3[n]);
        _layers = new ArmsLayers(this);
    }

    /// <summary>
    /// The kept block poses (the right arm's), oldest first.
    /// </summary>
    public IReadOnlyList<(Quaternion[] Rot, Vector3[] Pos)> Kept => _kept;

    #endregion

    #region Frame

    /// <summary>
    /// Poses one frame: reads <paramref name="rot"/> and <paramref name="pos"/> (the blended local pose) and writes the engine's output back.
    /// </summary>
    public void Frame(Quaternion[] rot, Vector3[] pos, in PoseRequest request, double now, in ArmsFrame frame)
    {
        // A returning character may have missed an entire swing. Never blend from that stale pose.
        if (now < LastPosed - 0.05 || now - LastPosed > 0.5) Reset();

        float dt = _first ? 0 : (float)Math.Clamp(now - LastPosed, 0, MaxDt);
        float gap = _first ? float.MaxValue : (float)(now - LastPosed);
        LastPosed = now;
        if (request.Tick != _requestTick) (_requestTick, _requestSeen) = (request.Tick, now);

        var step = new ArmsStep(request, ModeOf(request, frame.Config), dt, gap, (float)Math.Max(0, now - _requestSeen), now, frame);
        Read(rot, pos);
        float w = Blend(step);
        KeepBlockPose(step.Mode);
        TargetOf(step);
        _layers.Apply(step);
        Write(w, dt);
        if (!Sane()) Reset();
        else _first = false;

        Array.Copy(_out, rot, Rig.Count);
        Array.Copy(_outPos, pos, Rig.Count);
    }

    static PoseMode ModeOf(in PoseRequest request, NitoryuConfig config) =>
        request.Mode == PoseMode.Swap && !config.SwapStrikes ? PoseMode.Hold : request.Mode;

    void Read(Quaternion[] rot, Vector3[] pos)
    {
        Array.Copy(rot, Cur, Rig.Count);
        Array.Copy(pos, CurPos, Rig.Count);
        Array.Copy(rot, Target, Rig.Count);
        Array.Copy(pos, TargetPos, Rig.Count);
    }

    /// <summary>
    /// Restarts the blend on a change of mode, stance, attack clip or reaction, and steps it: the smoothstepped weight.
    /// </summary>
    float Blend(in ArmsStep step)
    {
        var request = step.Request;
        int attack = step.Mode is PoseMode.Swap or PoseMode.Twin ? request.AttackClip : -1;
        bool changed = _first || step.Mode != _mode || request.Armed != _armed || attack != _attack || request.Reaction != _reaction;
        if (changed) Restart(step, attack);

        _t = _duration > 0 ? MathF.Min(1, _t + step.Dt / _duration) : 1;
        return PoseMath.Smooth(_t);
    }

    void Restart(in ArmsStep step, int attack)
    {
        float duration = attack >= 0 || _attack >= 0 ? AttackBlend : step.Frame.Config.BlendMs / 1000f;
        if (!_first && step.Mode == PoseMode.Mirror && _mode != PoseMode.Mirror) duration = MathF.Max(duration, MirrorBlendFloor);
        if (!_first && _t < 1 && attack >= 0 && _attack >= 0) duration = MathF.Max((1 - _t) * duration, RestartFloor);

        Array.Copy(_first ? Cur : _out, _snap, Rig.Count);
        Array.Copy(_first ? CurPos : _outPos, _snapPos, Rig.Count);
        (_mode, _armed, _attack, _reaction) = (step.Mode, step.Request.Armed, attack, step.Request.Reaction);
        (_t, _duration) = (0, duration);
    }

    /// <summary>
    /// The blend's output, the props' positions lerped and the root carried.
    /// </summary>
    void Write(float w, float dt)
    {
        for (int h = 0; h < Rig.Count; h++)
        {
            _out[h] = PoseMath.KeptSlerp(_snap[h], Target[h], w, ref _writeMemory[h]);
            _outPos[h] = CurPos[h];
        }

        foreach (int prop in (ReadOnlySpan<int>)[Rig.Prop1, Rig.Prop2])
        {
            _outPos[prop] = Vector3.Lerp(_snapPos[prop], TargetPos[prop], w);
        }

        if (Rig.Root < 0) return;

        if (_layers.RootDriven) _carry = TargetPos[Rig.Root] - CurPos[Rig.Root];
        else _carry *= MathF.Max(0, 1 - 4 * dt);

        _outPos[Rig.Root] = CurPos[Rig.Root] + _carry;
    }

    /// <summary>
    /// The guard against a broken pose: every output finite and within 1e5, the props within 40 units of their binding.
    /// </summary>
    bool Sane()
    {
        for (int h = 0; h < Rig.Count; h++)
        {
            var q = _out[h];
            var p = _outPos[h];
            if (!Small(q.X) || !Small(q.Y) || !Small(q.Z) || !Small(q.W) || !Small(p.X) || !Small(p.Y) || !Small(p.Z)) return false;
        }

        return Vector3.DistanceSquared(_outPos[Rig.Prop1], Rig.BindPos[Rig.Prop1]) <= PropRange * PropRange
            && Vector3.DistanceSquared(_outPos[Rig.Prop2], Rig.BindPos[Rig.Prop2]) <= PropRange * PropRange;
    }

    static bool Small(float v) => MathF.Abs(v) <= ResetMagnitude;

    /// <summary>
    /// Back to the game's pose (the original's <c>arms_state_reset</c>).
    /// </summary>
    void Reset()
    {
        Array.Copy(Cur, _out, Rig.Count);
        Array.Copy(CurPos, _outPos, Rig.Count);
        Array.Clear(_writeMemory);
        _carry = Vector3.Zero;
        _first = true;
        HasHeld = false;
        _kept.Clear();
        _keptNext = 0;
        _requestTick = long.MinValue;
        _layers.Reset();
    }

    #endregion

    #region Block poses

    /// <summary>
    /// In a block (with the right arm's chain and a held guard), the game's pose of the right arm furthest from the held guard; leaving the
    /// block, that pose joins the ring when it deviated more than 0.3 (the original's <c>arms_block_pose_kept</c>).
    /// </summary>
    void KeepBlockPose(PoseMode mode)
    {
        bool block = mode == PoseMode.Block && Rig.Chain is not null && HasHeld;
        if (block)
        {
            float deviation = PoseMath.Angle(Cur[Rig.RUpper], Held[Rig.RUpper]) + PoseMath.Angle(Cur[Rig.RForearm], Held[Rig.RForearm])
                + PoseMath.Angle(Cur[Rig.RHand], Held[Rig.RHand]);
            if (!_inBlock || deviation > _peakDeviation)
            {
                _peakDeviation = deviation;
                Array.Copy(Cur, _peak, Rig.Count);
                Array.Copy(CurPos, _peakPos, Rig.Count);
            }
        }
        else if (_inBlock && _peakDeviation > KeptPoseDeviation)
        {
            Push();
        }

        _inBlock = block;
    }

    void Push()
    {
        var kept = ((Quaternion[])_peak.Clone(), (Vector3[])_peakPos.Clone());
        if (_kept.Count < KeptPoses) _kept.Add(kept);
        else _kept[_keptNext] = kept;

        _keptNext = (_keptNext + 1) % KeptPoses;
        _peakDeviation = 0;
    }

    #endregion

    #region Target

    /// <summary>
    /// The target by mode, from the game's pose:
    /// <list type="bullet">
    /// <item>0 mirror: (not reacting) the chest squared and the right arm uncrossed, then the left arm the right one mirrored; in the stance and
    /// not reacting, both arms kept as the held guard;</item>
    /// <item>1 hold, 4 block: the left arm keeps the held guard (mirrored as in 0 without one);</item>
    /// <item>2 swap: the right arm keeps the held guard, the left plays the game's right-hand strike mirrored;</item>
    /// <item>3 twin: the left arm mirrors the right one;</item>
    /// <item>5 lefty: the whole body mirrored and the right arm hanging limp (only the left arm while down).</item>
    /// </list>
    /// A character no longer dual (a last clip playing) is not mirrored.
    /// </summary>
    void TargetOf(in ArmsStep step)
    {
        var request = step.Request;
        if (!request.Mirrors) return;

        bool reacting = request.Reaction != 0;
        switch (step.Mode)
        {
            case PoseMode.Mirror:
                Guard(step, reacting);
                break;
            case PoseMode.Hold or PoseMode.Block:
                if (HasHeld) TakeHeld(2);
                else MirrorSide(2, Target, TargetPos);
                break;
            case PoseMode.Swap:
                MirrorSide(2, Cur, CurPos);
                TakeHeld(1);
                break;
            case PoseMode.Twin:
                MirrorSide(2, Cur, CurPos);
                break;
            case PoseMode.Lefty:
                Lefty(step);
                break;
        }
    }

    void Guard(in ArmsStep step, bool reacting)
    {
        var config = step.Frame.Config;
        if (!reacting)
        {
            if (step.Request.Armed && config.SquareTorso > 0) ArmsShapes.SquareTorso(this, config.SquareTorso);
            ArmsShapes.Uncross(this, config.Uncross);
        }

        MirrorSide(2, Target, TargetPos);
        if (step.Request.Armed && !reacting) StoreHeld();
    }

    void Lefty(in ArmsStep step)
    {
        if (step.Request.Down)
        {
            MirrorSide(2, Cur, CurPos);
            return;
        }

        for (int h = 0; h < Rig.Count; h++)
        {
            Target[h] = Rig.MirroredRotation(h, Cur[Rig.Partner[h]]);
        }

        TargetPos[Rig.Prop1] = Rig.MirroredPosition(Rig.Prop1, CurPos[Rig.Prop2]);
        TargetPos[Rig.Prop2] = Rig.MirroredPosition(Rig.Prop2, CurPos[Rig.Prop1]);
        _limp.Step(this, step.Gap, step.Frame.Config.LimpArmSwing);
    }

    /// <summary>
    /// Every bone of <paramref name="side"/> as its partner in <paramref name="rot"/> mirrored, and <c>Prop1</c>'s position as <c>Prop2</c>'s.
    /// </summary>
    void MirrorSide(byte side, Quaternion[] rot, Vector3[] pos)
    {
        for (int h = 0; h < Rig.Count; h++)
        {
            if (Rig.Side[h] == side) Target[h] = Rig.MirroredRotation(h, rot[Rig.Partner[h]]);
        }

        if (side == 2) TargetPos[Rig.Prop1] = Rig.MirroredPosition(Rig.Prop1, pos[Rig.Prop2]);
    }

    /// <summary>
    /// Both arms of the target, and the props' positions, as the held guard.
    /// </summary>
    void StoreHeld()
    {
        for (int h = 0; h < Rig.Count; h++)
        {
            if (Rig.Side[h] is 1 or 2) Held[h] = Target[h];
        }

        HeldPos[Rig.Prop1] = TargetPos[Rig.Prop1];
        HeldPos[Rig.Prop2] = TargetPos[Rig.Prop2];
        HasHeld = true;
    }

    /// <summary>
    /// The arm of <paramref name="side"/> (and its prop's position) as the held guard; the game's pose without one.
    /// </summary>
    void TakeHeld(byte side)
    {
        if (!HasHeld) return;

        for (int h = 0; h < Rig.Count; h++)
        {
            if (Rig.Side[h] == side) Target[h] = Held[h];
        }

        int prop = side == 2 ? Rig.Prop1 : Rig.Prop2;
        TargetPos[prop] = HeldPos[prop];
    }

    #endregion
}

/// <summary>
/// What the hook hands a pose besides the request: the settings, the rig's clips and the game's active layers (for the run's phase).
/// </summary>
readonly ref struct ArmsFrame(NitoryuConfig config, ArmsClips clips, ReadOnlySpan<ActiveLayer> layers)
{
    public NitoryuConfig Config { get; } = config;
    public ArmsClips Clips { get; } = clips;
    public ReadOnlySpan<ActiveLayer> Layers { get; } = layers;
}

/// <summary>
/// One frame's inputs: the request, the mode as played, dt (clamped) and the gap since the last pose (unclamped), the seconds since the
/// request was first seen, the game clock and the frame.
/// </summary>
readonly ref struct ArmsStep(in PoseRequest request, PoseMode mode, float dt, float gap, float since, double now, in ArmsFrame frame)
{
    public PoseRequest Request { get; } = request;
    public PoseMode Mode { get; } = mode;
    public float Dt { get; } = dt;
    public float Gap { get; } = gap;
    public float Since { get; } = since;
    public double Now { get; } = now;
    public ArmsFrame Frame { get; } = frame;
}
