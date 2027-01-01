using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using IntervalTimer.Core.BuildOrders;
using Xunit;

namespace IntervalTimer.Core.Tests.BuildOrders
{
    public class BuildOrderLoaderTests
    {
        [Theory]
        [InlineData("TUl77gWBVBqtsY8yNuMe", "TUl77gWBVBqtsY8yNuMe")]
        [InlineData("https://aoe4guides.com/builds/TUl77gWBVBqtsY8yNuMe", "TUl77gWBVBqtsY8yNuMe")]
        [InlineData("https://www.aoe4guides.com/builds/TUl77gWBVBqtsY8yNuMe", "TUl77gWBVBqtsY8yNuMe")]
        [InlineData("https://aoe4guides.com/api/builds/TUl77gWBVBqtsY8yNuMe?overlay=true", "TUl77gWBVBqtsY8yNuMe")]
        public void ExtractId_accepts_raw_id_and_urls(string input, string expected)
        {
            Assert.True(BuildOrderIds.TryExtractId(input, out var id));
            Assert.Equal(expected, id);
        }

        [Fact]
        public async Task LoadAsync_fetches_overlay_url_and_caches()
        {
            var http = new FakeHttp { Body = BuildOrderParserTests.SampleJson };
            var cache = new MemoryBuildOrderCache();
            var loader = new BuildOrderLoader(http, cache);

            var first = await loader.LoadAsync("https://aoe4guides.com/builds/abc12345");
            Assert.True(first.Success, string.Join("; ", first.Errors));
            Assert.Equal("network", first.Origin);
            Assert.Equal(1, http.Calls);
            Assert.Equal(BuildOrderIds.OverlayApiUrl("abc12345"), http.LastUrl);

            var second = await loader.LoadAsync("abc12345");
            Assert.True(second.Success);
            Assert.Equal("cache", second.Origin);
            Assert.Equal(1, http.Calls);
        }

        [Fact]
        public async Task LoadAsync_accepts_pasted_json()
        {
            var loader = new BuildOrderLoader(new FakeHttp(), new MemoryBuildOrderCache());
            var result = await loader.LoadAsync(BuildOrderParserTests.SampleJson);
            Assert.True(result.Success);
            Assert.Equal("paste", result.Origin);
        }

        [Fact]
        public void LoadFile_reads_json_from_disk()
        {
            var path = Path.Combine(Path.GetTempPath(), "bo-loader-test.json");
            File.WriteAllText(path, BuildOrderParserTests.SampleJson);
            try
            {
                var loader = new BuildOrderLoader(null, new MemoryBuildOrderCache());
                var result = loader.LoadFile(path);
                Assert.True(result.Success, string.Join("; ", result.Errors));
                Assert.Equal("file", result.Origin);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void Default_user_agent_is_descriptive()
        {
            Assert.Contains("IntervalTimerGameBar", Aoe4GuidesClient.DefaultUserAgent);
            Assert.Contains("github.com/coeus89/IntervalTimerGameBar", Aoe4GuidesClient.DefaultUserAgent);
        }

        private sealed class FakeHttp : IBuildOrderHttpClient
        {
            public string Body { get; set; }
            public int Calls { get; private set; }
            public string LastUrl { get; private set; }

            public Task<string> GetStringAsync(string url)
            {
                Calls++;
                LastUrl = url;
                return Task.FromResult(Body ?? "{}");
            }
        }
    }
}
