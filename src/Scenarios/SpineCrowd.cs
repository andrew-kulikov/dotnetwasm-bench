using Spine;

static partial class Workload
{
    const float Delta = 1f / 60;
    static readonly (Skeleton Skeleton, AnimationState State, Bone Head)[] Actors = new (Skeleton, AnimationState, Bone)[100];

    public static async Task Setup()
    {
        var loader = new SkeletonBinary(await Load("skel"));
        using var stream = new MemoryStream(input, writable: false);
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

    public static ValueTask<int> Run()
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
