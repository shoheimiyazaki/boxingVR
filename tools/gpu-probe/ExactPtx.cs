using System.Reflection;
using System.Text.RegularExpressions;
using ILGPU.Backends;
using ILGPU.Backends.EntryPoints;
using ILGPU.Backends.PTX;
using ILGPU.Runtime;

namespace GpuProbe;

/// <summary>
/// ILGPU 1.5.3 の PTX は単精度・倍精度の掛け算・足し算を丸めの指定なし（<c>mul.f32</c>・<c>add.f32</c>）で出す。PTX の決まりでは、
/// 丸めの指定が無い掛け算と足し算は ptxas が融合積和（FMA）にまとめてよい（既定でまとめる）ので、CPU の値と 1 ULP ずれる。
/// 丸めを明示した <c>.rn</c> の命令はまとめられない（PTX ISA「mul/add: .rn ... not contracted」）ので、出てきた PTX の
/// <c>mul/add/sub.f32|f64</c> を <c>.rn</c> 付きに書き換えてから読み込む。割り算は ILGPU が既に <c>div.rn</c>（正しく丸める）で出す。
/// </summary>
internal static partial class ExactPtx
{
    [GeneratedRegex(@"\b(mul|add|sub)((?:\.ftz)?(?:\.sat)?)\.(f32|f64)\b")]
    private static partial Regex Unrounded();

    public static string Patch(string ptx) => Unrounded().Replace(ptx, "$1.rn$2.$3");

    /// <summary>CUDA なら書き換えた PTX で、ほかの装置ならそのまま、自動の群の大きさで流れ付きのカーネルを読む。</summary>
    public static TDelegate Load<TDelegate>(Accelerator accelerator, MethodInfo method)
        where TDelegate : Delegate =>
        accelerator.LoadAutoGroupedKernel(Compile(accelerator, EntryPointDescription.FromImplicitlyGroupedKernel(method))).CreateLauncherDelegate<TDelegate>();

    /// <summary>群の大きさを決めて回すカーネル（<c>Group.Barrier</c> を使う）を、同じく書き換えた PTX で読む。</summary>
    public static TDelegate LoadGrouped<TDelegate>(Accelerator accelerator, MethodInfo method)
        where TDelegate : Delegate =>
        accelerator.LoadKernel(Compile(accelerator, EntryPointDescription.FromExplicitlyGroupedKernel(method))).CreateLauncherDelegate<TDelegate>();

    private static CompiledKernel Compile(Accelerator accelerator, EntryPointDescription entry)
    {
        var compiled = accelerator.GetBackend().Compile(entry, default);
        if (compiled is PTXCompiledKernel ptx)
        {
            // 1.5.3 では作り手と EntryPoint が internal（XML の説明には public とある）。同じ値で PTX だけを差し替える。
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var entryPoint = typeof(CompiledKernel).GetProperty("EntryPoint", Any)!.GetValue(ptx);
            var ctor = typeof(PTXCompiledKernel).GetConstructors(Any).Single(c => c.GetParameters().Length == 4);
            compiled = (CompiledKernel)ctor.Invoke([accelerator.Context, entryPoint, ptx.Info, Patch(ptx.PTXAssembly)]);
        }

        return compiled;
    }
}
