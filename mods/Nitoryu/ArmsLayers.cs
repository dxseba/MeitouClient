using System.Numerics;
using Meitou.Data.Characters;

namespace Meitou.Nitoryu;

/// <summary>
/// The pose engine's clip layers over the target (<see cref="ArmsPose"/>), in the original's order: the move's clip over its track (modes 2
/// and 3) or else the one-shot clip, the run and jog holds, the idle stance, the parry pose. A clip's key is relative to the binding: the bone
/// takes binding x key, slerped in by the layer's weight with hemisphere memory; a prop's position is binding + key.
/// </summary>
sealed class ArmsLayers(ArmsPose pose)
{
    #region State

    const int MoveLayer = 0, ShotLayer = 1, RunTrailLayer = 2, RunStanceLayer = 3, JogTrailLayer = 4, JogStanceLayer = 5, IdleLayer = 6;
    const int IdleOldLayer = 7, LayerCount = 8;
    const float ShotIn = 0.06f, ShotOut = 0.1f, YieldFade = 0.1f;
    const float MoveIn = 0.05f, MoveOut = 0.06f;
    const float IdleIn = 0.4f, IdleOut = 0.1f, IdleCross = 0.8f, StillFade = 0.2f;
    const float ParryRise = 0.2f, ParryHold = 0.6f, ParryFall = 0.4f;

    readonly ArmsRig _rig = pose.Rig;
    readonly Quaternion[][] _memory = [.. Enumerable.Range(0, LayerCount).Select(_ => new Quaternion[pose.Rig.Count])];
    readonly RunHold _run = new(ClipTable.RunTrail, ClipTable.FirstRunStance, "run lower");
    readonly RunHold _jog = new(ClipTable.JogTrail, ClipTable.FirstJogStance, "jog lower");

    /// <summary>
    /// The pose the layers work on.
    /// </summary>
    public ArmsPose Pose => pose;

    /// <summary>
    /// A full-body clip drives the root this frame (the root carry).
    /// </summary>
    public bool RootDriven { get; private set; }

    int _shot = -1, _shotSeq = -1, _yieldSeq, _move = -1;
    double _shotStart, _yieldAt = double.NaN;
    PoseMode _shotMode;
    bool _jogging;
    float _gait;
    int _idle = -1, _idleOld = -1;
    float _idleWeight, _idleOldWeight, _idleCross = 1, _still = 1;
    double _idleStart, _idleOldStart;

    public void Reset()
    {
        foreach (var memory in _memory) Array.Clear(memory);
        _shot = -1;
        _run.Reset();
        _jog.Reset();
        (_idleWeight, _idleOldWeight, _idle, _idleOld) = (0, 0, -1, -1);
    }

    #endregion

    #region Layers

    public void Apply(in ArmsStep step)
    {
        RootDriven = false;
        bool clip = false;
        if (step.Mode is PoseMode.Swap or PoseMode.Twin) MoveClip(step);
        else clip = OneShot(step);

        Holds(step, clip);
        Idle(step, clip);
        Parry(step, clip);
    }

    /// <summary>
    /// The move's clip over its track: at the technique's progress x the clip's length, weighted smooth(p / 0.05) x smooth((1 - p) / 0.06)
    /// (1 throughout for the dash slash, spin and twin sweep); the upper body, and the legs and root when the clip is full body and matches its
    /// base (the root's Y followed, Z and X added for the travelling clips); else the chest keeps the clip's lean (<c>lean_carry</c>).
    /// </summary>
    void MoveClip(in ArmsStep step)
    {
        var request = step.Request;
        int c = request.AttackClip;
        if (c < 0 || step.Frame.Clips.Clips[c] is not { } clip) return;

        if (c != _move) Array.Clear(_memory[MoveLayer]);

        _move = c;
        float p = Math.Clamp(request.Progress + request.ProgressRate * step.Since, 0, 1);
        float w = ClipTable.FullWeight(c) ? 1 : PoseMath.Smooth(p / MoveIn) * PoseMath.Smooth((1 - p) / MoveOut);
        float time = p * clip.Length;
        bool legs = step.Frame.Clips.FullBody[c];
        Lay(clip, time, MoveLayer, w, w, legs ? w : 0);
        if (legs) Root(clip, time, w, c);
        else if (step.Frame.Config.LeanCarry) ArmsShapes.LeanCarry(pose, clip, time, w);
    }

    /// <summary>
    /// The root's position under a full-body move clip: Y follows the clip, Z and X are added for the clips that travel.
    /// </summary>
    void Root(AnimationClip clip, float time, float w, int c)
    {
        int root = _rig.Root;
        if (root < 0 || clip.Tracks[root] is not { } track) return;

        var (t, _) = PoseMath.Sample(track, time);
        var at = pose.TargetPos[root];
        at.Y += (_rig.BindPos[root].Y + t.Y - at.Y) * w;
        if (ClipTable.CarriesZ(c)) at.Z += t.Z * w;
        if (ClipTable.CarriesX(c)) at.X += t.X * w;

        pose.TargetPos[root] = at;
        RootDriven = true;
    }

