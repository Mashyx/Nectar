namespace Nectar.Public.Models;

public enum LibrarySortOrder
{
    RecentlyPlayed,
    MostPlayed,
    Title,
    Completion
}

public record LibrarySortOption(string Title, LibrarySortOrder Order);
