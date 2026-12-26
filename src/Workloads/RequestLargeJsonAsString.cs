using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;

static class Workload
{
    static readonly HttpClient Client = new();

    public static async ValueTask<int> Run()
    {
        using var location = JSHost.GlobalThis.GetPropertyAsJSObject("location")!;
        var url = location.GetPropertyAsString("origin") + "/payload.json";
        var text = await Client.GetStringAsync(url);
        return JsonSerializer.Deserialize(text, JsonData.Default.TestDtoArray)!.Length;
    }
}
