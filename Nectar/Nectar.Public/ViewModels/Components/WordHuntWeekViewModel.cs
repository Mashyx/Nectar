namespace Nectar.Public.ViewModels.Components;

public sealed class WordHuntWeekViewModel
{
    public WordHuntWeekViewModel(string title, DateTime? startDate)
    {
        Title = title;
        StartDate = startDate;
    }

    public string Title { get; }
    public DateTime? StartDate { get; }
}
