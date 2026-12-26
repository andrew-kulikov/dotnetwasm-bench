using Spine;

static partial class Workload
{
    static SkeletonBinary loader = null!;
    public static async Task Setup() => loader = new SkeletonBinary(await Load("skel"));

    public static ValueTask<int> Run()
    {
        using var stream = new MemoryStream(input, writable: false);
        return new(Checksum(loader.ReadSkeletonData(stream)));
    }
}
