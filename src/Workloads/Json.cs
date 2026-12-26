using System.Text.Json;

sealed class Workload : Benchmark
{
    static readonly TestDto[] Items = JsonData.Create();

    public override ValueTask<int> Run(RunConfig config)
    {
        var type = JsonData.Default.TestDtoArray;
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(Items, type);
        var items = JsonSerializer.Deserialize(bytes, type)!;
        return new(items[^1].Value);
    }
}
