namespace Meitou.BerserkMeitou;

/// <summary>
/// Which armour piece covers a point, shared by the armour split (MeshEdits.FerneseArmourPieces) and the body's part map (PartMap) so each piece hides exactly
/// the body under it. Arms and hands go with the body armour; the rest is cut by bind-pose height: boots below the knee, legs below the waist, body above.
/// The body is hidden up to <see cref="BodyMargin"/> below each cut, so the armour's edge always overlaps the skin.
/// </summary>
static class BodyRegions
{
    public enum Region { None, Torso, Arms, Hips, Shins }

    /// <summary>The greaves' top (her calf armour reaches Y 5.3) and the tassets' (below the navel; the belt and belly plates are the body armour's).</summary>
    public const float KneeY = 5.0f, WaistY = 10.6f, BodyMargin = 0.12f;

    /// <summary>The greaves' rim stands off the knee, so the skin under it must reach well down inside, or the gap between them shows.</summary>
    public const float KneeMargin = 0.6f;

    /// <remarks>
    /// The body's own neck goes with the body armour: her head brings a whole neck of its own down under the collar (to Y 15.9). Left showing, the
    /// body's neck rim stayed while the skin under it was hidden, and the triangles between stretched into a strip under her jaw.
    /// </remarks>
    /// <param name="bone">The point's heaviest bone.</param>
    /// <param name="margin">0 for the armour, <see cref="BodyMargin"/> for the body under it.</param>
    public static Region Of(string bone, float y, float margin)
    {
        if (bone.Length == 0 || bone.Contains("Head")) return Region.None;
        if (bone.Contains("Neck")) return margin > 0 ? Region.Torso : Region.None;
        return IsArm(bone) ? Region.Arms : ByHeight(y, margin);
    }

    public static bool IsArm(string bone) =>
        bone.Contains("Hand") || bone.Contains("Finger") || bone.Contains("Forearm") || bone.Contains("UpperArm") || bone.Contains("Clavicle");

    public static Region ByHeight(float y, float margin) =>
        y < KneeY - (margin > 0 ? KneeMargin : 0) ? Region.Shins : y < WaistY - margin ? Region.Hips : Region.Torso;
}
