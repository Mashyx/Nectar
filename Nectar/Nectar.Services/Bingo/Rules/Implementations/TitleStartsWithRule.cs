using System.Text;

namespace Nectar.Services.Bingo.Rules;

/// <summary>
/// The title starts with the same letter as the given text, or as the player's name when no text is given.
/// Accents, case and leading symbols are ignored, so "Élise" and "elden ring" both start with 'E'.
/// </summary>
public class TitleStartsWithRule : IBingoRule
{
    public TitleStartsWithRule(string? text = null)
    {
        Text = text;
    }
    
    public string? Text { get; }

    public async Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default)
    {
        string? text = Text ?? context.PlayerName;
        if (string.IsNullOrWhiteSpace(text))
            text = (await context.SteamApi.GetPlayerProfile()).Nickname;

        char? titleLetter = GetFirstLetter(context.Game.Title);
        return titleLetter is not null && titleLetter == GetFirstLetter(text);
    }

    private static char? GetFirstLetter(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        foreach (char character in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(character))
                return char.ToUpperInvariant(character);
        }

        return null;
    }
}
