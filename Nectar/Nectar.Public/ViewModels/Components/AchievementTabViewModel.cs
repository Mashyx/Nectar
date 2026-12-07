using CommunityToolkit.Mvvm.ComponentModel;

namespace Nectar.Public.ViewModels.Components;

public partial class AchievementTabViewModel : ObservableObject
{
    [ObservableProperty]
    private int _count;

    [ObservableProperty]
    private bool _isActive;

    public AchievementTabViewModel(string title, bool? showUnlocked)
    {
        Title = title;
        ShowUnlocked = showUnlocked;
    }

    public string Title { get; }

    /// <summary>True for unlocked achievements, false for locked ones, or null for all of them.</summary>
    public bool? ShowUnlocked { get; }
}
