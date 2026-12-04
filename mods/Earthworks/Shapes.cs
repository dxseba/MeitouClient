using System.Numerics;
using Meitou.Data.World;

namespace Meitou.Earthworks;

/// <summary>A shaped project: its patch, or why it was refused; and its deepest cut and highest fill (units).</summary>
sealed record Shape(TerrainPatch? Patch, string? Refusal, float Cut, float Fill)
{
    public static Shape Refused(string why) => new(null, why, 0, 0);
}

/// <summary>
/// The original's ground shapes for a Leveling and a Passage, from the ground in force (README "Shaping"): heights worked out on every second
/// heightmap sample (the 36-unit physics grid), the samples between them halved from their neighbours, and only the project's footprint owned.
/// </summary>
static class Shapes
{
    const float Origin = WorldLayout.HalfWorldSize;
    const float Spacing = WorldLayout.SampleSpacing;
    const float Node = 2 * Spacing;
    const float Apron = 72;
    const float RoadBank = 72;
    const float RoadEnd = 36;

    /// <summary>tan 35°: the steepest Passage.</summary>
    const float MaxGrade = 0.70020754f;

    static readonly float Scale = WorldLayout.MaxHeight / ushort.MaxValue;

    /// <summary>The ground in force: heights at points and raw samples of a window (columns, rows, from column, row).</summary>
    public interface IGround
    {
        float HeightAt(float x, float z);

        ushort[] Read(int column0, int row0, int columns, int rows);
    }

    /// <summary>
    /// The shape of <paramref name="project"/> (its <see cref="Project.Target"/> is used when not automatic), over the ground
    /// <paramref name="ground"/>; a Leveling keeps the floors of <paramref name="levels"/> outside its own rectangle.
    /// </summary>
    public static (Project Project, Shape Shape) Make(Project project, IGround ground, IReadOnlyList<Project> levels)
    {
        bool road = project.Kind == ProjectKind.Passage;
        if (road) project = project with { Centre = new Vector2(Round(project.Centre.X / Node), Round(project.Centre.Y / Node)) * Node };

        var plan = Plan(project, ground);
        if (plan.Refusal is { } refusal) return (project, Shape.Refused(refusal));

        project = project with { Target = plan.Target };
        var window = Window(project);
        if (window is not { } w) return (project, Shape.Refused("it reaches past the edge of the map"));

        var under = ground.Read(w.Column0, w.Row0, w.Columns, w.Rows);
        List<Project> keep = road ? [] : levels.Where(l => l.Site != project.Site && l.Kind == ProjectKind.Leveling).ToList();
        var shaper = new Shaper(project, plan, w, under, keep);
        return (project, shaper.Run());
    }

    /// <summary>The floor's height (a Passage: its ends' heights), rounded to a raw step; or why the project cannot be shaped.</summary>
    static (float Target, float Start, float End, string? Refusal) Plan(Project p, IGround ground)
    {
        float start = 0, end = 0, target = p.Target;
        if (p.Kind == ProjectKind.Passage)
        {
            var half = p.Along * (p.Depth / 2);
            start = ground.HeightAt(p.Centre.X - half.X, p.Centre.Y - half.Y);
            end = ground.HeightAt(p.Centre.X + half.X, p.Centre.Y + half.Y);
            target = (start + end) / 2;
            if (MathF.Abs(end - start) / p.Depth > MaxGrade) return (0, 0, 0, "steeper than 35°");
        }
        else if (p.Auto)
        {
            target = ground.HeightAt(p.Centre.X, p.Centre.Y);
        }

        if (!(target >= 0 && target <= WorldLayout.MaxHeight)) return (0, 0, 0, "its height is outside the map's");

        return (Snap(target), start, end, null);
    }

    /// <summary>The window of samples the project touches, its corners on the 36-unit grid; null past the map's edge.</summary>
    static (int Column0, int Row0, int Columns, int Rows)? Window(Project p)
    {
        bool road = p.Kind == ProjectKind.Passage;
        float along = p.Depth / 2 + (road ? RoadEnd : Apron), across = p.Width / 2 + (road ? RoadBank : Apron);
        float rx = MathF.Abs(p.Along.X) * along + MathF.Abs(p.Across.X) * across;
        float rz = MathF.Abs(p.Along.Y) * along + MathF.Abs(p.Across.Y) * across;
        int x0 = (int)MathF.Floor((p.Centre.X - rx + Origin) / Node) * 2, x1 = (int)MathF.Ceiling((p.Centre.X + rx + Origin) / Node) * 2;
        int z0 = (int)MathF.Floor((p.Centre.Y - rz + Origin) / Node) * 2, z1 = (int)MathF.Ceiling((p.Centre.Y + rz + Origin) / Node) * 2;
        if (x0 < 0 || z0 < 0 || x1 >= WorldLayout.HeightmapSize || z1 >= WorldLayout.HeightmapSize) return null;
        if (x1 - x0 + 1 > TerrainPatch.MaxSide || z1 - z0 + 1 > TerrainPatch.MaxSide) return null;

        return (x0, z0, x1 - x0 + 1, z1 - z0 + 1);
    }

