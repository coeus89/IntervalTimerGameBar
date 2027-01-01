using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace IntervalTimer.Core
{
    /// <summary>
    /// HttpClient wrapper for the public AoE4 World API. Sends a descriptive User-Agent and
    /// never impersonates a browser, per https://aoe4world.com/api usage notes.
    /// </summary>
    public sealed class Aoe4WorldClient : IAoe4WorldClient, IDisposable
    {
        public const string DefaultBaseUrl = "https://aoe4world.com/api/v0";
        public const string DefaultUserAgent =
            "IntervalTimerGameBar/1.0 (+https://github.com/coeus89/IntervalTimerGameBar; discord: https://discord.com/users/224923545455558656)";

        private readonly HttpClient _http;
        private readonly bool _ownsHttp;
        private readonly string _baseUrl;

        public Aoe4WorldClient()
            : this(CreateDefaultHttpClient(), DefaultBaseUrl, true)
        {
        }

        public Aoe4WorldClient(HttpClient httpClient, string baseUrl = DefaultBaseUrl)
            : this(httpClient, baseUrl, false)
        {
        }

        private Aoe4WorldClient(HttpClient httpClient, string baseUrl, bool ownsHttp)
        {
            if (httpClient == null) throw new ArgumentNullException("httpClient");
            _http = httpClient;
            _ownsHttp = ownsHttp;
            _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.TrimEnd('/');
        }

        public static HttpClient CreateDefaultHttpClient()
        {
            var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(10);
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return http;
        }

        public async Task<Aoe4PlayerIdentity> GetPlayerAsync(long profileId)
        {
            if (profileId <= 0) throw new ArgumentOutOfRangeException("profileId");
            var json = await GetStringAsync("/players/" + profileId.ToString(CultureInfo.InvariantCulture))
                .ConfigureAwait(false);
            try
            {
                return Aoe4WorldJson.ParsePlayer(json);
            }
            catch (FormatException ex)
            {
                throw new Aoe4ApiException("AoE4 World returned an unexpected player payload.", ex);
            }
        }

        public async Task<IList<Aoe4PlayerIdentity>> SearchPlayersAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) throw new ArgumentException("query is required", "query");
            var url = "/players/search?query=" + Uri.EscapeDataString(query.Trim());
            var json = await GetStringAsync(url).ConfigureAwait(false);
            try
            {
                return Aoe4WorldJson.ParsePlayerSearch(json);
            }
            catch (FormatException ex)
            {
                throw new Aoe4ApiException("AoE4 World returned an unexpected search payload.", ex);
            }
        }

        public async Task<Aoe4LastGame> GetLastGameAsync(long profileId, bool includeCustom)
        {
            if (profileId <= 0) throw new ArgumentOutOfRangeException("profileId");
            var url = "/players/" + profileId.ToString(CultureInfo.InvariantCulture) + "/games/last";
            if (includeCustom) url += "?include_custom=true";
            var json = await GetStringAsync(url).ConfigureAwait(false);
            try
            {
                return Aoe4WorldJson.ParseLastGame(json);
            }
            catch (FormatException ex)
            {
                throw new Aoe4ApiException("AoE4 World returned an unexpected last-game payload.", ex);
            }
        }

        private async Task<string> GetStringAsync(string relativeUrl)
        {
            HttpResponseMessage response = null;
            HttpRequestMessage request = null;
            try
            {
                request = new HttpRequestMessage(HttpMethod.Get, _baseUrl + relativeUrl);
                request.Headers.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
                response = await _http.SendAsync(request).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (response.IsSuccessStatusCode) return body;

                var status = (int)response.StatusCode;
                var apiError = Aoe4WorldJson.ParseErrorMessage(body);
                var message = !string.IsNullOrEmpty(apiError)
                    ? apiError
                    : "AoE4 World request failed (" + status.ToString(CultureInfo.InvariantCulture) + ").";
                var transient = status == 408 || status == 429 || status >= 500
                    || response.StatusCode == HttpStatusCode.RequestTimeout;
                throw new Aoe4ApiException(message, status, transient);
            }
            catch (Aoe4ApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Aoe4ApiException("Could not reach AoE4 World.", ex);
            }
            finally
            {
                if (response != null) response.Dispose();
                if (request != null) request.Dispose();
            }
        }

        public void Dispose()
        {
            if (_ownsHttp) _http.Dispose();
        }
    }
}
