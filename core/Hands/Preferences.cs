using System.Text;
using System.Text.Json;

namespace SecretGame.Core.Hands;

/// <summary>What the player has set for themselves. It is kept in one small file, and whatever of it cannot be read is as usual.</summary>
public sealed class Preferences(Bindings bindings)
{
    public Bindings Bindings { get; } = bindings;
    /// <summary>high, middle or low.</summary>
    public string Quality { get; set; } = "high";
    /// <summary>How much the picture and the controller shake, 0 to 1.</summary>
    public float Shake { get; set; } = 1f;
    public float Rumble { get; set; } = 1f;
    /// <summary>The acts that the player has already found, and need not be shown any more.</summary>
    public HashSet<Act> Known { get; } = [];

    public string Write()
    {
        using var into = new MemoryStream();
        using (var json = new Utf8JsonWriter(into, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            json.WriteStartObject();
            json.WriteNumber("version", 1);
            json.WriteString("quality", Quality);
            json.WriteNumber("shake", MathF.Round(Shake, 2));
            json.WriteNumber("rumble", MathF.Round(Rumble, 2));
            json.WriteStartArray("known");
            foreach (Act act in Known.Order()) json.WriteStringValue(act.ToString());
            json.WriteEndArray();
            json.WritePropertyName("bindings");
            Bindings.Write(json);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(into.ToArray());
    }

    /// <returns>False if the text was no settings at all, in which case everything is as usual.</returns>
    public bool Read(string text)
    {
        try
        {
            using JsonDocument all = JsonDocument.Parse(text);
            JsonElement root = all.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            if (root.TryGetProperty("quality", out JsonElement quality) && quality.ValueKind == JsonValueKind.String && quality.GetString() is "high" or "middle" or "low") Quality = root.GetProperty("quality").GetString()!;
            Shake = Share(root, "shake", Shake);
            Rumble = Share(root, "rumble", Rumble);
            Known.Clear();
            if (root.TryGetProperty("known", out JsonElement known) && known.ValueKind == JsonValueKind.Array)
                foreach (JsonElement act in known.EnumerateArray())
                    if (act.ValueKind == JsonValueKind.String && Enum.TryParse(act.GetString(), out Act found) && Enum.IsDefined(found)) Known.Add(found);
            if (root.TryGetProperty("bindings", out JsonElement bound)) Bindings.Read(bound);
            return true;
        }
        catch (JsonException) { return false; }
    }

    private static float Share(JsonElement root, string name, float usual) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float share) ? Math.Clamp(share, 0f, 1f) : usual;
}
