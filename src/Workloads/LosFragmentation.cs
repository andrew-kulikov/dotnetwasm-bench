sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        var blocks = new byte[64][];
        for (int i = 0; i < blocks.Length; i++)
            blocks[i] = new byte[128 * 1024];
        for (int i = 0; i < blocks.Length; i += 2)
            blocks[i] = null!;
        GC.Collect();
        for (int i = 0; i < blocks.Length; i += 2)
            blocks[i] = new byte[160 * 1024];
        GC.KeepAlive(blocks);
        return new(blocks.Length);
    }
}
