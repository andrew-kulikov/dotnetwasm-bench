using System.Runtime.InteropServices.JavaScript;
using Spine;

static partial class Workload
{
    static byte[] input = null!;

    static async Task<Atlas> Load(string extension)
    {
        using var location = JSHost.GlobalThis.GetPropertyAsJSObject("location")!;
        using var http = new HttpClient { BaseAddress = new Uri(location.GetPropertyAsString("href")!) };
        input = await http.GetByteArrayAsync("raptor-pro." + extension);
        using var reader = new StringReader(await http.GetStringAsync("raptor.atlas"));
        return new Atlas(reader, "", new MetadataOnly());
    }

    static int Checksum(SkeletonData data) =>
        ((data.Bones.Count * 31 + data.Slots.Count) * 31 + data.Skins.Count) * 31 + data.Animations.Count;

    sealed class MetadataOnly : TextureLoader
    {
        public void Load(AtlasPage page, string path) { }
        public void Unload(object texture) { }
    }
}
