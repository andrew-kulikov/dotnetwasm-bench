sealed class Workload : Benchmark
{
    // Fixed-point positions, velocity, arena bounds and bouncing on both axes.
    public override ValueTask<int> Run(RunConfig config)
    {
        var actors = new Actor[4096];
        for (int i = 0; i < actors.Length; i++)
            actors[i] = new Actor { X = i, Y = 4095 - i, Vx = i % 53 - 26, Vy = i % 37 - 18 };

        int hits = 0;
        for (int tick = 0; tick < 60; tick++)
        {
            foreach (ref var actor in actors.AsSpan())
            {
                actor.X += actor.Vx;
                actor.Y += actor.Vy;
                if ((uint)actor.X >= 4096) { actor.Vx = -actor.Vx; hits++; }
                if ((uint)actor.Y >= 4096) { actor.Vy = -actor.Vy; hits++; }
            }
        }
        return new(hits);
    }

    struct Actor { public int X, Y, Vx, Vy; }
}
