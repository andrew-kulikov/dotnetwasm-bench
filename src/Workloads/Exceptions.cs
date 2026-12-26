sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        int caught = 0;
        for (int i = 0; i < 100; i++)
        {
            try { throw new InvalidOperationException("Benchmark"); }
            catch (InvalidOperationException) { caught++; }
        }
        return new(caught);
    }
}
