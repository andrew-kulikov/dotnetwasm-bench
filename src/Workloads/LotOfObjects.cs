static class Workload
{
    public static ValueTask<int> Run()
    {
        var objects = new object[100_000];
        for (int i = 0; i < objects.Length; i++)
            objects[i] = new object();
        GC.KeepAlive(objects);
        return new(objects.Length);
    }
}
