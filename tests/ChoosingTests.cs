using SecretGame.Core.Hands;

namespace SecretGame.Tests;

public sealed class ChoosingTests
{
    private static Source Key(int code) => new(Part.Key, code);
    private static Source Button(int code) => new(Part.Button, code);
    private static Source Push(int axis, bool back = false) => new(Part.Axis, axis, back);

    private const int Escape = 100, Enter = 101;

    private static readonly Dictionary<Act, Source[]> Usual = new()
    {
        [Act.Up] = [Key(1), Push(1, true)],
        [Act.Down] = [Key(2), Push(1)],
        [Act.Left] = [Key(3), Push(0, true)],
        [Act.Right] = [Key(4), Push(0)],
        [Act.Jump] = [Key(5), Button(0)],
        [Act.Slip] = [Key(6), Button(1)],
        [Act.Heavy] = [Key(7), Button(3)],
        [Act.Strike] = [Key(14), Button(2)],
        [Act.Focus] = [Key(15), Button(5)],
        [Act.Gear] = [Key(16), Button(4)],
        [Act.Pour] = [Key(8), Push(5)],
        [Act.Draw] = [Key(9), Push(4)],
        [Act.EyeUp] = [Key(10), Push(3, true)],
        [Act.EyeDown] = [Key(11), Push(3)],
        [Act.EyeLeft] = [Key(12), Push(2, true)],
        [Act.EyeRight] = [Key(13), Push(2)],
        [Act.Pause] = [Key(Escape), Button(6)],
    };

    private static readonly Dictionary<Source, Go> Always = new()
    {
        [Key(Escape)] = Go.Back, [Key(Enter)] = Go.Choose, [Button(0)] = Go.Choose, [Button(1)] = Go.Back, [Button(6)] = Go.Back,
    };

    private static (Preferences, Choosing) New()
    {
        var preferences = new Preferences(new Bindings(Usual));
        var choosing = new Choosing(preferences, Always);
        choosing.Begin();
        return (preferences, choosing);
    }

    /// <summary>The keys, or the controller's buttons, for up, down, left, right and to choose.</summary>
    public static TheoryData<Device> Devices => [Device.Keys, Device.Pad];

    private static Source Of(Device device, Act act) => Usual[act].First(s => s.Device == device);

    [Theory]
    [MemberData(nameof(Devices))]
    public void Everything_can_be_bound_to_something_else_with_one_device_alone(Device device)
    {
        var (preferences, choosing) = New();
        choosing.Press(Of(device, Act.Up));
        Assert.False(choosing.Below);
        for (int deed = 0; deed < Choosing.Deeds.Length; deed++)
        {
            Assert.Equal(deed, choosing.Deed);
            choosing.Press(device == Device.Keys ? Key(Enter) : Button(0));
            foreach (Act act in Choosing.Deeds[deed])
            {
                Assert.Equal(act, choosing.Asks);
                Source fresh = device == Device.Keys ? Key(200 + (int)act) : Button(20 + (int)act);
                choosing.Press(fresh);
                Assert.Equal(fresh, preferences.Bindings.Shown(act, device));
            }
            Assert.Null(choosing.Asks);
            // To the next, by whatever moves now.
            choosing.Press(preferences.Bindings.Shown(Act.Right, device)!.Value);
        }
        // Every act still has something on both devices.
        foreach (Act act in Usual.Keys)
            foreach (Device each in Enum.GetValues<Device>()) Assert.NotNull(preferences.Bindings.Shown(act, each));
        // And back to the usual.
        choosing.Press(preferences.Bindings.Shown(Act.Down, device)!.Value);
        for (int i = 0; i < 4; i++) choosing.Press(preferences.Bindings.Shown(Act.Right, device)!.Value);
        Assert.Equal(Choosing.Word.Usual, choosing.At);
        choosing.Press(device == Device.Keys ? Key(Enter) : Button(0));
        Assert.False(preferences.Bindings.Changed);
        Assert.True(choosing.Open);
    }

    [Fact]
    public void Whoever_changes_their_mind_keeps_what_they_had()
    {
        var (preferences, choosing) = New();
        choosing.Press(Key(1));
        choosing.Press(Key(4));
        choosing.Press(Key(Enter));
        Assert.Equal(Act.Jump, choosing.Asks);
        choosing.Press(Key(Escape));
        Assert.Null(choosing.Asks);
        Assert.False(preferences.Bindings.Changed);
        Assert.True(choosing.Open);
        choosing.Press(Key(Escape));
        Assert.False(choosing.Open);
    }

