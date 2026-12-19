namespace Meitou.Brutality;

internal static class StockHealth
{
    /// <summary>
    /// Whether a part is still short of its full health. The health panel rounds, and a part whose treatment ran out a little early rests a
    /// fraction below its maximum (99.7 shown as 100), so half a point, or 1 % of a larger maximum, still counts as whole.
    /// </summary>
    internal static bool Short(float flesh, float max) => flesh < max - MathF.Max(.5f, max * .01f);
}
