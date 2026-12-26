abstract class Benchmark
{
    public virtual ValueTask Setup(RunConfig config) => default;
    public abstract ValueTask<int> Run(RunConfig config);
    public virtual void StartSampling() { }
    public virtual void AfterSample() { }
    public virtual string Report() => "";
}