    [Fact]
    public void A_button_that_means_something_here_can_still_be_bound()
    {
        var (preferences, choosing) = New();
        choosing.Press(Push(1, true));
        choosing.Press(Push(0));
        choosing.Press(Button(0));
        Assert.Equal(Act.Jump, choosing.Asks);
        choosing.Press(Button(1));
        Assert.Equal(Button(1), preferences.Bindings.Shown(Act.Jump, Device.Pad));
        Assert.Equal(Button(0), preferences.Bindings.Shown(Act.Slip, Device.Pad));
        // The keyboard is as it was.
        Assert.Equal(Key(5), preferences.Bindings.Shown(Act.Jump, Device.Keys));
    }

    [Fact]
    public void Settings_go_down_step_by_step_and_begin_again()
    {
        var (preferences, choosing) = New();
        choosing.Press(Key(4));
        Assert.Equal(Choosing.Word.Shake, choosing.At);
        Assert.Equal((4, 4), choosing.Level(Choosing.Word.Shake));
        foreach (int left in new[] { 3, 2, 1, 0, 4 })
        {
            choosing.Press(Key(Enter));
            Assert.Equal(left, choosing.Level(Choosing.Word.Shake).Of);
        }
        choosing.Press(Key(4));
        choosing.Press(Key(4));
        foreach (string detail in new[] { "middle", "low", "high" })
        {
            choosing.Press(Key(Enter));
            Assert.Equal(detail, preferences.Quality);
        }
        choosing.Press(Key(4));
        choosing.Press(Key(4));
        Assert.Equal(Choosing.Word.Leave, choosing.At);
        Assert.False(choosing.Leaves);
        choosing.Press(Key(Enter));
        Assert.True(choosing.Leaves);
    }

    [Fact]
    public void Whoever_plays_at_random_goes_on_playing_instead_of_leaving()
    {
        var choosing = new Choosing(new Preferences(new Bindings(Usual)), Always) { Stays = true };
        choosing.Begin();
        while (choosing.At != Choosing.Word.Leave) choosing.Press(Key(4));
        choosing.Press(Key(Enter));
        Assert.False(choosing.Leaves);
        Assert.False(choosing.Open);
    }

    [Fact]
    public void The_first_bank_only_draws_the_four_early_acts()
    {
        var hint = new Hinting(new Preferences(new Bindings(Usual)));
        var allowed = new HashSet<Act> { Act.Up, Act.Jump, Act.Pour, Act.Draw };
        for (int i = 0; i < 7200; i++)
        {
            hint.Step(0.1f, new Doings(true, true, i % 100 < 50, 0.55f, Quiet: true));
            if (hint.Now is not { } act) continue;
            Assert.True(allowed.Remove(act));
            hint.Learn(act);
        }
        Assert.Empty(allowed);
    }

    [Fact]
    public void A_single_real_rest_invites_a_look_then_the_lesson_stays_learned()
    {
        var hint = new Hinting(new Preferences(new Bindings(Usual)));
        foreach (var act in Hinting.Told.Where(a => a != Act.Depths)) hint.Learn(act);
        var rest = new Doings(true, false, false, 0.5f, Within: true);
        foreach (var busy in new[] { rest with { Moves = true }, rest with { Quiet = true },
            rest with { Near = 6 }, rest with { Within = false }, rest with { Stands = false } })
        {
            for (int i = 0; i < 19; i++) hint.Step(0.1f, rest);
            Assert.Null(hint.Now);
            hint.Step(0.1f, busy);
        }
        for (int i = 0; i < 22; i++) hint.Step(0.1f, rest);
        Assert.Equal(Act.Depths, hint.Now);
        hint.Step(0.1f, rest with { Near = 4 });
        Assert.Null(hint.Now);
        for (int i = 0; i < 30; i++) hint.Step(0.1f, rest);
        Assert.Equal(Act.Depths, hint.Now);
        Assert.True(hint.Learn(Act.Depths));
        Assert.True(hint.Did);
        for (int i = 0; i < 1200; i++) hint.Step(0.1f, rest);
        Assert.Null(hint.Now);
    }

    private static List<(float At, Act? Now)> Play(Preferences preferences, float seconds, Func<float, Doings> who, Action<float, Hinting>? does = null)
    {
        var hinting = new Hinting(preferences);
        var seen = new List<(float, Act?)>();
        Act? last = null;
        for (float t = 0f; t < seconds; t += 1f / 60f)
        {
            does?.Invoke(t, hinting);
            hinting.Step(1f / 60f, who(t));
            if (hinting.Now != last) seen.Add((t, last = hinting.Now));
        }
        return seen;
    }

