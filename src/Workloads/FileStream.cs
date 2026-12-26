using System.Text.Json;

static class Workload
{
    static readonly TestDto[] Items = JsonData.Create();

    public static ValueTask<int> Run()
    {
        var type = JsonData.Default.TestDtoArray;
        using var file = File.Create("snapshot.json");
        JsonSerializer.Serialize(file, Items, type);
        file.Position = 0;
        var items = JsonSerializer.Deserialize(file, type)!;
        return new(items[^1].Value);
    }
}
