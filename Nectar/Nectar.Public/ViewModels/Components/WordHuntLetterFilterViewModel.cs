using CommunityToolkit.Mvvm.ComponentModel;

namespace Nectar.Public.ViewModels.Components;

public partial class WordHuntLetterFilterViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isActive;

    public WordHuntLetterFilterViewModel(string title, string key)
    {
        Title = title;
        Key = key;
    }

    public string Title { get; }
    public string Key { get; }
}
