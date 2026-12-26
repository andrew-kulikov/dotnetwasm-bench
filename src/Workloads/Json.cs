using System.Text.Json;

static class Workload
{
    static readonly TestDto[] Items = JsonData.Create();

    public static ValueTask<int> Run()
    {
        var type = JsonData.Default.TestDtoArray;
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(Items, type);
        var items = JsonSerializer.Deserialize(bytes, type)!;
        return new(items[^1].Value);
    }
}
