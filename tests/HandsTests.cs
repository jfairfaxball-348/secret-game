using System.Numerics;
using SecretGame.Core.Figure;
using SecretGame.Core.Hands;

namespace SecretGame.Tests;

public sealed class HandsTests
{
    private static readonly Dictionary<Act, Source[]> Usual = new()
    {
        [Act.Left] = [new(Part.Key, 1), new(Part.Axis, 0, true), new(Part.Button, 13)],
        [Act.Right] = [new(Part.Key, 2), new(Part.Axis, 0), new(Part.Button, 14)],
        [Act.Up] = [new(Part.Key, 3), new(Part.Axis, 1, true)],
        [Act.Down] = [new(Part.Key, 4), new(Part.Axis, 1)],
        [Act.Jump] = [new(Part.Key, 5), new(Part.Button, 0)],
        [Act.Slip] = [new(Part.Key, 6), new(Part.Button, 1)],
        [Act.Pour] = [new(Part.Key, 7), new(Part.Axis, 5)],
        [Act.Pause] = [new(Part.Key, 8), new(Part.Button, 6)],
    };

    private static Holding New() => new(new Bindings(Usual));
    private static Vector2 Same(Vector2 stick) => stick;

    [Fact]
    public void A_tap_that_is_over_before_the_next_picture_still_counts_once()
    {
        Holding hands = New();
        hands.Set(Part.Key, 5, 1f);
        hands.Set(Part.Key, 5, 0f);
        Wish wish = hands.Wish(Same);
        Assert.Equal(Deeds.Jump, wish.Pressed);
        Assert.Equal(Deeds.None, wish.Held);
        Assert.Equal(Deeds.None, hands.Wish(Same).Pressed);
        hands.Set(Part.Key, 5, 1f);
        Assert.Equal((Deeds.Jump, Deeds.Jump), (hands.Wish(Same).Pressed, hands.Wish(Same).Held));
        // Held on both devices it stays held until both have let go.
        hands.Set(Part.Button, 0, 1f);
        hands.Set(Part.Key, 5, 0f);
        Assert.Equal((Deeds.Jump, Deeds.None), (hands.Wish(Same).Held, hands.Wish(Same).Pressed));
        hands.Set(Part.Button, 0, 0f);
        Assert.Equal(Deeds.None, hands.Wish(Same).Held);
    }

    [Fact]
    public void Keys_and_stick_move_equally_fast_in_every_direction()
    {
        Holding hands = New();
        hands.Set(Part.Key, 2, 1f);
        hands.Set(Part.Key, 3, 1f);
        Assert.Equal(1f, hands.Stick.Length(), 4);
        Assert.Equal(hands.Stick.X, hands.Stick.Y, 4);
        hands.Set(Part.Key, 1, 1f);
        Assert.Equal(new Vector2(0f, 1f), hands.Stick);
        hands.Release();
        Assert.Equal(Vector2.Zero, hands.Stick);
        // A stick at rest is never quite in the middle.
        hands.Set(Part.Axis, 0, 0.1f);
        hands.Set(Part.Axis, 1, -0.12f);
        Assert.Equal(Vector2.Zero, hands.Stick);
        for (float angle = 0f; angle < 6.2f; angle += 0.3f)
        {
            hands.Set(Part.Axis, 0, MathF.Cos(angle) * 0.96f);
            hands.Set(Part.Axis, 1, MathF.Sin(angle) * 0.96f);
            Assert.Equal(1f, hands.Stick.Length(), 3);
            Assert.Equal(-MathF.Sin(angle), hands.Stick.Y, 3);
            hands.Set(Part.Axis, 0, MathF.Cos(angle) * 0.4f);
            hands.Set(Part.Axis, 1, MathF.Sin(angle) * 0.4f);
            Assert.InRange(hands.Stick.Length(), 0.1f, 0.4f);
        }
    }

