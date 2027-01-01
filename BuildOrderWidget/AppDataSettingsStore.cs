using System.Collections.Generic;
using System.IO;
using IntervalTimer.Core;
using Windows.Storage;

namespace BuildOrderWidget
{
    /// <summary>
    /// Backs <see cref="IntervalTimer.Core.BuildOrders.BuildOrderSettings"/> with
    /// <c>settings.json</c> in the widget's local app data folder.
    /// </summary>
    internal sealed class AppDataSettingsStore : ISettingsStore
    {
        private readonly string _path;
        private readonly Dictionary<string, object> _values;

        public AppDataSettingsStore()
        {
            _path = Path.Combine(ApplicationData.Current.LocalFolder.Path, "settings.json");
            _values = new Dictionary<string, object>();
            TryLoadFile();
        }

        public bool TryGet(string key, out object value)
        {
            return _values.TryGetValue(key, out value);
        }

        public void Set(string key, object value)
        {
            _values[key] = value;
            Flush();
        }

        private void TryLoadFile()
        {
            try
            {
                if (!File.Exists(_path)) return;
                var parsed = FlatSettingsJson.Deserialize(File.ReadAllText(_path));
                foreach (var pair in parsed)
                    _values[pair.Key] = pair.Value;
            }
            catch (System.Exception ex)
            {
                WidgetErrorLog.Write("settings-load", ex);
            }
        }

        private void Flush()
        {
            try
            {
                var json = FlatSettingsJson.Serialize(_values);
                var temp = _path + ".tmp";
                File.WriteAllText(temp, json);
                if (File.Exists(_path))
                    File.Replace(temp, _path, null);
                else
                    File.Move(temp, _path);
            }
            catch (System.Exception ex)
            {
                WidgetErrorLog.Write("settings-save", ex);
            }
        }
    }
}
