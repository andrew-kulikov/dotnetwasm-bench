using Spine;

sealed class Workload : SpineBenchmark
{
    const float Delta = 1f / 60;
    readonly (Skeleton Skeleton, AnimationState State, Bone Head)[] Actors = new (Skeleton, AnimationState, Bone)[100];

    public override async ValueTask Setup(RunConfig config)
    {
        var loader = new SkeletonBinary(await Load("skel"));
        using var stream = new MemoryStream(Input, writable: false);
        var data = loader.ReadSkeletonData(stream);
        var states = new AnimationStateData(data);
        var walk = data.FindAnimation("walk");
        for (int i = 0; i < Actors.Length; i++)
        {
            var skeleton = new Skeleton(data);
            var state = new AnimationState(states);
            state.SetAnimation(0, walk, true).TrackTime = walk.Duration * i / Actors.Length;
            Actors[i] = (skeleton, state, skeleton.FindBone("head"));
        }
    }

    public override ValueTask<int> Run(RunConfig config)
    {
        int checksum = 0;
        foreach (var (skeleton, state, head) in Actors)
        {
            state.Update(Delta);
            state.Apply(skeleton);
            skeleton.Update(Delta);
            skeleton.UpdateWorldTransform(Physics.Update);
            // Quantize the pose to ignore small floating-point differences between runtimes.
            checksum = unchecked(checksum * 31 + (int)(head.AppliedPose.WorldY / 8));
        }
        return new(checksum);
    }
}
