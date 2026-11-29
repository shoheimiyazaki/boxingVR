using System.Reflection;
using System.Text.RegularExpressions;
using ILGPU.Backends;
using ILGPU.Backends.EntryPoints;
using ILGPU.Backends.PTX;
using ILGPU.Runtime;

namespace Aigis.Compute;

/// <summary>
/// ILGPU 1.5.3 emits single and double multiplies and adds without a rounding mode (<c>mul.f32</c>, <c>add.f32</c>), which ptxas may fuse
/// into an FMA (and does by default), 1 ulp away from the CPU. Instructions with an explicit <c>.rn</c> are never contracted (PTX ISA), so the
/// PTX's <c>mul/add/sub.f32|f64</c> are rewritten with <c>.rn</c> before loading. Divides are already <c>div.rn</c> (MathMode.Default).
/// From tools/gpu-probe (docs/plans/GPU_VOXEL_PLAN.md §6.2: bit-exact with the CPU over 4 million rotations and cell lookups).
/// </summary>
internal static partial class ExactPtx
{
    [GeneratedRegex(@"\b(mul|add|sub)((?:\.ftz)?(?:\.sat)?)\.(f32|f64)\b")]
    private static partial Regex Unrounded();

    public static string Patch(string ptx) => Unrounded().Replace(ptx, "$1.rn$2.$3");

    /// <summary>An explicitly grouped kernel (one that uses <c>Group.Barrier</c>), from the rewritten PTX on CUDA.</summary>
    public static TDelegate LoadGrouped<TDelegate>(Accelerator accelerator, MethodInfo method)
        where TDelegate : Delegate =>
        accelerator.LoadKernel(Compile(accelerator, EntryPointDescription.FromExplicitlyGroupedKernel(method))).CreateLauncherDelegate<TDelegate>();

    private static CompiledKernel Compile(Accelerator accelerator, EntryPointDescription entry)
    {
        var compiled = accelerator.GetBackend().Compile(entry, default);
        if (compiled is PTXCompiledKernel ptx)
        {
            // In 1.5.3 the constructor and EntryPoint are internal. Same values, only the PTX replaced.
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var entryPoint = typeof(CompiledKernel).GetProperty("EntryPoint", Any)!.GetValue(ptx);
            var ctor = typeof(PTXCompiledKernel).GetConstructors(Any).Single(c => c.GetParameters().Length == 4);
            compiled = (CompiledKernel)ctor.Invoke([accelerator.Context, entryPoint, ptx.Info, Patch(ptx.PTXAssembly)]);
        }

        return compiled;
    }
}
