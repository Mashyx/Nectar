namespace Nectar.Public.Models;

public enum BingoCellStatus
{
    /// <summary>No game on the cell yet.</summary>
    Empty,
    Checking,

    /// <summary>The game meets the rule and every achievement is unlocked.</summary>
    Completed,

    /// <summary>The game meets the rule, but not every achievement is unlocked yet.</summary>
    InProgress,

    /// <summary>The game meets the rule and has every achievement, but was not played for three hours yet.</summary>
    NeedsPlaytime,

    /// <summary>The game does not meet the cell's rule.</summary>
    NotCompleted,

    /// <summary>The cell could not be checked, for example because Steam could not be reached.</summary>
    Failed
}
