sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        var objects = new object[100_000];
        for (int i = 0; i < objects.Length; i++)
            objects[i] = new object();
        GC.KeepAlive(objects);
        return new(objects.Length);
    }
}
