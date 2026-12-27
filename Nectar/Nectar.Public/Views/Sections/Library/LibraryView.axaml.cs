using Avalonia;
using Avalonia.Controls;
using System.ComponentModel;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Nectar.Public.ViewModels;

namespace Nectar.Public.Views;

public partial class LibraryView : UserControl
{
    private const double MinimumCardWidth = 220;
    private const double CardSpacing = 16;

    private bool _isAttached;
    private LibraryViewModel? _shownViewModel;

    // The position to scroll back to, until the list has been laid out and can actually be scrolled there.
    private Vector? _offsetToRestore;

    public LibraryView()
    {
        InitializeComponent();
        GameScrollViewer.SizeChanged += (_, eventArguments) => UpdateColumnCount(eventArguments.NewSize.Width);
        GameScrollViewer.ScrollChanged += (_, _) => RememberScrollOffset();
        GameScrollViewer.LayoutUpdated += (_, _) => RestoreScrollOffset();

        // The box only lists tags once something is typed; a click should show them too. The text box inside
        // handles the click itself, so handled events are asked for as well.
        TagFilterBox.AddHandler(PointerReleasedEvent, OnTagFilterClicked, handledEventsToo: true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnAttachedToVisualTree(eventArguments);
        _isAttached = true;
        NotifyShown();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArguments)
    {
        base.OnDetachedFromVisualTree(eventArguments);
        _isAttached = false;
        if (_shownViewModel is not null)
            _shownViewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _shownViewModel = null;
    }

    protected override void OnDataContextChanged(EventArgs eventArguments)
    {
        base.OnDataContextChanged(eventArguments);
        NotifyShown();
    }

    // The view model outlives this view, so every time the page is shown it is told to bring its data up to date.
    private void NotifyShown()
    {
        if (!_isAttached || DataContext is not LibraryViewModel viewModel || viewModel == _shownViewModel)
            return;

        _shownViewModel = viewModel;
        _offsetToRestore = viewModel.ScrollOffset;
        TagFilterBox.ItemsSource = viewModel.TagCatalog;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Reload();
    }

    // The tag list is filled from here rather than bound in the view: on leaving the page a binding empties the list
    // while the text is still bound, and the box then writes the half-typed search back over the picked tag.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArguments)
    {
        if (eventArguments.PropertyName == nameof(LibraryViewModel.TagCatalog) && sender is LibraryViewModel viewModel)
            TagFilterBox.ItemsSource = viewModel.TagCatalog;
    }

    private void RememberScrollOffset()
    {
        // Not while restoring (the new list still starts at the top) or once the page is being taken down.
        if (_isAttached && _offsetToRestore is null && _shownViewModel is not null)
            _shownViewModel.ScrollOffset = GameScrollViewer.Offset;
    }

    private void RestoreScrollOffset()
    {
        if (_offsetToRestore is not { } offset || _shownViewModel is not { VisibleGameRows.Count: > 0 } ||
            GameScrollViewer.Viewport.Height <= 0 || GameScrollViewer.Extent.Height <= 0)
            return;

        _offsetToRestore = null;
        GameScrollViewer.Offset = offset;
    }

    private void OnTagFilterClicked(object? sender, PointerReleasedEventArgs eventArguments)
    {
        // Only clicks in the text field: not on the clear button, and not on a tag in the opened list.
        if (eventArguments.Source is Visual source && source.FindAncestorOfType<TextBox>(includeSelf: true) is not null &&
            source.FindAncestorOfType<Button>(includeSelf: true) is null)
        {
            TagFilterBox.IsDropDownOpen = true;
        }
    }

    private void UpdateColumnCount(double availableWidth)
    {
        if (DataContext is LibraryViewModel viewModel)
        {
            viewModel.ColumnCount = Math.Max(1, (int)(availableWidth / (MinimumCardWidth + CardSpacing)));
        }
    }
}