    [Fact]
    public void What_was_used_last_is_known_and_a_trembling_stick_does_not_count()
    {
        Holding hands = New();
        hands.Set(Part.Button, 0, 1f);
        Assert.Equal(Device.Pad, hands.Last);
        hands.Set(Part.Key, 99, 1f);
        Assert.Equal(Device.Keys, hands.Last);
        hands.Set(Part.Axis, 0, 0.2f);
        Assert.Equal(Device.Keys, hands.Last);
        hands.Set(Part.Axis, 0, -0.7f);
        Assert.Equal(Device.Pad, hands.Last);
        Assert.Equal(3, hands.Presses);
    }

    [Fact]
    public void Pouring_goes_by_how_far_the_trigger_is_pulled()
    {
        Holding hands = New();
        float before = -1f;
        for (int pull = 1; pull <= 10; pull++)
        {
            hands.Set(Part.Axis, 5, pull / 10f);
            float pour = hands.Wish(Same).Pour;
            Assert.True(pour > before);
            before = pour;
        }
        Assert.Equal(1f, before, 2);
    }

    [Fact]
    public void Whoever_takes_a_button_hands_over_their_own()
    {
        var bindings = new Bindings(Usual);
        bindings.Move(Act.Jump, new Source(Part.Key, 6));
        Assert.Equal(new Source(Part.Key, 6), bindings.Shown(Act.Jump, Device.Keys));
        Assert.Equal(new Source(Part.Key, 5), bindings.Shown(Act.Slip, Device.Keys));
        // The other device keeps what it had.
        Assert.Equal(new Source(Part.Button, 0), bindings.Shown(Act.Jump, Device.Pad));
        // Something that nobody used is simply taken.
        bindings.Move(Act.Pour, new Source(Part.Button, 10));
        Assert.Equal(new Source(Part.Button, 10), bindings.Shown(Act.Pour, Device.Pad));
        Assert.Equal(new Source(Part.Key, 7), bindings.Shown(Act.Pour, Device.Keys));
        // Of two sources one can go without anything in exchange.
        bindings.Move(Act.Slip, new Source(Part.Button, 13));
        Assert.Equal(new Source(Part.Axis, 0, true), bindings.Shown(Act.Left, Device.Pad));
        Assert.DoesNotContain(new Source(Part.Button, 13), bindings.Of(Act.Left));
        foreach (Act act in Usual.Keys)
            foreach (Device device in Enum.GetValues<Device>()) Assert.NotNull(bindings.Shown(act, device));
        Assert.True(bindings.Changed);
        bindings.Reset();
        Assert.False(bindings.Changed);
    }

    [Fact]
    public void Settings_come_back_as_they_were_and_nonsense_does_no_harm()
    {
        var kept = new Preferences(new Bindings(Usual)) { Quality = "low", Shake = 0.25f, Rumble = 0f };
        kept.Bindings.Move(Act.Jump, new Source(Part.Key, 6));
        kept.Bindings.Move(Act.Up, new Source(Part.Axis, 3, true));
        kept.Known.Add(Act.Jump);
        string text = kept.Write();
        var read = new Preferences(new Bindings(Usual));
        Assert.True(read.Read(text));
        Assert.Equal(text, read.Write());
        Assert.Equal(new Source(Part.Axis, 3, true), read.Bindings.Shown(Act.Up, Device.Pad));
        Assert.Equal(("low", 0.25f, 0f, true), (read.Quality, read.Shake, read.Rumble, read.Known.Contains(Act.Jump)));

        foreach (string nonsense in new[] { "", "{", "[]", "3", "{\"bindings\":{\"Jump\":[\"Key\"],\"Slip\":7,\"Fly\":[\"Key 3\"],\"Up\":[\"Key 9\"]},\"shake\":\"much\",\"quality\":\"best\",\"known\":[1,\"Fly\"]}" })
        {
            var other = new Preferences(new Bindings(Usual));
            other.Read(nonsense);
            Assert.Equal(("high", 1f), (other.Quality, other.Shake));
            foreach (Act act in Usual.Keys)
                foreach (Device device in Enum.GetValues<Device>()) Assert.NotNull(other.Bindings.Shown(act, device));
        }
    }
}
