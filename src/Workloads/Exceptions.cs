static class Workload
{
    public static ValueTask<int> Run()
    {
        int caught = 0;
        for (int i = 0; i < 100; i++)
        {
            try { throw new InvalidOperationException("Benchmark"); }
            catch (InvalidOperationException) { caught++; }
        }
        return new(caught);
    }
}
