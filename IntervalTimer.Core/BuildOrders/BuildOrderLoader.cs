using System;
using System.IO;
using System.Threading.Tasks;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Result of loading a build from aoe4guides, pasted JSON, a file, or the cache.</summary>
    public sealed class BuildOrderLoadResult
    {
        public bool Success { get; set; }
        public BuildOrder BuildOrder { get; set; }
        public string Json { get; set; }
        public string BuildId { get; set; }
        public string Origin { get; set; }
        public System.Collections.Generic.IList<string> Errors { get; set; }
        public System.Collections.Generic.IList<string> Warnings { get; set; }

        public BuildOrderLoadResult()
        {
            Errors = new System.Collections.Generic.List<string>();
            Warnings = new System.Collections.Generic.List<string>();
        }
    }

    /// <summary>
    /// Loads overlay build orders from aoe4guides, pasted JSON, or a local file.
    /// Network fetches go through <see cref="IBuildOrderHttpClient"/> and are cached.
    /// </summary>
    public sealed class BuildOrderLoader
    {
        private readonly IBuildOrderHttpClient _http;
        private readonly IBuildOrderCache _cache;

        public BuildOrderLoader(IBuildOrderHttpClient http, IBuildOrderCache cache)
        {
            _http = http;
            _cache = cache ?? new MemoryBuildOrderCache();
        }

        public BuildOrderLoadResult LoadJson(string json, string origin)
        {
            var parsed = BuildOrderParser.Parse(json);
            return FromParse(parsed, json, null, origin ?? "json");
        }

        public BuildOrderLoadResult LoadFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return Fail("File path is empty.");
            try
            {
                if (!File.Exists(path)) return Fail("File not found: " + path);
                var json = File.ReadAllText(path);
                return LoadJson(json, "file");
            }
            catch (Exception ex)
            {
                return Fail("Could not read file: " + ex.Message);
            }
        }

        public async Task<BuildOrderLoadResult> LoadAsync(string idOrUrlOrJson)
        {
            if (string.IsNullOrWhiteSpace(idOrUrlOrJson))
                return Fail("Enter a build ID, aoe4guides URL, or paste JSON.");

            var text = idOrUrlOrJson.Trim();
            if (BuildOrderIds.LooksLikeJson(text))
                return LoadJson(text, "paste");

            if (File.Exists(text))
                return LoadFile(text);

            string buildId;
            if (!BuildOrderIds.TryExtractId(text, out buildId))
                return Fail("Could not read a build ID from \"" + text + "\".");

            string cached;
            if (_cache.TryGet(buildId, out cached))
            {
                var fromCache = LoadJson(cached, "cache");
                fromCache.BuildId = buildId;
                if (fromCache.Success) return fromCache;
            }

            if (_http == null)
                return Fail("No HTTP client is configured, and the build is not in the local cache.");

            string json;
            try
            {
                json = await _http.GetStringAsync(BuildOrderIds.OverlayApiUrl(buildId)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (_cache.TryGet(buildId, out cached))
                {
                    var stale = LoadJson(cached, "cache");
                    stale.BuildId = buildId;
                    stale.Warnings.Add("Network fetch failed (" + ex.Message + "); using the cached copy.");
                    if (stale.Success) return stale;
                }
                return Fail("Could not download build " + buildId + ": " + ex.Message);
            }

            var loaded = LoadJson(json, "network");
            loaded.BuildId = buildId;
            if (loaded.Success) _cache.Set(buildId, json);
            return loaded;
        }

        private static BuildOrderLoadResult FromParse(
            BuildOrderParseResult parsed, string json, string buildId, string origin)
        {
            var result = new BuildOrderLoadResult();
            result.Success = parsed.Success;
            result.BuildOrder = parsed.BuildOrder;
            result.Json = json;
            result.BuildId = buildId;
            result.Origin = origin;
            Copy(parsed.Errors, result.Errors);
            Copy(parsed.Warnings, result.Warnings);
            return result;
        }

        private static BuildOrderLoadResult Fail(string error)
        {
            var result = new BuildOrderLoadResult();
            result.Success = false;
            result.Errors.Add(error);
            return result;
        }

        private static void Copy(System.Collections.Generic.IList<string> from, System.Collections.Generic.IList<string> to)
        {
            if (from == null) return;
            for (var i = 0; i < from.Count; i++) to.Add(from[i]);
        }
    }
}
