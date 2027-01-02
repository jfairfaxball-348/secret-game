using System.Numerics;

namespace SecretGame.Core.Play;

/// <summary>Whoever draws what somebody does to a land. All of this is called on the thread of the land, before the step that it belongs to. It must change nothing.</summary>
public interface IShows
{
    /// <summary>During the coming step fluid runs through the air.</summary>
    /// <param name="which">Which of all ropes it is, one of <see cref="Exchange.Ropes"/>.</param>
    /// <param name="speed">How fast it leaves, in m/s.</param>
    /// <param name="flow">How much of it is seen, in m³ a second.</param>
    /// <param name="seconds">How long it is on its way before it is caught, or more than that takes if nothing catches it.</param>
    /// <param name="bent">How hard it is drawn aside all the way, along x and z, in m/s².</param>
    void Rope(int which, Vector3 from, Vector3 speed, float flow, float seconds, Vector2 bent = default);

    /// <summary>Droplets fly where something has hit the fluid.</summary>
    /// <param name="hard">How fast they leave, in m/s.</param>
    void Splash(Vector2 at, float radius, float hard, int many);
}
