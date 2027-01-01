using System;
using System.IO;
using MediaBrowser.Controller.Net;
using Xunit;

namespace Jellyfin.Controller.Tests
{
    public class WatchLimitTests
    {
        private readonly Guid _user = Guid.NewGuid();
        private readonly DateTime _now = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void TheFifthIsRefusedAndTheFourGoOn()
        {
            Four();
            Refused("e", 1);
            WatchLimit.Ask(Who("A"), At(1)); // another episode
            WatchLimit.Fetch(Who("b"), At(1))(At(1));
            WatchLimit.Start(Who("e"), false, At(1)); // one that plays anyway gets no place
            Refused("e", 1);
        }

        [Fact]
        public void LookingAroundTakesNoPlace()
        {
            for (var i = 0; i < 9; i++)
            {
                WatchLimit.Ask(Who("looks" + i), At(0));
            }

            Four();
        }

        [Fact]
        public void APausedOneKeepsItsPlace()
        {
            Four();
            WatchLimit.Progress(Who("a"), true, At(0));
            for (var m = 0; m < 175; m += 5)
            {
                foreach (var d in new[] { "b", "c", "d" })
                {
                    WatchLimit.Progress(Who(d), false, At(m));
                }

                Refused("e", m);
            }

            WatchLimit.Progress(Who("a"), false, At(175));
            Refused("e", 176);
        }

        [Fact]
        public void AStoppedOneLeavesAfterTheTimeForTheNextEpisode()
        {
            Four();
            WatchLimit.Stop(Who("a"), At(1));
            Refused("e", 2);
            WatchLimit.Start(Who("a"), false, At(2));
            Refused("e", 5);
            WatchLimit.Stop(Who("a"), At(5));
            WatchLimit.Ask(Who("e"), At(8));
            WatchLimit.Start(Who("e"), false, At(8));
            Refused("a", 8);
            WatchLimit.Leave(_user, "e");
            WatchLimit.Ask(Who("a"), At(8));
        }

        [Fact]
        public void APlayerThatVanishedLeavesUnlessItIsStillFetching()
        {
            Four();
            var done = WatchLimit.Fetch(Who("a"), At(0));
            foreach (var d in new[] { "b", "c", "d" })
            {
                WatchLimit.Progress(Who(d), false, At(60));
            }

            Refused("e", 60);
            done(At(60));
            Refused("e", 69);
            WatchLimit.Progress(Who("b"), false, At(69));
            WatchLimit.Ask(Who("e"), At(71));
        }

        [Fact]
        public void ARestartTakesNobodysPlace()
        {
            var file = Path.GetTempFileName();
            WatchLimit.Keep(file, At(0));
            Four();
            WatchLimit.Progress(Who("a"), true, At(0));
            WatchLimit.Keep(file, At(1));
            Refused("e", 2);
            WatchLimit.Ask(Who("a"), At(2));
            File.Delete(file);
        }

        private void Four()
        {
            foreach (var d in new[] { "a", "b", "c", "d" })
            {
                WatchLimit.Ask(Who(d), At(0));
                WatchLimit.Start(Who(d), false, At(0));
            }
        }

        private void Refused(string device, int minute) => Assert.Throws<WatchLimitException>(() => WatchLimit.Ask(Who(device), At(minute)));

        private Watcher Who(string device) => new(_user, "guest", device, 4);

        private DateTime At(int minute) => _now.AddMinutes(minute);
    }
}
