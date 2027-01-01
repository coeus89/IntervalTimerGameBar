using System;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Extracts an aoe4guides build ID from a raw ID or a full site/API URL.</summary>
    public static class BuildOrderIds
    {
        public const string OverlayApiPrefix = "https://aoe4guides.com/api/builds/";

        public static bool TryExtractId(string idOrUrl, out string buildId)
        {
            buildId = null;
            if (string.IsNullOrWhiteSpace(idOrUrl)) return false;

            var text = idOrUrl.Trim();
            if (LooksLikeJson(text)) return false;

            Uri uri;
            if (Uri.TryCreate(text, UriKind.Absolute, out uri))
            {
                if (!IsAoe4GuidesHost(uri.Host)) return false;
                var path = uri.AbsolutePath ?? string.Empty;
                var id = LastSegment(path);
                if (string.IsNullOrEmpty(id)) return false;
                if (string.Equals(id, "builds", StringComparison.OrdinalIgnoreCase)) return false;
                buildId = id;
                return IsPlausibleId(buildId);
            }

            // Raw ID, possibly with a query string accidentally pasted.
            var q = text.IndexOf('?');
            if (q >= 0) text = text.Substring(0, q);
            text = text.Trim().Trim('/');
            if (text.IndexOf('/') >= 0) text = LastSegment(text);
            if (!IsPlausibleId(text)) return false;
            buildId = text;
            return true;
        }

        public static string OverlayApiUrl(string buildId)
        {
            return OverlayApiPrefix + Uri.EscapeDataString(buildId) + "?overlay=true";
        }

        public static bool LooksLikeJson(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var trimmed = text.TrimStart();
            return trimmed.Length > 0 && trimmed[0] == '{';
        }

        private static bool IsAoe4GuidesHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            return string.Equals(host, "aoe4guides.com", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "www.aoe4guides.com", StringComparison.OrdinalIgnoreCase);
        }

        private static string LastSegment(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            var trimmed = path.Trim('/');
            var slash = trimmed.LastIndexOf('/');
            return slash >= 0 ? trimmed.Substring(slash + 1) : trimmed;
        }

        private static bool IsPlausibleId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 4 || id.Length > 64) return false;
            for (var i = 0; i < id.Length; i++)
            {
                var c = id[i];
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '-' || c == '_';
                if (!ok) return false;
            }
            return true;
        }
    }
}
