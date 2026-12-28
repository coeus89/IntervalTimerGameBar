using System.Collections.Generic;
using System.Threading.Tasks;
using IntervalTimer.Core;
using Xunit;

namespace IntervalTimer.Core.Tests
{
    public class Aoe4PlayerResolverTests
    {
        [Theory]
        [InlineData("6943917", 6943917L, true)]
        [InlineData(" 42 ", 42L, true)]
        [InlineData("beastyqt", 0L, false)]
        [InlineData("12ab", 0L, false)]
        [InlineData("", 0L, false)]
        public void TryParseProfileId_accepts_numeric_ids_only(string input, long expected, bool ok)
        {
            long id;
            Assert.Equal(ok, Aoe4PlayerResolver.TryParseProfileId(input, out id));
            if (ok) Assert.Equal(expected, id);
        }

        [Fact]
        public async Task Resolve_numeric_query_loads_the_profile()
        {
            var client = new FakeAoe4WorldClient
            {
                Player = new Aoe4PlayerIdentity(6943917, "Marinelord")
            };

            var player = await Aoe4PlayerResolver.ResolveAsync(client, "6943917");
            Assert.Equal("Marinelord", player.Name);
            Assert.Equal(6943917L, player.ProfileId);
        }

        [Fact]
        public async Task Resolve_name_prefers_an_exact_case_insensitive_match()
        {
            var client = new FakeAoe4WorldClient
            {
                SearchResults = new List<Aoe4PlayerIdentity>
                {
                    new Aoe4PlayerIdentity(1, "beastyqt fan"),
                    new Aoe4PlayerIdentity(2, "Beastyqt"),
                    new Aoe4PlayerIdentity(3, "other")
                }
            };

            var player = await Aoe4PlayerResolver.ResolveAsync(client, "beastyqt");
            Assert.Equal(2L, player.ProfileId);
        }

        [Fact]
        public async Task Resolve_short_name_is_rejected()
        {
            var client = new FakeAoe4WorldClient();
            var ex = await Assert.ThrowsAsync<Aoe4ApiException>(() => Aoe4PlayerResolver.ResolveAsync(client, "ab"));
            Assert.Contains("at least 3 characters", ex.Message);
        }

        [Fact]
        public async Task Resolve_unknown_name_is_not_found()
        {
            var client = new FakeAoe4WorldClient();
            var ex = await Assert.ThrowsAsync<Aoe4ApiException>(() => Aoe4PlayerResolver.ResolveAsync(client, "zzz"));
            Assert.True(ex.IsNotFound);
        }
    }
}
