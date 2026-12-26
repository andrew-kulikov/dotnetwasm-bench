using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;

sealed class Workload : Benchmark
{
    static readonly HttpClient Client = new();

    public override async ValueTask<int> Run(RunConfig config)
    {
        using var location = JSHost.GlobalThis.GetPropertyAsJSObject("location")!;
        var url = location.GetPropertyAsString("origin") + "/payload.json";
        var text = await Client.GetStringAsync(url);
        return JsonSerializer.Deserialize(text, JsonData.Default.TestDtoArray)!.Length;
    }
}
