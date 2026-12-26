using System.Runtime.InteropServices;

sealed class Workload : Benchmark
{
    public override unsafe ValueTask<int> Run(RunConfig config)
    {
        const int length = 4 * 1024 * 1024;
        byte* data = (byte*)NativeMemory.Alloc(length);
        try
        {
            int sum = 0;
            for (int i = 0; i < length; i++)
                sum += data[i] = (byte)(i * 31);
            return new(sum);
        }
        finally
        {
            NativeMemory.Free(data);
        }
    }
}
