sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        var data = new byte[4 * 1024 * 1024];
        int sum = 0;
        for (int i = 0; i < data.Length; i++)
            sum += data[i] = (byte)(i * 31);
        GC.KeepAlive(data);
        return new(sum);
    }
}
