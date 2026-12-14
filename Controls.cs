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
