using System.Text.Json;

namespace SecretGame.Core.Hands;

/// <summary>
/// Which key, button or stick asks for what. Every act can be moved to anything else, on each device by itself, and none can ever end up with
/// nothing: whoever takes a button that is in use hands the old one over in exchange.
/// </summary>
public sealed class Bindings
{
    public static readonly Act[] Acts = Enum.GetValues<Act>();

    private readonly IReadOnlyDictionary<Act, Source[]> _usual;
    private readonly Dictionary<Act, List<Source>> _of = [];

    /// <param name="usual">What each act is bound to unless somebody changes it. The first of each device is the one shown to the player.</param>
    public Bindings(IReadOnlyDictionary<Act, Source[]> usual)
    {
        _usual = usual;
        Reset();
    }

    public IReadOnlyList<Source> Of(Act act) => _of[act];

    /// <summary>What to show the player for an act.</summary>
    public Source? Shown(Act act, Device device)
    {
        foreach (Source source in _of[act]) if (source.Device == device) return source;
        return null;
    }

    public void Reset()
    {
        foreach (Act act in Acts) _of[act] = [.. _usual.TryGetValue(act, out Source[]? sources) ? sources : []];
    }

    public bool Changed => Acts.Any(a => !_of[a].SequenceEqual(_usual.TryGetValue(a, out Source[]? sources) ? sources : []));

    /// <summary>Gives an act this source instead of the ones it had on that device. Whoever had it before gets the old one.</summary>
    public void Move(Act act, Source to)
    {
        Source? old = Shown(act, to.Device);
        if (old == to) return;
        foreach (Act other in Acts)
        {
            int at = _of[other].IndexOf(to);
            if (at < 0 || other == act) continue;
            if (_of[other].Count(s => s.Device == to.Device) > 1 || old == null) _of[other].RemoveAt(at);
            else _of[other][at] = old.Value;
        }
        _of[act].RemoveAll(s => s.Device == to.Device);
        _of[act].Insert(0, to);
    }

    /// <summary>Only what differs from the usual, so that better defaults reach players who never changed anything.</summary>
    public void Write(Utf8JsonWriter json)
    {
        json.WriteStartObject();
        foreach (Act act in Acts)
        {
            if (_of[act].SequenceEqual(_usual.TryGetValue(act, out Source[]? sources) ? sources : [])) continue;
            json.WriteStartArray(act.ToString());
            foreach (Source source in _of[act]) json.WriteStringValue(source.ToString());
            json.WriteEndArray();
        }
        json.WriteEndObject();
    }

    /// <summary>Takes what it understands and leaves the rest at the usual.</summary>
    public void Read(JsonElement json)
    {
        Reset();
        if (json.ValueKind != JsonValueKind.Object) return;
        foreach (JsonProperty entry in json.EnumerateObject())
        {
            if (!Enum.TryParse(entry.Name, out Act act) || !Enum.IsDefined(act) || entry.Value.ValueKind != JsonValueKind.Array) continue;
            var sources = new List<Source>();
            foreach (JsonElement text in entry.Value.EnumerateArray())
                if (text.ValueKind == JsonValueKind.String && Source.TryRead(text.GetString()!, out Source source)) sources.Add(source);
            if (sources.Count > 0) _of[act] = sources;
        }
        // A file that somebody wrote by hand must not leave an act without anything on a device that has one for it.
        foreach (Act act in Acts)
            foreach (Device device in Enum.GetValues<Device>())
                if (Shown(act, device) == null && _usual.TryGetValue(act, out Source[]? usual) && usual.Any(s => s.Device == device))
                    _of[act].AddRange(usual.Where(s => s.Device == device));
    }
}
