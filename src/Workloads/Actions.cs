sealed class Workload : Benchmark
{
    public override ValueTask<int> Run(RunConfig config)
    {
        var actions = new Action[4096];
        int count = 0;
        for (int i = 0; i < actions.Length; i++)
            actions[i] = new Action(() => count++);
        foreach (var action in actions)
            action();
        return new(count);
    }
}
