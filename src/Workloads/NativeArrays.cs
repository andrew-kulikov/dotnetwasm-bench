using System.Runtime.InteropServices;

static class Workload
{
    public static unsafe ValueTask<int> Run()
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
