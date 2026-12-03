using Meitou.Modding;

namespace Meitou.SimpleCompass;

/// <summary>
/// Port of Simple Compass (Workshop 3771008243, by Nixxen; no licence stated): a small button at the top centre of the screen shows the camera's
/// heading in degrees and as a compass direction; a click steps through its three looks (number and direction, direction only, a wide strip).
/// </summary>
public sealed class SimpleCompassMod : IMod
{
    public void Initialize(ModContext context)
    {
        var compass = new Compass();
        context.AddFrame(compass.Frame);
        context.AddUi(new CompassUi(compass));
        context.Log("Simple Compass initialized");
    }
}