    [Fact]
    public void Whoever_does_things_unasked_is_told_nothing()
    {
        var preferences = new Preferences(new Bindings(Usual));
        var seen = Play(preferences, 60f, _ => new Doings(true, true, false, 0.5f), (t, hinting) =>
        {
            if (t > 0.5f) hinting.Learn(Act.Left);
            if (t > 3f) hinting.Learn(Act.Jump);
            if (t > 6f) hinting.Learn(Act.Pour);
            if (t > 7f) hinting.Learn(Act.Draw);
            if (t > 8f) hinting.Learn(Act.Slip);
            if (t > 9f) hinting.Learn(Act.Heavy);
        });
        Assert.Empty(seen);
    }

    [Fact]
    public void Whoever_does_nothing_is_told_now_and_then_and_never_nagged()
    {
        var seen = Play(new Preferences(new Bindings(Usual)), 120f, _ => new Doings(true, false, false, 0.5f));
        // Only the first of all, for nothing else is of use to somebody who does not move.
        Assert.All(seen, s => Assert.True(s.Now is null or Act.Up));
        float shown = 0f;
        for (int i = 0; i + 1 < seen.Count; i++) if (seen[i].Now != null) shown += seen[i + 1].At - seen[i].At;
        Assert.InRange(seen[0].At, 1.5f, 3f);
        Assert.InRange(shown, 9f, 60f);
        // Longer and longer in between.
        var begins = seen.Where(s => s.Now != null).Select(s => s.At).ToList();
        Assert.True(begins[2] - begins[1] > begins[1] - begins[0]);
    }

    [Theory]
    [InlineData(Invitation.Spill, Act.Pour, 999f)]
    [InlineData(Invitation.Drink, Act.Draw, 999f)]
    [InlineData(Invitation.Fill, Act.Pour, 999f)]
    [InlineData(Invitation.Lift, Act.Draw, 999f)]
    [InlineData(Invitation.Drench, Act.Pour, 4f)]
    [InlineData(Invitation.Drain, Act.Draw, 4f)]
    public void A_first_invitation_works_without_knowing_how_to_walk_and_goes_quiet_when_followed(Invitation target, Act act, float near)
    {
        var hint = new Hinting(new Preferences(new Bindings(Usual)));
        var here = new Doings(true, false, false, 0.5f, near, target);
        for (int i = 0; i < 95; i++) hint.Step(1f / 60f, here);
        Assert.Equal(act, hint.Now);
        Assert.Equal(target, hint.Target);
        Assert.True(hint.Learn(act));
        Assert.Null(hint.Now);
        for (int i = 0; i < 900; i++)
        {
            hint.Step(1f / 60f, here);
            Assert.NotEqual(act, hint.Now);
        }
    }

    [Fact]
    public void The_walker_who_missed_the_pot_still_sees_the_trickle()
    {
        var hint = new Hinting(new Preferences(new Bindings(Usual)));
        for (int i = 0; i < 48; i++)
            hint.Step(1f / 60f, new Doings(true, true, false, 0.5f, Ahead: Invitation.Fill));
        Assert.Null(hint.Now);
        for (int i = 0; i < 17; i++)
            hint.Step(1f / 60f, new Doings(true, true, true, 0.5f, Ahead: Invitation.Spill));
        for (int i = 0; i < 56; i++)
            hint.Step(1f / 60f, new Doings(true, true, false, 0.5f));
        Assert.Equal(Act.Pour, hint.Now);
        Assert.Equal(Invitation.Spill, hint.Target);
        hint.Learn(Act.Pour);
        Assert.Null(hint.Now);
    }

    [Fact]
    public void Passing_glances_do_not_add_up_to_an_invitation()
    {
        var hint = new Hinting(new Preferences(new Bindings(Usual)));
        for (int i = 0; i < 90; i++)
        {
            hint.Step(0.1f, new Doings(true, false, false, 0.5f, Ahead: i % 10 == 0 ? Invitation.None : Invitation.Fill));
            Assert.Equal(Invitation.None, hint.Target);
        }
    }

    [Fact]
    public void A_hint_goes_as_soon_as_it_has_been_followed_and_the_next_comes_later()
    {
        var preferences = new Preferences(new Bindings(Usual));
        var hinting = new Hinting(preferences);
        for (int i = 0; i < 200; i++) hinting.Step(1f / 60f, new Doings(true, false, false, 0.5f));
        Assert.Equal(Act.Up, hinting.Now);
        Assert.True(hinting.Learn(Act.Right));
        Assert.Null(hinting.Now);
        Assert.True(hinting.Did);
        Assert.False(hinting.Learn(Act.Left));
        for (int i = 0; i < 120; i++) hinting.Step(1f / 60f, new Doings(true, true, false, 0.5f));
        Assert.Null(hinting.Now);
    }
}
