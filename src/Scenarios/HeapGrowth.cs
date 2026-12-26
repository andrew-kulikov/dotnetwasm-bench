using System.Runtime.InteropServices.JavaScript;

static partial class Workload
{
    const int BlockMiB = 8;
    static readonly byte[][] Blocks = new byte[64][];
    static int count, previous, growthSteps, firstGrowthMiB;

    [JSImport("globalThis.wasmCapacity")]
    internal static partial int Capacity();

    public static void Start(int warmup, int samples, int batch)
    {
        if (warmup != 0 || samples != Blocks.Length || batch != 1 || count != 0)
            throw new InvalidOperationException("HeapGrowth needs a fresh page with warmup=0, samples=64 and batch=1.");
        previous = Capacity();
    }

    public static ValueTask<int> Run()
    {
        var block = new byte[BlockMiB * 1024 * 1024];
        Blocks[count++] = block;
        // Touch every 4 KiB and keep all blocks alive through the final collection.
        for (int i = 0; i < block.Length; i += 4096)
            block[i] = (byte)count;
        return new(block[0]);
    }

    public static void RecordCapacity()
    {
        int current = Capacity();
        if (current > previous)
        {
            if (growthSteps++ == 0) firstGrowthMiB = count * BlockMiB;
            previous = current;
        }
    }

    public static string Report() =>
        $",\"growth_steps\":{growthSteps},\"first_growth_mib\":{firstGrowthMiB}";
}
