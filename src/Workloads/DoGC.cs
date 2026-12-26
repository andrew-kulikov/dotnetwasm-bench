static class Workload
{
    public static ValueTask<int> Run()
    {
        GC.Collect();
        return new(1);
    }
}
