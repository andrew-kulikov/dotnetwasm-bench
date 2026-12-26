sealed class Workload : MemoryBenchmark
{
    const int BlockMiB = 8;
    readonly byte[][] Blocks = new byte[64][];
    static bool started;
    int count;

    public override ValueTask Setup(RunConfig config)
    {
        if (config != new RunConfig(0, Blocks.Length, 1) || started)
            throw new InvalidOperationException("HeapGrowth needs a fresh page with warmup=0, samples=64 and batch=1.");
        started = true;
        return default;
    }

    public override ValueTask<int> Run(RunConfig config)
    {
        var block = new byte[BlockMiB * 1024 * 1024];
        Blocks[count++] = block;
        // Touch every 4 KiB and keep all blocks alive through the final collection.
        for (int i = 0; i < block.Length; i += 4096)
            block[i] = (byte)count;
        return new(block[0]);
    }

    protected override int? LiveMiB => count * BlockMiB;
}
