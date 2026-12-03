using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.LiveXpBars;

/// <summary>
/// One watched skill's row: its last seen level, when it last grew and how far it has faded in.
/// </summary>
sealed class BarRow(StatsEnumerated stat, string label)
{
    /// <summary>
    /// The skill.
    /// </summary>
    public StatsEnumerated Stat { get; } = stat;

    /// <summary>
    /// Its English label.
    /// </summary>
    public string Label { get; } = label;

    /// <summary>
    /// Its level as last seen.
    /// </summary>
    public float Value { get; set; }

    /// <summary>
    /// Whether it has grown since the character was first seen.
    /// </summary>
    public bool Gained { get; set; }

    /// <summary>
    /// When it last grew (the tracker's clock, s).
    /// </summary>
    public double GainedAt { get; set; }

    /// <summary>
    /// Its opacity, 0 to 1.
    /// </summary>
    public float Alpha { get; set; }
}

/// <summary>
/// The bars' state, kept on the interface's thread each frame: the shown character's levels (<see cref="CharacterSnapshot.AllSkills"/>, the
/// skills window's values), which rows grew, and the rows' fades by real time. A growth is a level above the last seen one by more than 0.00001.
/// Another character, another world or a frame gap over 2 s starts the rows again from the levels then.
/// </summary>
sealed class BarTracker
{
    /// <summary>
    /// The least rise counted as a growth.
    /// </summary>
    const float Growth = 1e-5f;

    /// <summary>
    /// The frame gap after which the levels are taken again without counting a growth (s).
    /// </summary>
    const double GapSeconds = 2;

    /// <summary>
    /// A fade time at or below this is instant (s).
    /// </summary>
    const float Instant = 0.01f;

    /// <summary>
    /// The rows shown in setup mode.
    /// </summary>
    const int SetupRows = 4;

    /// <summary>
    /// The rows in table order.
    /// </summary>
    readonly BarRow[] _rows = [.. SkillTable.Skills.Select(s => new BarRow(s.Stat, s.Label))];

    /// <summary>
    /// The character the rows belong to.
    /// </summary>
    CharacterId? _character;

    /// <summary>
    /// The world the rows belong to.
    /// </summary>
    int _world = -1;

    /// <summary>
    /// Whether the rows hold levels yet.
    /// </summary>
    bool _seeded;

    /// <summary>
    /// The tracker's clock: real seconds of the frames seen.
    /// </summary>
    double _now;

    /// <summary>
    /// The rows in table order.
    /// </summary>
    public IReadOnlyList<BarRow> Rows => _rows;

    /// <summary>
    /// Setup mode (SHIFT+B): the first rows shown in full and the bars draggable.
    /// </summary>
    public bool Setup { get; set; }

    /// <summary>
    /// Whether the bars are drawn this frame.
    /// </summary>
    public bool Shown { get; private set; }

    /// <summary>
    /// The shown character's name (for the detailed log).
    /// </summary>
    public string Character { get; private set; } = "";

    /// <summary>
    /// The frame step: the shown character's levels, the growths and the fades.
    /// </summary>
    public void Frame(ModFrame frame, BarSettings settings)
    {
        double dt = frame.Seconds;
        _now += dt;
        var shown = frame.Shown;
        if (frame.WorldNumber != _world || shown != _character)
        {
            (_world, _character, _seeded) = (frame.WorldNumber, shown, false);
            Clear();
        }

        var character = shown is { } id ? frame.Snapshot.Characters.FirstOrDefault(c => c.Id == id) : null;
        Character = character?.Name ?? "";
        bool squad = settings.HideForSquad && frame.Selected.Count > 1;
        Shown = settings.Enabled && (Setup || (character is { AllSkills.Count: > 0 } && !squad));
        if (character is { AllSkills.Count: > 0 } c) Read(c.AllSkills, dt > GapSeconds);
        if (!Setup) Fade((float)dt, settings);
    }

    /// <summary>
    /// The rows drawn: in setup mode the first four at full opacity, else those not faded out.
    /// </summary>
    public IEnumerable<(BarRow Row, float Alpha)> Visible(float floor) =>
        Setup ? _rows.Take(SetupRows).Select(r => (r, 1f)) : _rows.Where(r => r.Alpha > floor).Select(r => (r, r.Alpha));

    /// <summary>
    /// Takes the levels, marking the rows that grew (none on the first read or after a gap).
    /// </summary>
    void Read(IReadOnlyList<float> skills, bool gap)
    {
        foreach (var row in _rows)
        {
            float value = (int)row.Stat < skills.Count ? skills[(int)row.Stat] : 0;
            if (_seeded && !gap && value > row.Value + Growth)
            {
                row.Gained = true;
                row.GainedAt = _now;
            }

            row.Value = value;
        }

        _seeded = true;
    }

    /// <summary>
    /// Fades each row in while it is held (within the hold time of its last growth, or for good with AlwaysShow), else out.
    /// </summary>
    void Fade(float dt, BarSettings settings)
    {
        float up = settings.FadeInSeconds <= Instant ? 1 : dt / settings.FadeInSeconds;
        float down = settings.FadeOutSeconds <= Instant ? 1 : dt / settings.FadeOutSeconds;
        foreach (var row in _rows)
        {
            bool held = row.Gained && (settings.AlwaysShow || _now - row.GainedAt < settings.HoldSeconds);
            row.Alpha = Math.Clamp(row.Alpha + (held ? up : -down), 0, 1);
        }
    }

    /// <summary>
    /// Forgets every row's growth and fade.
    /// </summary>
    void Clear()
    {
        foreach (var row in _rows)
        {
            row.Gained = false;
            row.Alpha = 0;
        }
    }
}
