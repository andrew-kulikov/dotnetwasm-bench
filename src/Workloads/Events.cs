sealed class Workload : Benchmark
{
    sealed class Signal
    {
        public event Action? Changed;
        public void Raise() => Changed?.Invoke();
    }

    public override ValueTask<int> Run(RunConfig config)
    {
        var signal = new Signal();
        int calls = 0;
        Action first = () => calls++;
        Action second = () => calls += 2;
        for (int i = 0; i < 4096; i++)
        {
            signal.Changed += first;
            signal.Changed += second;
            signal.Raise();
            signal.Changed -= first;
            signal.Changed -= second;
        }
        return new(calls);
    }
}
