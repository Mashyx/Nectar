namespace Nectar.Services.Bingo.Boards;

/// <summary>A board file or share code could not be read. The message can be shown to the player as it is.</summary>
public sealed class BingoFormatException : Exception
{
    public BingoFormatException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
