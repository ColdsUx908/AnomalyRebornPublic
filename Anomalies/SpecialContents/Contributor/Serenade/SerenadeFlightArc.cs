namespace Anomalies.SpecialContents.Contributor.Serenade;

internal readonly struct SerenadeFlightArc(int attack, int side, Vector2 origin, float scale = 1f)
{
    internal const int MotionTicks = 11;
    internal const int TrailTicks = 18;
    internal const float CombatScale = 1.3f;
    internal const float InnerEdge = -0.78f;
    internal const float OuterEdge = 1.15f;
    private const int FinisherTravelTicks = MotionTicks - 1;
    private const int FinisherLiftTicks = 6;

    private static readonly Vector2[] _First = [new(16f, -96f), new(210f, -58f), new(138f, 112f), new(-132f, -35f)];
    private static readonly Vector2[] _Second = [new(-134f, -69f), new(0f, -163f), new(188f, -44f), new(28f, 47f)];
    private static readonly Vector2[] _Third = [new(-234f, -77f), new(-94f, -43f), new(94f, -1f), new(162f, 50f)];
    private Vector2[] Points => attack switch { 0 => _First, 1 => _Second, _ => _Third };
    internal int SwordTicks => attack == 2 ? FinisherTravelTicks + FinisherLiftTicks + 1 : 13;

    internal static float Progress(float tick) =>
        MathHelper.SmoothStep(0f, 1f, tick / MotionTicks);

    // Retrace the second crescent while keeping its outline and outward normal.
    private float PathProgress(float progress) => attack == 1 ? 1f - progress : progress;

    internal static Vector2 GetOrigin(int attack, int side, Vector2 target, float scale = 1f)
    {
        // Translate the reference curve so the active part of the sweep crosses the target.
        SerenadeFlightArc localArc = new(attack, side, Vector2.Zero, scale);
        float contact = attack switch { 0 => 0.59f, 1 => 0.38f, _ => 0.60f };
        return target - localArc.PointAt(contact);
    }

    internal Vector2 PointAt(float progress)
    {
        progress = PathProgress(progress);
        Vector2[] points = Points;
        float remaining = 1f - progress;
        Vector2 position = points[0] * (remaining * remaining * remaining)
            + points[1] * (3f * remaining * remaining * progress)
            + points[2] * (3f * remaining * progress * progress)
            + points[3] * (progress * progress * progress);
        return origin + new Vector2(position.X * side, position.Y) * scale;
    }

    private Vector2 TangentAt(float progress)
    {
        Vector2[] points = Points;
        float remaining = 1f - progress;
        Vector2 tangent = (points[1] - points[0]) * (remaining * remaining)
            + (points[2] - points[1]) * (2f * remaining * progress)
            + (points[3] - points[2]) * (progress * progress);
        tangent.X *= side;
        tangent.Normalize();
        return tangent;
    }

    internal Vector2 OuterNormalAt(float progress)
    {
        Vector2 tangent = TangentAt(PathProgress(progress));
        return new Vector2(tangent.Y * side, -tangent.X * side);
    }

    internal float HalfWidthAt(float progress)
    {
        progress = PathProgress(progress);
        float belly = attack == 0 ? 0.36f : 0.64f;
        float width = progress <= belly ? progress / belly : (1f - progress) / (1f - belly);
        return (attack == 2 ? 20f : 27f) * MathF.Pow(Math.Max(0f, width), 0.82f) * scale;
    }

    internal void GetSwordPose(int tick, out Vector2 tip, out Vector2 axis)
    {
        if (attack == 2)
        {
            float lead = MathHelper.Clamp(tick / (float)FinisherTravelTicks, 0f, 1f);
            float travel = Progress(tick + lead * lead);
            float lift = MathHelper.SmoothStep(0f, 1f, (tick - FinisherTravelTicks) / (float)FinisherLiftTicks);
            tip = PointAt(travel) - Vector2.UnitY * (54f * lift);
            axis = Vector2.Normalize(Vector2.Lerp(TangentAt(travel), -Vector2.UnitY, lift));
            return;
        }

        float progress = Progress(tick);
        axis = OuterNormalAt(progress);
        tip = PointAt(progress) + axis * (HalfWidthAt(progress) * OuterEdge);
    }
}
