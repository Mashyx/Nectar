using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Nectar.Public.Views;

public partial class BingoCellModal : UserControl
{
    public static readonly StyledProperty<bool> IsEditingProperty =
        AvaloniaProperty.Register<BingoCellModal, bool>(nameof(IsEditing));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<BingoCellModal, ICommand?>(nameof(CloseCommand));

    public bool IsEditing
    {
        get => GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public BingoCellModal()
    {
        InitializeComponent();
    }

    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender))
        {
            CloseCommand?.Execute(null);
        }
    }
}