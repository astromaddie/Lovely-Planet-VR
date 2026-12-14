using System;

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
