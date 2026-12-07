namespace Nectar.Public.Services;

public class NavigationService
{
    public event EventHandler<object>? PageOpened;
    public event EventHandler? BackRequested;

    public void OpenPage(object page) => PageOpened?.Invoke(this, page);

    public void GoBack() => BackRequested?.Invoke(this, EventArgs.Empty);
}
