using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using IntervalTimer.Core;
using Xunit;

namespace IntervalTimer.Core.Tests
{
    public class Aoe4WorldClientTests
    {
        [Fact]
        public void Default_user_agent_identifies_the_app_and_repo_without_email()
        {
            Assert.Equal(
                "IntervalTimerGameBar/1.0 (+https://github.com/coeus89/IntervalTimerGameBar; discord: https://discord.com/users/224923545455558656)",
                Aoe4WorldClient.DefaultUserAgent);
            Assert.DoesNotContain("@", Aoe4WorldClient.DefaultUserAgent);
            Assert.DoesNotContain("Mozilla", Aoe4WorldClient.DefaultUserAgent, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Search_and_last_game_requests_send_the_descriptive_user_agent()
        {
            var handler = new RecordingHandler();
            handler.Enqueue(@"{""players"":[{""name"":""Marinelord"",""profile_id"":6943917}]}");
            handler.Enqueue(@"{""game_id"": 11, ""ongoing"": false, ""kind"": ""rm_1v1""}");

            using var http = new HttpClient(handler);
            using var client = new Aoe4WorldClient(http, "https://aoe4world.com/api/v0");

            await client.SearchPlayersAsync("Marinelord");
            await client.GetLastGameAsync(6943917, includeCustom: false);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Contains("/players/search?query=Marinelord", handler.Requests[0].Uri);
            Assert.Contains("/players/6943917/games/last", handler.Requests[1].Uri);
            foreach (var request in handler.Requests)
            {
                Assert.Equal(Aoe4WorldClient.DefaultUserAgent, request.UserAgent);
            }
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            private readonly Queue<string> _bodies = new Queue<string>();

            public List<RecordedRequest> Requests { get; } = new List<RecordedRequest>();

            public void Enqueue(string body) => _bodies.Enqueue(body);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var userAgent = request.Headers.UserAgent.ToString();
                if (string.IsNullOrEmpty(userAgent) && request.Headers.TryGetValues("User-Agent", out var values))
                    userAgent = string.Join(" ", values);

                Requests.Add(new RecordedRequest(request.RequestUri!.ToString(), userAgent));
                var body = _bodies.Count > 0 ? _bodies.Dequeue() : "{}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(body)
                });
            }
        }

        private sealed class RecordedRequest
        {
            public RecordedRequest(string uri, string userAgent)
            {
                Uri = uri;
                UserAgent = userAgent;
            }

            public string Uri { get; }
            public string UserAgent { get; }
        }
    }
}
