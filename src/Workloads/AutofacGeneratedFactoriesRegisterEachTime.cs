static class Workload
{
    public static ValueTask<int> Run()
    {
        var entities = new Entity[100];
        for (int i = 0; i < entities.Length; i++)
        {
            using var container = Factories.Create();
            entities[i] = Factories.Spawn(container);
        }
        GC.KeepAlive(entities);
        return new(entities.Length);
    }
}
