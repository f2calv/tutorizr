using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CasCap.Services;

/// <summary>Stores only one rating per tutor item in app-private storage. File age determines expiry.</summary>
internal sealed class ReplyFeedbackStore(string directory, TimeProvider time)
{
    internal void Prune()
    {
        if (!Directory.Exists(directory))
            return;
        var cutoff = time.GetUtcNow().UtcDateTime.AddDays(-30);
        foreach (var file in Directory.EnumerateFiles(directory))
            if (File.GetLastWriteTimeUtc(file) <= cutoff)
                File.Delete(file);
    }

    internal bool TrySave(TranscriptMessage message, bool helpful)
    {
        if (!message.CanRate)
            throw new InvalidOperationException("A rating requires an identified tutor reply and revision.");
        try
        {
            Save(message, helpful);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        message.Helpful = helpful;
        return true;
    }

    private void Save(TranscriptMessage message, bool helpful)
    {
        Directory.CreateDirectory(directory);
        Prune();
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{message.DefinitionVersion}\n{message.ReplyId}")));
        var path = Path.Combine(directory, key + ".json");
        var temporary = path + ".tmp";
        try
        {
            using (var stream = File.Create(temporary))
            using (var writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("replyId", message.ReplyId);
                writer.WriteString("definitionVersion", message.DefinitionVersion);
                writer.WriteBoolean("helpful", helpful);
                writer.WriteEndObject();
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
