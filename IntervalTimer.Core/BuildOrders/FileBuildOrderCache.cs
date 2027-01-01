using System;
using System.IO;
using System.Text;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Caches overlay JSON files under a directory (the widget uses LocalFolder\BuildCache).</summary>
    public sealed class FileBuildOrderCache : IBuildOrderCache
    {
        private readonly string _directory;

        public FileBuildOrderCache(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("directory is required", "directory");
            _directory = directory;
        }

        public bool TryGet(string buildId, out string json)
        {
            json = null;
            var path = PathFor(buildId);
            if (path == null) return false;
            try
            {
                if (!File.Exists(path)) return false;
                json = File.ReadAllText(path, Encoding.UTF8);
                return !string.IsNullOrWhiteSpace(json);
            }
            catch
            {
                return false;
            }
        }

        public void Set(string buildId, string json)
        {
            var path = PathFor(buildId);
            if (path == null || json == null) return;
            try
            {
                Directory.CreateDirectory(_directory);
                var temp = path + ".tmp";
                File.WriteAllText(temp, json, Encoding.UTF8);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch
            {
                // Cache writes are best-effort.
            }
        }

        private string PathFor(string buildId)
        {
            if (string.IsNullOrWhiteSpace(buildId)) return null;
            var safe = buildId.Trim();
            for (var i = 0; i < safe.Length; i++)
            {
                var c = safe[i];
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                    || c == '-' || c == '_';
                if (!ok) return null;
            }
            return Path.Combine(_directory, safe + ".json");
        }
    }
}
