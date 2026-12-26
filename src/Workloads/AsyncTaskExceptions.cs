sealed class Workload : Benchmark
{
    public override async ValueTask<int> Run(RunConfig config)
    {
        int caught = 0;
        for (int i = 0; i < 10; i++)
        {
            try { await Fail(); }
            catch (InvalidOperationException) { caught++; }
        }
        return caught;
    }

    static async Task Fail()
    {
        await Task.Yield();
        throw new InvalidOperationException("Benchmark");
    }
}
