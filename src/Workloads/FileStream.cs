using System.Text.Json;

sealed class Workload : Benchmark
{
    static readonly TestDto[] Items = JsonData.Create();

    public override ValueTask<int> Run(RunConfig config)
    {
        var type = JsonData.Default.TestDtoArray;
        using var file = File.Create("snapshot.json");
        JsonSerializer.Serialize(file, Items, type);
        file.Position = 0;
        var items = JsonSerializer.Deserialize(file, type)!;
        return new(items[^1].Value);
    }
}
