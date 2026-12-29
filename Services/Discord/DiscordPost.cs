using System.Text.Json;
using System.Text.Json.Serialization;

namespace MudPlay.Services.Discord;

// One message as a Discord webhook takes it: optional plain text (where a mention
// goes), the name it is posted under, and the embeds — the coloured cards the
// client's moments are written as. AllowedMentions is always sent, so text the
// game or another player wrote (a gossip line holding "@everyone") pings nobody;
// only the user a destination names, when the moment asks for it.
//
// Discord's caps (title 256, description 4096, field value 1024, field name 256,
// 25 fields, 6000 characters across the embeds) are applied by Trimmed, so an
// over-long line is shortened rather than the whole post refused.
public sealed record DiscordPost(
    [property: JsonPropertyName("content")] string? Content,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("embeds")] IReadOnlyList<DiscordPost.Embed> Embeds,
    [property: JsonPropertyName("allowed_mentions")] DiscordPost.Mentions AllowedMentions)
{
    public sealed record Embed(
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("color")] int Color,
        [property: JsonPropertyName("fields")] IReadOnlyList<Field>? Fields,
        [property: JsonPropertyName("footer")] Footer? Footer,
        [property: JsonPropertyName("timestamp")] string? Timestamp);

    public sealed record Field(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("value")] string Value,
        [property: JsonPropertyName("inline")] bool Inline = true);

    public sealed record Footer([property: JsonPropertyName("text")] string Text);

    // parse is always empty: nothing in the text is read as a mention. users lists the
    // one id a mention pings.
    public sealed record Mentions(
        [property: JsonPropertyName("parse")] IReadOnlyList<string> Parse,
        [property: JsonPropertyName("users")] IReadOnlyList<string> Users)
    {
        public static Mentions None { get; } = new([], []);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(Trimmed(), Options);

    private const int TitleCap = 256, DescriptionCap = 4096, FieldNameCap = 256, FieldValueCap = 1024,
        FieldsCap = 25, ContentCap = 2000, UsernameCap = 80, TotalCap = 6000;

    public DiscordPost Trimmed()
    {
        int budget = TotalCap;
        List<Embed> embeds = new();
        foreach (Embed e in Embeds.Take(10))
        {
            string title = Cut(e.Title, Math.Min(TitleCap, budget));
            budget -= title.Length;
            string? description = e.Description is null ? null : Cut(e.Description, Math.Min(DescriptionCap, Math.Max(0, budget - 200)));
            budget -= description?.Length ?? 0;
            List<Field>? fields = e.Fields?.Take(FieldsCap)
                .Select(f => new Field(Cut(f.Name, FieldNameCap), Cut(f.Value, FieldValueCap), f.Inline))
                .Where(f => f.Name.Length > 0 && f.Value.Length > 0)
                .ToList();
            if (fields is not null)
            {
                List<Field> kept = new();
                foreach (Field f in fields)
                {
                    if (f.Name.Length + f.Value.Length > budget) break;
                    budget -= f.Name.Length + f.Value.Length;
                    kept.Add(f);
                }
                fields = kept;
            }
            embeds.Add(e with { Title = title, Description = description, Fields = fields });
        }
        return this with
        {
            Content = Content is null ? null : Cut(Content, ContentCap),
            Username = Username is null ? null : Cut(Username, UsernameCap),
            Embeds = embeds,
        };
    }

    // Never between the halves of a character outside the basic plane (an emoji in
    // a trigger's message): half of one is text JSON can't carry.
    private static string Cut(string text, int cap)
    {
        if (cap <= 0) return string.Empty;
        if (text.Length <= cap) return text;
        int keep = Math.Max(0, cap - 1);
        if (keep > 0 && char.IsHighSurrogate(text[keep - 1])) keep--;
        return text[..keep] + "…";
    }
}
