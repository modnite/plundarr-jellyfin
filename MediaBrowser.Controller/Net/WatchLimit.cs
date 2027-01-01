using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace MediaBrowser.Controller.Net
{
    /// <summary>
    /// Lets no more people watch with an account at once than it may (the user's MaxActiveSessions).
    /// A device has a place from when it starts playing until it stops. Pausing doesn't lose it, looking around doesn't take one.
    /// </summary>
    public static class WatchLimit
    {
        /// <summary>
        /// The key of the <see cref="Watcher"/> in a request's items.
        /// </summary>
        public const string Key = "Watcher";

        // After a stop: time for the next episode, another sound track or a skip, which stop and start again.
        private static readonly TimeSpan _next = TimeSpan.FromMinutes(2);

        // A player says every ten seconds that it is playing. One that was playing and says nothing for this long is gone.
        private static readonly TimeSpan _gone = TimeSpan.FromMinutes(10);

        // Many players say nothing while paused, so silence means nothing then. Only for a player that was closed without saying so.
        private static readonly TimeSpan _paused = TimeSpan.FromHours(3);

        private static readonly Lock _lock = new();
        private static Dictionary<string, Place> _places = new(StringComparer.OrdinalIgnoreCase);
        private static string? _file;

        private enum State
        {
            Playing,
            Paused,
            Stopped
        }

        /// <summary>
        /// Keeps the places in a file, so that a restart takes nobody's place. Reads those that are there.
        /// </summary>
        /// <param name="file">The file.</param>
        /// <param name="now">The time in UTC.</param>
        public static void Keep(string file, DateTime now)
        {
            lock (_lock)
            {
                _file = file;
                _places = new(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var (key, state) in JsonSerializer.Deserialize<Dictionary<string, State>>(File.ReadAllText(file)) ?? [])
                    {
                        _places[key] = new Place { State = state, Seen = now };
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                {
                    // No file yet, or a broken one: nobody has a place.
                }
            }
        }

        /// <summary>
        /// Refuses a device that wants to play when there is no place for it. Takes no place yet.
        /// </summary>
        /// <param name="who">Who is asking.</param>
        /// <param name="now">The time in UTC.</param>
        /// <exception cref="WatchLimitException">There is no place.</exception>
        public static void Ask(Watcher who, DateTime now)
        {
            lock (_lock)
            {
                Find(who, now, false);
            }
        }

        /// <summary>
        /// A device started playing. It already has its film, so it isn't refused here.
        /// </summary>
        /// <param name="who">Who is playing.</param>
        /// <param name="paused">Whether it starts paused.</param>
        /// <param name="now">The time in UTC.</param>
        public static void Start(Watcher who, bool paused, DateTime now)
        {
            lock (_lock)
            {
                try
                {
                    Set(Find(who, now, true)!, paused ? State.Paused : State.Playing, now);
                }
                catch (WatchLimitException)
                {
                    // For example a film kept on the phone.
                }
            }
        }

        /// <summary>
        /// A device says that it is still playing or paused.
        /// </summary>
        /// <param name="who">Who is playing.</param>
        /// <param name="paused">Whether it is paused, null when it didn't say.</param>
        /// <param name="now">The time in UTC.</param>
        public static void Progress(Watcher who, bool? paused, DateTime now)
        {
            lock (_lock)
            {
                if (_places.TryGetValue(Name(who), out var place))
                {
                    Set(place, paused is null ? place.State : paused.Value ? State.Paused : State.Playing, now);
                }
            }
        }

        /// <summary>
        /// A device stopped playing.
        /// </summary>
        /// <param name="who">Who stopped.</param>
        /// <param name="now">The time in UTC.</param>
        public static void Stop(Watcher who, DateTime now)
        {
            lock (_lock)
            {
                if (_places.TryGetValue(Name(who), out var place))
                {
                    Set(place, State.Stopped, now);
                }
            }
        }

        /// <summary>
        /// A device signed out.
        /// </summary>
        /// <param name="userId">The account.</param>
        /// <param name="deviceId">The device.</param>
        public static void Leave(Guid userId, string deviceId)
        {
            lock (_lock)
            {
                if (_places.Remove(Name(userId, deviceId)))
                {
                    Save();
                }
            }
        }

        /// <summary>
        /// A device fetches a piece of a film. The place can't get lost until it has it.
        /// </summary>
        /// <param name="who">Who is asking.</param>
        /// <param name="now">The time in UTC.</param>
        /// <returns>To call with the time when the piece was sent.</returns>
        /// <exception cref="WatchLimitException">There is no place.</exception>
        public static Action<DateTime> Fetch(Watcher who, DateTime now)
        {
            lock (_lock)
            {
                var place = Find(who, now, true)!;
                place.Fetching++;
                place.Seen = now;
                return done =>
                {
                    lock (_lock)
                    {
                        place.Fetching--;
                        if (place.State != State.Stopped)
                        {
                            place.Seen = done;
                        }
                    }
                };
            }
        }

        private static string Name(Watcher who) => Name(who.UserId, who.DeviceId);

        private static string Name(Guid userId, string deviceId) => userId.ToString("N", CultureInfo.InvariantCulture) + " " + deviceId;

        private static Place? Find(Watcher who, DateTime now, bool take)
        {
            var name = Name(who);
            if (_places.TryGetValue(name, out var place))
            {
                return place;
            }

            var user = Name(who.UserId, string.Empty);
            var gone = _places.Where(p => Gone(p.Value, now)).Select(p => p.Key).ToList();
            gone.ForEach(p => _places.Remove(p));
            if (_places.Keys.Count(p => p.StartsWith(user, StringComparison.OrdinalIgnoreCase)) >= who.Most)
            {
                throw new WatchLimitException(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} are already watching as {1}. Try again when one of them stops.",
                    who.Most,
                    who.UserName));
            }

            if (take)
            {
                _places[name] = place = new Place { Seen = now };
                Save();
            }

            return place;
        }

        private static bool Gone(Place place, DateTime now) => now - place.Seen > place.State switch
        {
            State.Stopped => _next,
            _ when place.Fetching > 0 => TimeSpan.MaxValue,
            State.Paused => _paused,
            _ => _gone
        };

        private static void Set(Place place, State state, DateTime now)
        {
            place.Seen = now;
            if (place.State != state)
            {
                place.State = state;
                Save();
            }
        }

        private static void Save()
        {
            if (_file is null)
            {
                return;
            }

            try
            {
                File.WriteAllText(_file, JsonSerializer.Serialize(_places.ToDictionary(p => p.Key, p => p.Value.State)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The places still hold until the next restart.
            }
        }

        private sealed class Place
        {
            public State State { get; set; }

            public DateTime Seen { get; set; }

            public int Fetching { get; set; }
        }
    }
}
