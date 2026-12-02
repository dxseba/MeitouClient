using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace Meitou.Nitoryu;

/// <summary>
/// Nitoryu's blow filter (<see cref="NitoryuSystem.HitLanding"/>) as a system of its own, placed after the combat systems and so before every
/// system anchored at the end. A second-blade blow takes the second weapon's packet whole, so a filter that adds to a blow (Elemental
/// Enchantment's element bonus) must run after it, or its addition is replaced; filters run in system order, which for two systems at the end is
/// the mods' order in <c>mods.cfg</c>. No tick phases.
/// </summary>
sealed class NitoryuBlows(NitoryuSystem system) : ICombatHitFilter
{
    public void HitLanding(World world, ref PendingHit hit) => system.HitLanding(world, ref hit);
}
