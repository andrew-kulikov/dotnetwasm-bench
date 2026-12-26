public class GenericClass<T>
{
    public bool Compare<R>() => typeof(R) == typeof(T);
}

static class Types
{
    public static Type Get(int index) =>
        typeof(Types).Assembly.GetType($"TestClass{index % 10_000}", throwOnError: true)!;
}