    /// <summary>A floor height rounded to a raw heightmap step (the original rounds its target so).</summary>
    public static float Snap(float height) => Round(height / Scale) * Scale;

    /// <summary>Rounded half away from zero, as C's <c>roundf</c> the original uses.</summary>
    static float Round(float value) => MathF.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>The weight of a bank: 1 at its foot inside, 0 past it (smoothstep of <paramref name="t"/>).</summary>
    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Shapes one project's window of samples.</summary>
    sealed class Shaper(Project p, (float Target, float Start, float End, string? Refusal) plan, (int Column0, int Row0, int Columns, int Rows) w,
        ushort[] under, List<Project> keep)
    {
        readonly ushort[] _raw = (ushort[])under.Clone();
        readonly bool _road = p.Kind == ProjectKind.Passage;
        float _cut, _fill;

        public Shape Run()
        {
            ShapeNodes();
            FillBetween();
            var owned = Own();
            var patch = new TerrainPatch(p.Id, w.Column0, w.Row0, w.Columns, w.Rows, _raw, owned);
            return new Shape(patch, null, _cut, _fill);
        }

        Vector2 At(int i, int j) => new(-Origin + (w.Column0 + i) * Spacing, -Origin + (w.Row0 + j) * Spacing);

        /// <summary>The heights on the 36-unit grid (every second sample): the floor and its bank, a road and its banks.</summary>
        void ShapeNodes()
        {
            for (int j = 0; j < w.Rows; j += 2)
            {
                for (int i = 0; i < w.Columns; i += 2)
                {
                    int k = j * w.Columns + i;
                    float old = under[k] * Scale, shaped = Height(At(i, j), old);
                    _raw[k] = (ushort)Math.Clamp(Round(shaped / Scale), 0, ushort.MaxValue);
                    _cut = MathF.Max(_cut, old - shaped);
                    _fill = MathF.Max(_fill, shaped - old);
                }
            }
        }

        float Height(Vector2 at, float old)
        {
            var (u, v) = p.Local(at);
            if (_road)
            {
                float road = plan.Start + (plan.End - plan.Start) * Math.Clamp(u / p.Depth + .5f, 0, 1);
                float weight = (1 - Smooth((MathF.Abs(v) - p.Width / 2) / RoadBank)) * (1 - Smooth((MathF.Abs(u) - p.Depth / 2) / RoadEnd));
                return old + (road - old) * weight;
            }

            float d = Outside(u, v);
            float a = Supports(at) ? 1 : 1 - Smooth(MathF.Max(d, 0) / Apron);
            if (d > 0 && Kept(at)) return old;

            return old + (plan.Target - old) * a;
        }

        /// <summary>How far outside the floor's rectangle (negative inside).</summary>
        float Outside(float u, float v) => MathF.Max(MathF.Abs(v) - p.Width / 2, MathF.Abs(u) - p.Depth / 2);

        /// <summary>
        /// Whether the 72-unit square of physics cells round grid point <paramref name="at"/> overlaps the floor (separating axes).
        /// </summary>
        bool Supports(Vector2 at)
        {
            foreach (var axis in (Vector2[])[Vector2.UnitX, Vector2.UnitY, p.Across, p.Along])
            {
                float gap = MathF.Abs(Vector2.Dot(at - p.Centre, axis));
                if (gap > p.Reach(axis) + Node * (MathF.Abs(axis.X) + MathF.Abs(axis.Y))) return false;
            }

            return true;
        }

        /// <summary>Whether another Leveling's floor holds <paramref name="at"/>.</summary>
        bool Kept(Vector2 at) => keep.Any(l => l.Contains(at));

        /// <summary>
        /// The samples between grid points: halved from their two neighbours along the row, the column, or the (i, j)–(i+1, j+1) diagonal.
        /// </summary>
        void FillBetween()
        {
            int n = w.Columns;
            for (int j = 0; j < w.Rows; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (i % 2 == 0 && j % 2 == 0) continue;

                    int ii = i & ~1, jj = j & ~1, a = jj * n + ii;
                    int b = j % 2 == 0 ? a + 2 : i % 2 == 0 ? a + 2 * n : a + 2 * n + 2;
                    _raw[j * n + i] = (ushort)Round((_raw[a] + _raw[b]) * .5f);
                }
            }
        }

        /// <summary>
        /// Which samples the project owns: a Leveling's floor and the 72 units round it (not another Leveling's floor outside its own), a
        /// Passage's road with 72 units of bank on each side and 36 past each end. The others keep the ground under the patch.
        /// </summary>
        bool[] Own()
        {
            var owned = new bool[_raw.Length];
            for (int j = 0; j < w.Rows; j++)
            {
                for (int i = 0; i < w.Columns; i++)
                {
                    var at = At(i, j);
                    var (u, v) = p.Local(at);
                    bool mine = _road ? MathF.Abs(u) < p.Depth / 2 + RoadEnd && MathF.Abs(v) < p.Width / 2 + RoadBank
                        : Outside(u, v) < Apron && !(Outside(u, v) > 0 && Kept(at));
                    int k = j * w.Columns + i;
                    owned[k] = mine;
                    if (!mine) _raw[k] = under[k];
                }
            }

            return owned;
        }
    }
}
