using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;

public static partial class Benchmarks
{
    public static void Main() { }

    [JSExport]
    public static async Task<string> Run(int warmup, int samples, int batch)
    {
#if HEAP_GROWTH
        Workload.Start(warmup, samples, batch);
#elif ASSET_CHURN
        Workload.Setup();
#elif SPINE
        await Workload.Setup();
#endif
        var times = new double[samples];
        for (int i = 0; i < warmup; i++)
            for (int j = 0; j < batch; j++)
                await Workload.Run();

        GC.Collect();
#if ASSET_CHURN
        Workload.StartSampling();
#endif
        long before = GC.GetTotalMemory(false);
        long peak = before;
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        long allocated = GC.GetTotalAllocatedBytes(true);
        int checksum = 0;
        for (int i = 0; i < samples; i++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int j = 0; j < batch; j++)
                checksum = unchecked(checksum * 31 + await Workload.Run());
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds / batch;
#if HEAP_GROWTH || ASSET_CHURN
            Workload.RecordCapacity();
#endif
            peak = Math.Max(peak, GC.GetTotalMemory(false));
        }

        allocated = GC.GetTotalAllocatedBytes(true) - allocated;
        gc0 = GC.CollectionCount(0) - gc0;
        gc1 = GC.CollectionCount(1) - gc1;
        gc2 = GC.CollectionCount(2) - gc2;
        GC.Collect();
        long retained = GC.GetTotalMemory(false) - before;
        string extra = "";
#if HEAP_GROWTH || ASSET_CHURN
        extra = Workload.Report();
#endif
#if GC_DIAGNOSTICS
        // Read the final collection only, outside the timed section.
        var info = GC.GetGCMemoryInfo();
        var conserve = GC.GetConfigurationVariables()["GCConserveMem"];
        extra += $$""", "gc_conserve":{{conserve}},"gc_committed":{{info.TotalCommittedBytes}},"gc_fragmented":{{info.FragmentedBytes}}""";
#endif
        return $$"""
            {"runtime":"{{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}}",
             "times_ms":[{{string.Join(',', times)}}],"checksum":{{checksum}},
             "allocated_bytes":{{allocated}},"managed_before":{{before}},"managed_peak":{{peak}},
             "retained_delta":{{retained}},"gc0":{{gc0}},"gc1":{{gc1}},"gc2":{{gc2}}{{extra}}}
            """;
    }
}
