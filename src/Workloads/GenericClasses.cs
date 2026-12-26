static class Workload
{
    public static ValueTask<int> Run()
    {
        int created = 0;
        for (int i = 0; i < 10_000; i++)
        {
            var type = typeof(GenericClass<>).MakeGenericType(Types.Get(i));
            if (Activator.CreateInstance(type) != null)
                created++;
        }
        return new(created);
    }
}
