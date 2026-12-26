sealed class Workload : MemoryBenchmark
{
    // Both layouts total 4 MiB per group, with different size classes and lifetimes.
    static readonly int[] LevelA = [64, 192, 768, 3072];
    static readonly int[] LevelB = [32, 96, 384, 512, 1024, 2048];
    byte[][] shared = null!, current = null!;
    int transition;

    static byte[][] Load(int[] sizesKiB, int groups)
    {
        var assets = new byte[groups * sizesKiB.Length][];
        for (int i = 0; i < assets.Length; i++)
        {
            var buffer = new byte[sizesKiB[i % sizesKiB.Length] * 1024];
            for (int offset = 0; offset < buffer.Length; offset += 4096)
                buffer[offset] = (byte)(i + 1);
            assets[i] = buffer;
        }
        return assets;
    }

    public override ValueTask Setup(RunConfig config)
    {
        shared = Load([8192], 16);
        current = Load(LevelA, 32);
        return default;
    }

    public override ValueTask<int> Run(RunConfig config)
    {
        var next = Load(transition++ % 2 == 0 ? LevelB : LevelA, 32);
        // Keep the entire outgoing level until its replacement is ready.
        GC.KeepAlive(current);
        current = next;
        return new(shared[^1][0] + current[^1][^4096]);
    }
}
