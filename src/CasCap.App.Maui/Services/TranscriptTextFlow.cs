using System.Globalization;

namespace CasCap.Services;

/// <summary>Finds a lossless text boundary for lines beside a floating action.</summary>
internal static class TranscriptTextFlow
{
    /// <summary>Finds the longest fitting prefix, preferring whitespace and never splitting a text element.</summary>
    /// <param name="text">The full utterance.</param>
    /// <param name="fits">Measures whether a prefix fits beside the action.</param>
    /// <returns>The UTF-16 offset at which full-width continuation starts.</returns>
    public static int FindSplit(string text, Func<string, bool> fits)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(fits);
        if (text.Length == 0 || fits(text))
            return text.Length;
        var starts = StringInfo.ParseCombiningCharacters(text);
        var low = 1;
        var high = starts.Length;
        var fitted = 0;
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            var end = middle == starts.Length ? text.Length : starts[middle];
            if (fits(text[..end]))
            {
                fitted = end;
                low = middle + 1;
            }
            else
                high = middle - 1;
        }
        if (fitted == 0)
            return starts.Length == 1 ? text.Length : starts[1];
        for (var index = fitted - 1; index >= 0; index--)
            if (char.IsWhiteSpace(text[index]))
                return index + 1;
        return fitted;
    }

    /// <summary>Finds the earliest word boundary whose suffix fits beside a trailing label.</summary>
    /// <param name="text">The remaining utterance.</param>
    /// <param name="fits">Measures whether a suffix fits on one line beside the label.</param>
    /// <returns>The UTF-16 offset at which the last line starts.</returns>
    public static int FindTailSplit(string text, Func<string, bool> fits)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(fits);
        if (text.Length == 0 || fits(text))
            return 0;
        var starts = StringInfo.ParseCombiningCharacters(text);
        var low = 1;
        var high = starts.Length - 1;
        var fitted = text.Length;
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            if (fits(text[starts[middle]..]))
            {
                fitted = starts[middle];
                high = middle - 1;
            }
            else
                low = middle + 1;
        }
        if (fitted == text.Length)
            return text.Length;
        foreach (var index in starts)
            if (index >= fitted && char.IsWhiteSpace(text[index - 1]))
                return index;
        return fitted;
    }
}
