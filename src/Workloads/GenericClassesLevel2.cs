sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        int matches = 0;
        for (int i = 0; i < 10_000; i++)
        {
            var type = typeof(GenericClass<>).MakeGenericType(Types.Get(i));
            var obj = Activator.CreateInstance(type);
            var method = type.GetMethod("Compare")!.MakeGenericMethod(Types.Get(i + i % 2));
            if ((bool)method.Invoke(obj, null)!)
                matches++;
        }
        return new(matches);
    }
}
