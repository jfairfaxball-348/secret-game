using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;

namespace SecretGame.Core.Play;

/// <summary>
/// How something moves that neither jumps nor slips: it walks, hangs in the air, is thrown about, is carried off by fluid, and falls off the land. Everything else about it is for
/// <see cref="Foe"/> to know.
/// </summary>
public sealed class Bulk
{
    private const float Dt = Body.StepSeconds, Pull = 30f, Stands = 0.35f;

    /// <summary>Where its feet are, how fast it goes, and which way it is turned, in radians from z towards x.</summary>
    public Vector3 At { get; private set; }
    public Vector3 Speed { get; private set; }
    public float Facing { get; private set; }
    public Vector2 Ahead => new(MathF.Sin(Facing), MathF.Cos(Facing));
    public Vector2 Level => new(Speed.X, Speed.Z);
    public bool OnGround { get; private set; }
    /// <summary>How hard it came down in this step, in m/s, or 0.</summary>
    public float Impact { get; private set; }
    /// <summary>What is below it, and how the land slopes there.</summary>
    public float Floor { get; private set; }
    /// <summary>How deep it is in fluid.</summary>
    public float Depth { get; private set; }

    public void Drop(Vector3 at, float facing)
    {
        (At, Speed, Facing, OnGround, Impact, Floor) = (at, Vector3.Zero, facing, false, 0f, at.Y);
    }

    /// <summary>Makes it so much faster. Enough of that upwards takes it off the ground.</summary>
    public void Shove(Vector3 faster)
    {
        Speed += faster;
        if (Speed.Y > 0.8f) OnGround = false;
    }

    /// <summary>Moves it aside at once.</summary>
    public void Aside(Vector2 by) => At += new Vector3(by.X, 0f, by.Y);

    public void Turn(Vector2 to, float rate)
    {
        if (to.LengthSquared() < 1e-4f) return;
        float off = MathF.IEEERemainder(MathF.Atan2(to.X, to.Y) - Facing, MathF.Tau), most = rate * Dt;
        Facing = MathF.IEEERemainder(Facing + Math.Clamp(off, -most, most), MathF.Tau);
    }

    /// <summary>What carries it at a place: the ground, or the fluid if that is deeper than it sinks in.</summary>
    private static float Carries(IGround ground, float x, float z, float draft) => ground.GroundAt(x, z) + MathF.Max(ground.DepthAt(x, z) - draft, 0f);

    /// <summary>One step.</summary>
    /// <param name="wish">Where it wants to go, in m/s.</param>
    /// <param name="hangs">How high over whatever is below it it hangs, in metres, or nothing if it stands.</param>
    /// <param name="grip">How quickly it gets going and stops, in m/s². It cannot if it has lost its footing.</param>
    /// <param name="weight">How full it is, 0 to 1. Fluid takes the light ones along.</param>
    public void Step(Vector2 wish, float? hangs, float grip, float weight, IGround ground)
    {
        Impact = 0f;
        bool over = ground.Has(At.X, At.Z);
        float draft = 0.35f + 5f * weight * weight;
        // Whatever hangs beside the land stays as high up as it was over it.
        Floor = over ? Carries(ground, At.X, At.Z, hangs != null ? 0f : draft) : hangs != null ? Floor : MathF.Min(Floor, At.Y - 0.01f);
        Depth = over ? MathF.Max(ground.GroundAt(At.X, At.Z) + ground.DepthAt(At.X, At.Z) - At.Y, 0f) : 0f;
        Vector2 level = Level;
        float up = Speed.Y;

        if (hangs is { } high)
        {
            OnGround = false;
            // It never leaves the land by itself, and comes back if it was pushed off.
            var soon = new Vector2(At.X, At.Z) + 0.4f * level + 0.3f * wish;
            if (!ground.Has(soon.X, soon.Y)) wish = Vector2.Normalize(new Vector2(-At.X, -At.Z) + new Vector2(1e-3f, 0f)) * MathF.Max(3f, wish.Length());
            level = Toward(level, wish, grip * Dt);
            up += Math.Clamp(18f * (Floor + high - At.Y) - 6.5f * up, -26f, 26f) * Dt;
            Move(level, up);
            return;
        }
        if (!OnGround)
        {
            up -= Pull * Dt;
            level *= 1f - 0.25f * Dt;
            Move(level, up);
            if (!ground.Has(At.X, At.Z)) { if (!over || Floor < At.Y) Floor = At.Y - 99f; return; }
            float floor = Carries(ground, At.X, At.Z, draft);
            if (At.Y > floor) return;
            // Beside the land and lower than its rim, there is nothing to stand on.
            if (!over && floor - At.Y > 1.5f) { At = At with { X = At.X - level.X * Dt, Z = At.Z - level.Y * Dt }; Speed = new Vector3(0f, up, 0f); return; }
            Impact = MathF.Max(-up, 0f);
            (At, OnGround, Floor) = (At with { Y = floor }, true, floor);
            Speed = new Vector3(level.X, 0f, level.Y);
            return;
        }

        // How the land slopes, over about the width of it.
        const float reach = 0.6f;
        Vector2 slope = new(Side(ground, reach, 0f, draft) - Side(ground, -reach, 0f, draft), Side(ground, 0f, reach, draft) - Side(ground, 0f, -reach, draft));
        slope /= 2f * reach;
        float steep = slope.Length();
        const float most = 1.5f;
        if (wish != Vector2.Zero)
        {
            float rise = Vector2.Dot(slope, Vector2.Normalize(wish));
            wish *= 1f - 0.6f * Math.Clamp(rise / most, 0f, 1f);
            if (steep > most && rise > 0f) wish -= slope / steep * MathF.Max(Vector2.Dot(wish, slope / steep), 0f);
        }
        if (Depth > 0.05f)
        {
            float floats = Math.Clamp(ground.DepthAt(At.X, At.Z) / draft, 0f, 1f);
            wish = wish * (1f - 0.45f * floats) + ground.FlowAt(At.X, At.Z) * (floats * floats);
        }
        level = Toward(level, wish, grip * Dt);
        if (steep > most) level -= slope / steep * ((steep - most) * 14f * Dt);
        float x = At.X + level.X * Dt, z = At.Z + level.Y * Dt;
        if (!ground.Has(x, z)) { OnGround = false; Move(level, 0f); return; }
        float next = Carries(ground, x, z, draft);
        if (At.Y - next > Stands) { OnGround = false; Move(level, 0f); return; }
        Speed = new Vector3(level.X, 0f, level.Y);
        // It goes up no faster than legs do.
        At = new Vector3(x, next > At.Y ? MathF.Min(next, At.Y + 9f * Dt) : next, z);
        Floor = next;
    }

    private float Side(IGround ground, float x, float z, float draft) => ground.Has(At.X + x, At.Z + z) ? Carries(ground, At.X + x, At.Z + z, draft) : At.Y;

    private void Move(Vector2 level, float up)
    {
        Speed = new Vector3(level.X, up, level.Y);
        At += Speed * Dt;
    }

    private static Vector2 Toward(Vector2 from, Vector2 to, float most)
    {
        Vector2 way = to - from;
        float far = way.Length();
        return far <= most ? to : from + way * (most / far);
    }
}
