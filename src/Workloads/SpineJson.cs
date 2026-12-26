using Spine;

sealed class Workload : SpineBenchmark
{
    SkeletonJson loader = null!;
    public override async ValueTask Setup(RunConfig config) => loader = new SkeletonJson(await Load("json"));

    public override ValueTask<int> Run(RunConfig config)
    {
        using var stream = new MemoryStream(Input, writable: false);
        using var reader = new StreamReader(stream);
        return new(Checksum(loader.ReadSkeletonData(reader)));
    }
}
