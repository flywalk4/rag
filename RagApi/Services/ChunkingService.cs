using System.Text;
using System.Text.RegularExpressions;

namespace RagApi.Services;

public class ChunkingService
{
    private static readonly Regex SentenceEnd = new(@"(?<=[.!?])\s+", RegexOptions.Compiled);

    public List<string> Chunk(string text, int targetSize)
    {
        // Normalise line endings and split into paragraphs on blank lines
        var normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
        var paragraphs = normalized
            .Split(["\n\n"], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p));

        var chunks = new List<string>();

        foreach (var para in paragraphs)
        {
            if (para.Length <= targetSize)
            {
                chunks.Add(para);
                continue;
            }

            // Paragraph is too long — split on sentence boundaries
            var sentences = SentenceEnd.Split(para);
            var current = new StringBuilder();

            foreach (var sentence in sentences)
            {
                var trimmed = sentence.Trim();
                if (trimmed.Length == 0)
                    continue;

                if (current.Length > 0 && current.Length + trimmed.Length + 1 > targetSize)
                {
                    chunks.Add(current.ToString().Trim());
                    current.Clear();
                }

                if (current.Length > 0)
                    current.Append(' ');
                current.Append(trimmed);
            }

            if (current.Length > 0)
                chunks.Add(current.ToString().Trim());
        }

        return chunks.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
    }
}
