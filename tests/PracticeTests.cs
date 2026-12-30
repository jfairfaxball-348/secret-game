using System.Numerics;
using SecretGame.Core.Bots;
using SecretGame.Core.Figure;
using SecretGame.Core.Flow;
using SecretGame.Core.Lands;
using SecretGame.Core.Play;
using SecretGame.Core.Saving;
using Saved = SecretGame.Core.Saving.Place;

namespace SecretGame.Tests;

public class PracticeTests
{
    private static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", name + ".land"));

    [Fact]
    public void The_second_books_on_the_bank_and_in_flight_open_with_the_same_vessel()
    {
        var l = LandFile.Read(Fixture("land-v6"));
        var v = JourneyFile.ReadPlace(Fixture("visit-v2"));
        var j = JourneyFile.Read(Fixture("journey-v2"));
        var a = JourneyFile.Read(Fixture("free-v2"));
        Assert.Equal(l.Fingerprint(), v.Shard.Land.Fingerprint());
        Assert.Equal(l.Fingerprint(), j.Here!.Shard.Land.Fingerprint());
        var p = new Playing(j.Here.Shard.Land, 0, 0);
        v.Restore(p.Fray, false);
        Assert.Single(p.Fray.Foes);
        j.Here.Restore(p.Fray, true);
        j.Feet!.Restore(p.Seen);
        p.Fray.Origin.Restore(j.Origin, p.Who.Bearing);
        Assert.NotEqual(default, p.Fray.Origin.Now);
        Assert.Equal(Vessel.Most, p.Exchange.Most);
        var air = new Playing(l, 0, 0);
        Fields.Read(a.Player, s => air.Fray.Keep(s));
        Assert.Equal(p.Exchange.Carried, air.Exchange.Carried);
        var dive = Dive.Load(a.Air!, air.Exchange);
        Assert.True(dive.Thread > 0);
        Assert.Equal(a.Air, dive.Save());
        p.Step(default);
        Assert.Equal(0, p.Land.Unaccounted);
    }
}
