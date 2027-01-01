using System;

namespace MediaBrowser.Controller.Net
{
    /// <summary>
    /// Who is asking, for an account with a limit on how many may watch at once.
    /// An account can be shared, so people are told apart by the device they signed in on, never by their address, which may change.
    /// </summary>
    /// <param name="UserId">The account.</param>
    /// <param name="UserName">The account's name, for the message.</param>
    /// <param name="DeviceId">The device.</param>
    /// <param name="Most">How many may watch at once.</param>
    public record Watcher(Guid UserId, string UserName, string DeviceId, int Most);
}
