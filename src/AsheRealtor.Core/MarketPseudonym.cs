using System.Globalization;
using System.Text;

namespace AsheRealtor.Core;

public static class MarketPseudonym
{
    public const string Guidance = "Use 1–32 characters. Letters, numbers, spaces, apostrophes, dots, hyphens and underscores are welcome.";

    public static bool TryRead(string? value, out string pseudonym)
    {
        pseudonym = string.Empty;
        var trimmed = value?.Trim(' ');
        if (string.IsNullOrEmpty(trimmed)) return false;
        var hasLetterOrDigit = false;
        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune)) hasLetterOrDigit = true;
            else if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark)
                && rune.Value is not (' ' or '\'' or '’' or '.' or '-' or '_'))
                return false;
        }
        if (!hasLetterOrDigit || StringInfo.ParseCombiningCharacters(trimmed).Length > 32)
            return false;
        pseudonym = trimmed.Normalize();
        return true;
    }
}
