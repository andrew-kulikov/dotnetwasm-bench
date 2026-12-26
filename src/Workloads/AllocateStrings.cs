sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        var strings = new string[1024];
        int chars = 0;
        for (int i = 0; i < strings.Length; i++)
        {
            strings[i] = new string('a', 1000 + i);
            chars += strings[i].Length;
        }
        GC.KeepAlive(strings);
        return new(chars);
    }
}