    /// <summary>
    /// Lays a clip at <paramref name="time"/>: the arms at <paramref name="arms"/>, the torso at <paramref name="torso"/>, the legs at
    /// <paramref name="legs"/>.
    /// </summary>
    void Lay(AnimationClip clip, float time, int layer, float arms, float torso, float legs)
    {
        var memory = _memory[layer];
        for (int h = 0; h < _rig.Count && h < clip.Tracks.Length; h++)
        {
            if (clip.Tracks[h] is not { } track) continue;

            float w = _rig.Legs[h] ? legs : _rig.Torso[h] ? torso : _rig.Upper[h] ? arms : 0;
            if (w <= 0) continue;

            var (t, r) = PoseMath.Sample(track, time);
            var goal = Quaternion.Normalize(_rig.BindRot[h] * r);
            pose.Target[h] = PoseMath.KeptSlerp(pose.Target[h], goal, MathF.Min(w, 1), ref memory[h]);
            if (h == _rig.Prop1 || h == _rig.Prop2) pose.TargetPos[h] = Vector3.Lerp(pose.TargetPos[h], _rig.BindPos[h] + t, MathF.Min(w, 1));
        }
    }

    #endregion

    #region One-shot clips

    /// <summary>
    /// The one-shot clip (blocks, impacts, back guards, the hit, draw, sheathe and chiburi): from its start, weighted smooth(t / 0.06) x
    /// smooth((length - t) / 0.1) x the yield's fade (0.1 s); a held back guard loops while the block lasts. A strike or the lefty mode cuts it
    /// at once; it yields to a mode it does not belong to, a hit through the block, foreign control, a reaction or the fighter going down.
    /// After the high block and the scissor X the chest is squared. True while it plays.
    /// </summary>
    bool OneShot(in ArmsStep step)
    {
        Restart(step);
        if (_shot < 0 || step.Frame.Clips.Clips[_shot] is not { } clip) return false;
        if (step.Mode is PoseMode.Swap or PoseMode.Twin or PoseMode.Lefty)
        {
            _shot = -1;
            return false;
        }

        float t = (float)(step.Now - _shotStart);
        bool held = ClipTable.IsHeld(_shot) && step.Mode == PoseMode.Block;
        if (Yields(step)) _yieldAt = double.IsNaN(_yieldAt) ? step.Now : _yieldAt;

        float fade = double.IsNaN(_yieldAt) ? 1 : 1 - (float)(step.Now - _yieldAt) / YieldFade;
        if (fade <= 0 || !held && t >= clip.Length)
        {
            _shot = -1;
            return false;
        }

        float time = held ? t % clip.Length : t;
        float w = PoseMath.Smooth(t / ShotIn) * (held ? 1 : PoseMath.Smooth((clip.Length - t) / ShotOut)) * PoseMath.Smooth(fade);
        Lay(clip, time, ShotLayer, w, w, step.Frame.Clips.FullBody[_shot] ? w : 0);
        if (_shot is (ClipTable.HighBlock or ClipTable.ScissorBlock) && step.Frame.Config.SquareTorso > 0)
            ArmsShapes.SquareTorso(pose, step.Frame.Config.SquareTorso);

        return true;
    }

    /// <summary>
    /// A new clip from the request starts at its age.
    /// </summary>
    void Restart(in ArmsStep step)
    {
        var request = step.Request;
        if (request.Clip < 0 || request.ClipSeq == _shotSeq) return;

        (_shot, _shotSeq, _shotMode, _yieldSeq) = (request.Clip, request.ClipSeq, request.ClipMode, request.YieldSeq);
        _shotStart = step.Now - request.ClipAge - step.Since;
        _yieldAt = double.NaN;
        Array.Clear(_memory[ShotLayer]);
    }

    bool Yields(in ArmsStep step)
    {
        var request = step.Request;
        bool foreignMode = step.Mode != _shotMode && step.Mode != PoseMode.Mirror && !(step.Mode == PoseMode.Block && ClipTable.IsBlock(_shot));
        bool heldEnded = ClipTable.IsHeld(_shot) && step.Mode != PoseMode.Block;
        return foreignMode || heldEnded || request.YieldSeq != _yieldSeq || request.Foreign || request.Reaction != 0 || request.Down;
    }

    #endregion

    #region Holds

