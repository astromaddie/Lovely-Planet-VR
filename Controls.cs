using System;

internal static class GunClearance
{
    public const float FlatReach = 2.25f;
    // The player shot's box is 2.82 deep at scale .1. The flat gap is
    // 1.709 along the shot axis. Allow another 2 mm for the rounded cap
    // at camera height and for rounding when Unity sets the transform.
    const float ShotHalfDepth = 2.82f * .1f / 2;
    const float Gap = FlatReach - .4f - ShotHalfDepth + .002f;

    // Ease between the two capsule ends near horizontal aim.
    static float SmoothMax(float a, float b)
    {
        const float width = .04f;
        float overlap = Math.Max(0, width - Math.Abs(a - b));
        return Math.Max(a, b) + overlap * overlap / (4 * width);
    }

    // Project both capsule ends onto the shot axis. The whole box is
    // clear once its back face passes the farther end by radius + gap.
    public static float Push(float tipDepth, float aimY, float radius, float halfHeight)
    {
        float end = (halfHeight - radius) * aimY;
        float limit = SmoothMax(end, -end) + radius + Gap + ShotHalfDepth;
        return Math.Max(0, limit - tipDepth);
    }

    // Ease into the moving shot over four rendered frames. A slow first
    // frame shouldn't skip the whole launch.
    public static float DrawFraction(int frame)
    {
        float t = Math.Min(frame, 4) * .25f;
        return t * t * (3 - 2 * t);
    }
}

internal struct SnapTurn
{
    bool held;

    public int Step(float stick, bool enabled)
    {
        if (stick > -.3f && stick < .3f) held = false;
        if (!enabled || held || (stick >= -.65f && stick <= .65f)) return 0;
        held = true;
        return stick > 0 ? 45 : -45;
    }
}

// Points and unit directions are in the target's unscaled local axes.
// Keep the nearest visible rectangle, including its edges.
internal struct MenuHit
{
    public float distance, horizontal;
    public int index;

    public bool Test(float x, float y, float z, float dx, float dy, float dz,
                     float halfWidth, float halfHeight, int item)
    {
        if (Math.Abs(dz) < .0001f) return false;
        float t = -z / dz;
        if (t < .04f || (distance > 0 && t >= distance)) return false;
        float u = x + t * dx;
        if (Math.Abs(u) > halfWidth || Math.Abs(y + t * dy) > halfHeight) return false;
        distance = t;
        horizontal = u;
        index = item;
        return true;
    }
}
