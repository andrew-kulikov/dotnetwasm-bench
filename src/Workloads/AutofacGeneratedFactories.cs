sealed class Workload : Benchmark
{
    static readonly Autofac.IContainer Container = Factories.Create();

    public override ValueTask<int> Run(RunConfig config)
    {
        var entities = new Entity[100];
        for (int i = 0; i < entities.Length; i++)
        {
            using var scope = Container.BeginLifetimeScope();
            entities[i] = Factories.Spawn(scope);
        }
        GC.KeepAlive(entities);
        return new(entities.Length);
    }
}
