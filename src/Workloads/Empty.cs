sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config) => new(0);
}