    /// <summary>
    /// The run and jog holds: wanting the jog at 30 units a second (25 once jogging) or running; the run's share of the two by the gait
    /// ((speed / run speed - 0.78) / 0.12, at most dt / 0.4 a frame, snapped while neither holds); each only in the mirror mode without a clip,
    /// foreign control (a run under it once it has run <c>foreign control run ms</c>) or a reaction.
    /// </summary>
    void Holds(in ArmsStep step, bool clip)
    {
        var request = step.Request;
        var config = step.Frame.Config;
        _jogging = request.Running || request.Moving && (request.Speed >= 30 || _jogging && request.Speed >= 25);
        bool quiet = step.Mode == PoseMode.Mirror && !clip && request.Reaction == 0;
        bool longRun = !request.Foreign || request.RunSeconds * 1000 >= config.ForeignRunMs;
        bool runOn = config.RunHold && quiet && longRun && (config.JogHold ? _jogging : request.Running);
        bool jogOn = config.JogHold && quiet && !request.Foreign && _jogging;
        bool overlap = step.Mode != PoseMode.Mirror || request.Foreign || request.Reaction != 0;
        _run.Step(runOn, overlap, step.Dt);
        _jog.Step(jogOn, overlap, step.Dt);
        Gait(request, step.Dt);

        float runShare = config.JogHold ? _gait : 1;
        _run.Lay(this, step, PoseMath.Smooth(_run.Weight) * runShare, RunTrailLayer, RunStanceLayer);
        if (config.JogHold) _jog.Lay(this, step, PoseMath.Smooth(_jog.Weight) * (1 - _gait), JogTrailLayer, JogStanceLayer);
    }

    void Gait(in PoseRequest request, float dt)
    {
        float target = request.RunSpeed > 1 ? Math.Clamp((request.Speed / request.RunSpeed - 0.78f) / 0.12f, 0, 1) : request.Running ? 1 : 0;
        if (_run.Weight <= 0 && _jog.Weight <= 0)
        {
            _gait = target;
            return;
        }

        float most = dt / 0.4f;
        _gait += Math.Clamp(target - _gait, -most, most);
    }

    /// <summary>
    /// One of the holds' clips laid by <see cref="RunHold"/>.
    /// </summary>
    public void LayHold(AnimationClip clip, float time, int layer, float arms, float torso) => Lay(clip, time, layer, arms, torso, 0);

    #endregion

    #region Idle and parry

    /// <summary>
    /// The rank's idle stance: armed in the mirror mode, no clip, not running, no foreign control or reaction; in over 0.4 s, out over 0.1 s,
    /// a rank change cross-faded over 0.8 s, looping from its start. The upper body takes the weight, the legs the weight x still (0 over
    /// 0.2 s while moving, back to 1 standing); then the chest keeps the clip's lean.
    /// </summary>
    void Idle(in ArmsStep step, bool clip)
    {
        var request = step.Request;
        var config = step.Frame.Config;
        int stance = request.Rank is >= 1 and <= 5 ? ClipTable.FirstStance + request.Rank - 1 : -1;
        bool on = config.IdleStances && request.Armed && step.Mode == PoseMode.Mirror && !clip && !request.Running && !request.Foreign
            && request.Reaction == 0 && stance >= 0;
        if (stance != _idle && stance >= 0) Change(stance, step.Now);

        float dt = step.Dt;
        _idleWeight = Math.Clamp(_idleWeight + (on ? dt / IdleIn : -dt / IdleOut), 0, 1);
        _idleOldWeight = Math.Clamp(_idleOldWeight - dt / IdleOut, 0, 1);
        _idleCross = MathF.Min(1, _idleCross + dt / IdleCross);
        _still = Math.Clamp(_still + (request.Moving ? -dt : dt) / StillFade, 0, 1);

        float now = PoseMath.Smooth(_idleWeight) * PoseMath.Smooth(_idleCross);
        float old = PoseMath.Smooth(_idleOldWeight) * (1 - PoseMath.Smooth(_idleCross));
        LayIdle(step, _idleOld, _idleOldStart, old, IdleOldLayer);
        LayIdle(step, _idle, _idleStart, now, IdleLayer);
    }

    void Change(int stance, double now)
    {
        if (_idle >= 0 && _idleWeight > 0) (_idleOld, _idleOldStart, _idleOldWeight, _idleCross) = (_idle, _idleStart, _idleWeight, 0);

        (_idle, _idleStart) = (stance, now);
    }

    void LayIdle(in ArmsStep step, int stance, double start, float w, int layer)
    {
        if (stance < 0 || w <= 0 || step.Frame.Clips.Clips[stance] is not { Length: > 0 } clip) return;

        float time = (float)((step.Now - start) % clip.Length);
        Lay(clip, time, layer, w, w, w * _still);
        if (step.Frame.Config.LeanCarry) ArmsShapes.LeanCarry(pose, clip, time, w);
    }

