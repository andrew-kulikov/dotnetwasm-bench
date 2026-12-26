using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;

public static partial class Benchmarks
{
    public static void Main() { }

    [JSExport]
    public static async Task<string> Run(int warmup, int samples, int batch)
    {
        var config = new RunConfig(warmup, samples, batch);
        var workload = new Workload();
        await workload.Setup(config);

        var times = new double[samples];
        for (int i = 0; i < warmup; i++)
            for (int j = 0; j < batch; j++)
                await workload.Run(config);

        GC.Collect();
        workload.StartSampling();
        long before = GC.GetTotalMemory(false);
        long peak = before;
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        long allocated = GC.GetTotalAllocatedBytes(true);
        int checksum = 0;
        for (int i = 0; i < samples; i++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int j = 0; j < batch; j++)
                checksum = unchecked(checksum * 31 + await workload.Run(config));
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds / batch;
            workload.AfterSample();
            peak = Math.Max(peak, GC.GetTotalMemory(false));
        }

        allocated = GC.GetTotalAllocatedBytes(true) - allocated;
        gc0 = GC.CollectionCount(0) - gc0;
        gc1 = GC.CollectionCount(1) - gc1;
        gc2 = GC.CollectionCount(2) - gc2;
        GC.Collect();
        long retained = GC.GetTotalMemory(false) - before;
        return $$"""
            {"runtime":"{{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}}",
             "times_ms":[{{string.Join(',', times)}}],"checksum":{{checksum}},
             "allocated_bytes":{{allocated}},"managed_before":{{before}},"managed_peak":{{peak}},
             "retained_delta":{{retained}},"gc0":{{gc0}},"gc1":{{gc1}},"gc2":{{gc2}}{{workload.Report()}}}
            """;
    }
}
