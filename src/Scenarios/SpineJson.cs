using Spine;

static partial class Workload
{
    static SkeletonJson loader = null!;
    public static async Task Setup() => loader = new SkeletonJson(await Load("json"));

    public static ValueTask<int> Run()
    {
        using var stream = new MemoryStream(input, writable: false);
        using var reader = new StreamReader(stream);
        return new(Checksum(loader.ReadSkeletonData(reader)));
    }
}
