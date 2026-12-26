sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        GC.Collect();
        return new(1);
    }
}
