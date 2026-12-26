using System.Text.Json.Serialization;

record TestDto(int Id, string Name, int Value);

[JsonSerializable(typeof(TestDto[]))]
partial class JsonData : JsonSerializerContext
{
    public static TestDto[] Create()
    {
        var items = new TestDto[4096];
        for (int i = 0; i < items.Length; i++)
            items[i] = new(i, $"Test {i}", i);
        return items;
    }
}
