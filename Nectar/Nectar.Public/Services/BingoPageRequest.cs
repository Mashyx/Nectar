namespace Nectar.Public.Services;

/// <summary>
/// What the bingo page should show the next time it opens. Other pages, such as Home, set it before they navigate
/// there; the bingo page takes it once, so a later visit opens the last board again.
/// </summary>
public sealed class BingoPageRequest
{
    private Guid? _boardId;
    private int? _newBoardSize;

    public void OpenBoard(Guid boardId)
    {
        _boardId = boardId;
        _newBoardSize = null;
    }

    public void CreateBoard(int size)
    {
        _newBoardSize = size;
        _boardId = null;
    }

    public (Guid? BoardId, int? NewBoardSize) Take()
    {
        (Guid? BoardId, int? NewBoardSize) request = (_boardId, _newBoardSize);
        _boardId = null;
        _newBoardSize = null;
        return request;
    }
}
