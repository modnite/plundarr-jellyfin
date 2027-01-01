using System;
using MediaBrowser.Controller.Net;
using Xunit;

namespace Jellyfin.Controller.Tests
{
    public class OnlineLimitTests
    {
        private readonly Guid _user = Guid.NewGuid();
        private readonly DateTime _now = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void TheFifthDeviceIsRefused()
        {
            for (var i = 0; i < 4; i++)
            {
                Enter("device" + i, 0);
            }

            Assert.Throws<OnlineLimitException>(() => Enter("device4", 1));
            Enter("DEVICE2", 1); // one that is online may go on
        }

        [Fact]
        public void APlaceComesFree()
        {
            for (var i = 0; i < 4; i++)
            {
                Enter("device" + i, 0);
            }

            OnlineLimit.Leave(_user, "device0");
            Enter("device4", 1);
            Assert.Throws<OnlineLimitException>(() => Enter("device0", 2));

            Enter("device4", 9);
            Enter("device0", 11); // 1, 2 and 3 asked nothing for ten minutes
            Enter("device1", 11);
            Enter("device2", 11);
            Assert.Throws<OnlineLimitException>(() => Enter("device3", 11));
        }

        [Fact]
        public void NoLimitMeansAnyNumber()
        {
            for (var i = 0; i < 50; i++)
            {
                OnlineLimit.Enter(_user, "che", "device" + i, 0, _now);
            }
        }

        private void Enter(string device, int minutes)
            => OnlineLimit.Enter(_user, "guest", device, 4, _now.AddMinutes(minutes));
    }
}