    /// <summary>
    /// The second blade's parry pose: p = age / <c>parry_ms</c>, an envelope rising to 0.2, held to 0.6, falling to 1 (smoothstepped), times
    /// <c>parry_pose</c>; no clip, not striking or lefty, not down. A kept block pose (picked by the parry's tick / 7) mirrored onto the left
    /// arm, else the left arm swung up and out.
    /// </summary>
    void Parry(in ArmsStep step, bool clip)
    {
        var request = step.Request;
        var config = step.Frame.Config;
        if (clip || config.ParryPose <= 0 || config.ParryMs <= 0 || request.ParryAge < 0 || request.Down) return;
        if (step.Mode is PoseMode.Swap or PoseMode.Twin or PoseMode.Lefty) return;

        float p = (request.ParryAge + step.Since) * 1000 / config.ParryMs;
        if (p >= 1) return;

        float e = p < ParryRise ? p / ParryRise : p < ParryHold ? 1 : 1 - (p - ParryHold) / ParryFall;
        float w = config.ParryPose * PoseMath.Smooth(e);
        var kept = pose.Kept;
        if (kept.Count > 0) ArmsShapes.ParryBlockPose(pose, kept[(int)(Math.Abs(request.ParryTick / 7) % kept.Count)], w);
        else ArmsShapes.ParrySwing(pose, w);
    }

    #endregion
}

/// <summary>
/// A run or jog hold (the original's trail and stance clips over the upper body): its weight ramps in at dt / 0.15 and out at dt / 0.15
/// (dt / 0.1 while an attack, a mode 1 to 4, foreign control or a reaction overlaps); its phase locked to the game's lower-body run track
/// when it plays (weight 0.985 to lock, 0.96 to stay; drift over 0.08 corrected at up to dt / 0.1), else running free. The trail takes the
/// arms at the weight and the torso at <c>run_hold_free_weight</c> x the weight while unlocked; the stance clip (stances 1 to 3) ramps at
/// 4 a second while locked and carries its pelvis lean onto the spine.
/// </summary>
sealed class RunHold(int trail, int firstStance, string lockTrack)
{
    const float RampIn = 0.15f, RampOut = 0.15f, OverlapOut = 0.1f, StanceRate = 4;
    const float LockWeight = 0.985f, StayWeight = 0.96f, Drift = 0.08f, DriftRate = 0.1f;

    public float Weight { get; private set; }

    float _phase, _stance;
    bool _locked;

    public void Reset() => (Weight, _phase, _stance, _locked) = (0, 0, 0, false);

    public void Step(bool on, bool overlap, float dt)
    {
        float rate = on ? dt / RampIn : -dt / (overlap ? OverlapOut : RampOut);
        Weight = Math.Clamp(Weight + rate, 0, 1);
    }

    public void Lay(ArmsLayers layers, in ArmsStep step, float w, int trailLayer, int stanceLayer)
    {
        var clips = step.Frame.Clips;
        if (clips.Clips[trail] is not { Length: > 0 } clip) return;

        Phase(step, clip.Length);
        if (w <= 0) return;

        var config = step.Frame.Config;
        layers.LayHold(clip, _phase * clip.Length, trailLayer, w, _locked ? w : config.RunHoldFreeWeight * w);
        _stance = Math.Clamp(_stance + (_locked ? StanceRate : -StanceRate) * step.Dt, 0, 1);
        int stance = step.Request.RunStance;
        if (stance is < 1 or > 3 || _stance <= 0 || clips.Clips[firstStance + stance - 1] is not { Length: > 0 } pose) return;

        float time = _phase * pose.Length;
        layers.LayHold(pose, time, stanceLayer, _stance * w, _stance * w);
        ArmsShapes.PelvisLean(layers.Pose, pose, time, _stance * w);
    }

    /// <summary>
    /// The phase (0 to 1): the game's run track's when it plays at weight, drift corrected; else free at dt / length.
    /// </summary>
    void Phase(in ArmsStep step, float length)
    {
        _phase = Wrap(_phase + step.Dt / length);
        float? game = GamePhase(step.Frame.Layers, _locked ? StayWeight : LockWeight);
        _locked = game is not null;
        if (game is not { } target) return;

        float diff = Wrap(target - _phase + 0.5f) - 0.5f;
        if (MathF.Abs(diff) <= Drift) _phase = target;
        else _phase = Wrap(_phase + Math.Clamp(diff, -step.Dt / DriftRate, step.Dt / DriftRate));
    }

    float? GamePhase(ReadOnlySpan<ActiveLayer> layers, float least)
    {
        foreach (var layer in layers)
        {
            var clip = layer.Def.Clip;
            if (layer.Weight < least || clip.Length <= 0 || !string.Equals(clip.Name, lockTrack, StringComparison.OrdinalIgnoreCase)) continue;

            return Wrap(layer.Time / clip.Length);
        }

        return null;
    }

    static float Wrap(float x) => x - MathF.Floor(x);
}
