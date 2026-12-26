using Spine;

sealed class Workload : SpineBenchmark
{
    SkeletonBinary loader = null!;
    public override async ValueTask Setup(RunConfig config) => loader = new SkeletonBinary(await Load("skel"));

    public override ValueTask<int> Run(RunConfig config)
    {
        using var stream = new MemoryStream(Input, writable: false);
        return new(Checksum(loader.ReadSkeletonData(stream)));
    }
}
