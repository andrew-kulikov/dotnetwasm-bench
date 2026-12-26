using System.Runtime.InteropServices.JavaScript;

abstract partial class MemoryBenchmark : Benchmark
{
    int previous, growthSteps, firstGrowthMiB;
    protected virtual int? LiveMiB => null;

    [JSImport("globalThis.wasmCapacity")]
    internal static partial int Capacity();

    public override void StartSampling() => previous = Capacity();

    public override void AfterSample()
    {
        int now = Capacity();
        if (now > previous && growthSteps++ == 0)
            firstGrowthMiB = LiveMiB ?? 0;
        previous = now;
    }

    public override string Report()
    {
        string extra = $",\"growth_steps\":{growthSteps}";
        if (LiveMiB.HasValue)
            extra += $",\"first_growth_mib\":{firstGrowthMiB}";

        // Mono does not expose CoreCLR's GC configuration.
        if (GC.GetConfigurationVariables().TryGetValue("GCConserveMem", out var conserve))
        {
            var info = GC.GetGCMemoryInfo();
            extra += $$""", "gc_conserve":{{conserve}},"gc_committed":{{info.TotalCommittedBytes}},"gc_fragmented":{{info.FragmentedBytes}}""";
        }
        return extra;
    }
}
