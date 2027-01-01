namespace Jellyfin.Api.Attributes;

/// <summary>
/// What a request means for who is watching.
/// </summary>
public enum WatchStep
{
    /// <summary>
    /// Asks how to play something, just before playing it.
    /// </summary>
    Ask,

    /// <summary>
    /// Fetches a piece of a film.
    /// </summary>
    Fetch,

    /// <summary>
    /// Says that it started.
    /// </summary>
    Start,

    /// <summary>
    /// Says that it is still there.
    /// </summary>
    Progress,

    /// <summary>
    /// Says that it stopped.
    /// </summary>
    Stop
}
