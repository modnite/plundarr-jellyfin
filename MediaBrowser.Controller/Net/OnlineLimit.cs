using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace MediaBrowser.Controller.Net
{
    /// <summary>
    /// Keeps an account on no more devices at once than it may be (the user's MaxActiveSessions).
    /// A device is online from its sign-in or first request until it signs out or asked nothing for ten minutes.
    /// </summary>
    public static class OnlineLimit
    {
        private static readonly TimeSpan _stay = TimeSpan.FromMinutes(10);
        private static readonly Lock _lock = new();
        private static readonly Dictionary<Guid, Dictionary<string, DateTime>> _online = [];

        /// <summary>
        /// Notes that a device is online, or refuses it when the most are online already.
        /// </summary>
        /// <param name="userId">The user.</param>
        /// <param name="userName">The user's name, for the message.</param>
        /// <param name="deviceId">The device the user signed in on.</param>
        /// <param name="most">The most devices at once, 0 for any number.</param>
        /// <param name="now">The time in UTC.</param>
        /// <exception cref="OnlineLimitException">The most are online already.</exception>
        public static void Enter(Guid userId, string userName, string deviceId, int most, DateTime now)
        {
            if (most < 1)
            {
                return;
            }

            lock (_lock)
            {
                if (!_online.TryGetValue(userId, out var devices))
                {
                    _online[userId] = devices = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                }

                foreach (var gone in devices.Where(d => now - d.Value > _stay).Select(d => d.Key).ToList())
                {
                    devices.Remove(gone);
                }

                if (!devices.ContainsKey(deviceId) && devices.Count >= most)
                {
                    throw new OnlineLimitException(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} is already online on {1} devices, the most at once. Try again in a few minutes.",
                        userName,
                        most));
                }

                devices[deviceId] = now;
            }
        }

        /// <summary>
        /// Gives a device's place free.
        /// </summary>
        /// <param name="userId">The user.</param>
        /// <param name="deviceId">The device.</param>
        public static void Leave(Guid userId, string deviceId)
        {
            lock (_lock)
            {
                if (_online.TryGetValue(userId, out var devices))
                {
                    devices.Remove(deviceId);
                }
            }
        }
    }
}
