using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Meitou.Brutality;

/// <summary>
/// Compiles the mod's methods ahead of their first call, on two background threads below normal priority. The game runs without tiered
/// compilation, so a method is compiled once, fully optimised, when first called, and Meitou's own warm-up covers only its assemblies: the
/// mod's first hit, cut, wound build and effect each compiled their code inside a frame, the hitches players saw as the camera stuttering
/// in fights. Generic methods and methods of generic types are left out, as in Meitou's warm-up; <c>--no-precompile</c> turns it off too.
/// </summary>
internal static class StockJitWarmup
{
    internal static void Start()
    {
        if (Environment.GetCommandLineArgs().Contains("--no-precompile", StringComparer.Ordinal)) return;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var watch = Stopwatch.StartNew();
        var queue = new ConcurrentQueue<MethodBase>();
        Type[] types;
        try { types = typeof(StockJitWarmup).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = [.. e.Types.OfType<Type>()]; }
        foreach (var type in types)
        {
            if (type.ContainsGenericParameters) continue;
            MethodBase[] methods;
            try { methods = [.. type.GetMethods(all), .. type.GetConstructors(all)]; }
            catch (Exception) { continue; }
            foreach (var method in methods)
                if (!method.IsAbstract && !method.ContainsGenericParameters
                    && (method.MethodImplementationFlags & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0
                    && (method.Attributes & MethodAttributes.PinvokeImpl) == 0)
                    queue.Enqueue(method);
        }
        int compiled = 0, running = 2;
        for (int t = 0; t < 2; t++)
        {
            var thread = new Thread(() =>
            {
                while (queue.TryDequeue(out var method))
                {
                    try { RuntimeHelpers.PrepareMethod(method.MethodHandle); Interlocked.Increment(ref compiled); }
                    catch (Exception) { }
                }
                if (Interlocked.Decrement(ref running) == 0)
                    Console.WriteLine($"Brutality {compiled} methods compiled ahead in {watch.Elapsed.TotalSeconds:0.0} s");
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Brutality jit warm-up" };
            thread.Start();
        }
    }
}
