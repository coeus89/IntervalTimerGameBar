using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>
    /// HttpClient wrapper for aoe4guides overlay builds. Sends a descriptive User-Agent,
    /// matching the AoE4 World client style used elsewhere in this repository's history.
    /// </summary>
    public sealed class Aoe4GuidesClient : IBuildOrderHttpClient, IDisposable
    {
        public const string DefaultUserAgent =
            "IntervalTimerGameBar/1.0 (+https://github.com/coeus89/IntervalTimerGameBar; discord: https://discord.com/users/224923545455558656)";

        private readonly HttpClient _http;
        private readonly bool _ownsHttp;

        public Aoe4GuidesClient()
            : this(CreateDefaultHttpClient(), true)
        {
        }

        public Aoe4GuidesClient(HttpClient httpClient)
            : this(httpClient, false)
        {
        }

        private Aoe4GuidesClient(HttpClient httpClient, bool ownsHttp)
        {
            if (httpClient == null) throw new ArgumentNullException("httpClient");
            _http = httpClient;
            _ownsHttp = ownsHttp;
        }

        public static HttpClient CreateDefaultHttpClient()
        {
            var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(15);
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return http;
        }

        public async Task<string> GetStringAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) throw new ArgumentException("url is required", "url");
            using (var response = await _http.GetAsync(url).ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        "aoe4guides returned " + (int)response.StatusCode + " for " + url + ".");
                }
                return body;
            }
        }

        public void Dispose()
        {
            if (_ownsHttp) _http.Dispose();
        }
    }
}
