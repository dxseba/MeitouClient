using System.Collections.Concurrent;
using System.Reflection;
using HarmonyLib;

namespace Meitou.Brutality;

/// <summary>Resolves the feature owners extracted from the master client host.</summary>
internal static class StockHostParts
{
    static readonly Type host = AccessTools.TypeByName("Meitou.Game.GameHost") ?? throw new TypeLoadException("GameHost");
    static readonly ConcurrentDictionary<Type, FieldInfo> owners = new();
    static readonly FieldInfo saves = Field(host, "Saves"), epoch = Field(saves.FieldType, "WorldEpoch");

    internal static readonly FieldInfo Decapitation = Field(host, "Decapitation");
    internal static readonly FieldInfo Debris = Field(host, "Debris");
    internal static readonly FieldInfo GroundItems = Field(host, "GroundItemSync");

    internal static int WorldEpoch(object instance) => (int)epoch.GetValue(saves.GetValue(instance))!;

    internal static object? HostOf(object feature) => owners.GetOrAdd(feature.GetType(), static type => Field(type, "<host>P")).GetValue(feature);

    static readonly ConcurrentDictionary<Type, FieldInfo?> partFields = new();

    /// <summary>A host method, or, on Meitou builds that moved it into one of the host's parts (the character feed, the frame runner,
    /// the camera sync), the method on that part.</summary>
    internal static MethodInfo Method(string name, params Type[]? args)
    {
        if (AccessTools.Method(host, name, args) is { } own) return own;
        foreach (var field in AccessTools.GetDeclaredFields(host))
            if (field.FieldType.Namespace?.StartsWith("Meitou", StringComparison.Ordinal) == true && !field.FieldType.IsValueType
                && AccessTools.DeclaredMethod(field.FieldType, name, args) is { } moved) return moved;
        throw new MissingMethodException(host.FullName, name);
    }

    /// <summary>The object to call <paramref name="method"/> on: the host, or its part that declares the method.</summary>
    internal static object Target(object hostInstance, MethodInfo method)
    {
        if (method.DeclaringType is not { } owner || owner.IsInstanceOfType(hostInstance)) return hostInstance;
        return partFields.GetOrAdd(owner, static part => AccessTools.GetDeclaredFields(host).FirstOrDefault(f => f.FieldType == part))
            ?.GetValue(hostInstance) ?? hostInstance;
    }

    /// <summary>The host a patched method ran on: the instance itself when it is the host, otherwise the host its part belongs to.</summary>
    internal static object Host(object instance) => host.IsInstanceOfType(instance) ? instance : HostOf(instance) ?? instance;

    internal static FieldInfo Field(Type type, string name) => AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);

    internal static PropertyInfo Property(Type type, string name) => AccessTools.Property(type, name) ?? throw new MissingMemberException(type.FullName, name);
}
