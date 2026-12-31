using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>
    /// Turns RTS Overlay icon tokens and note text into spoken/display words.
    /// Tokens look like <c>@resource/sheep.webp@</c>; .webp/.png/.jpg are interchangeable.
    /// </summary>
    public sealed class IconSpeech
    {
        private static readonly Regex IconToken = new Regex(
            @"@([^@]+)@",
            RegexOptions.CultureInvariant);

        private static readonly Regex HtmlTag = new Regex(
            @"</?[A-Za-z][^>]*>",
            RegexOptions.CultureInvariant);

        private readonly Dictionary<string, string> _table;

        public IconSpeech()
            : this(null)
        {
        }

        public IconSpeech(IDictionary<string, string> overrides)
        {
            _table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in DefaultTable())
                _table[pair.Key] = pair.Value;
            if (overrides == null) return;
            foreach (var pair in overrides)
            {
                if (string.IsNullOrEmpty(pair.Key)) continue;
                _table[pair.Key] = pair.Value ?? string.Empty;
            }
        }

        public static IDictionary<string, string> DefaultTable()
        {
            var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            table["resource_food"] = "food";
            table["resource_wood"] = "wood";
            table["resource_gold"] = "gold";
            table["resource_stone"] = "stone";
            table["gaiatreeprototypetree"] = "tree";
            table["berrybush"] = "berries";
            table["sheep"] = "sheep";
            table["age_1"] = "Dark Age";
            table["age_2"] = "Feudal Age";
            table["age_3"] = "Castle Age";
            table["age_4"] = "Imperial Age";
            table["age_unknown"] = "unknown age";
            table["repair"] = "builders";
            table["villager"] = "villager";
            table["house"] = "house";
            table["rally"] = "rally";
            return table;
        }

        public string IconToWords(string tokenPath)
        {
            if (string.IsNullOrWhiteSpace(tokenPath)) return string.Empty;
            var path = tokenPath.Trim().Replace('\\', '/');
            var slash = path.LastIndexOf('/');
            var file = slash >= 0 ? path.Substring(slash + 1) : path;
            file = StripExtension(file);
            file = StripTrailingNumber(file);
            if (string.IsNullOrEmpty(file)) return string.Empty;

            string mapped;
            if (_table.TryGetValue(file, out mapped)) return mapped;

            // Also try the raw file name before stripping a trailing -N (age_2).
            var withNumber = StripExtension(slash >= 0 ? path.Substring(slash + 1) : path);
            if (_table.TryGetValue(withNumber, out mapped)) return mapped;

            return Humanize(file);
        }

        public string NotesToDisplay(IList<string> notes)
        {
            return JoinNotes(notes, false);
        }

        public string NotesToSpeech(IList<string> notes)
        {
            return JoinNotes(notes, true);
        }

        public string ConvertNote(string note, bool forSpeech)
        {
            if (string.IsNullOrEmpty(note)) return string.Empty;
            var text = HtmlTag.Replace(note, string.Empty);
            text = IconToken.Replace(text, match =>
            {
                var words = IconToWords(match.Groups[1].Value);
                return string.IsNullOrEmpty(words) ? string.Empty : words;
            });
            text = text.Replace("-&gt;", " then ");
            text = text.Replace("->", " then ");
            text = text.Replace("+", " and ");
            text = CollapseSpace(text);
            if (forSpeech) text = text.Trim();
            return text.Trim();
        }

        public string ResourceFallback(BuildOrderStep step)
        {
            if (step == null || step.Resources == null) return string.Empty;
            var parts = new List<string>();
            AddCount(parts, step.Resources.Food, "food");
            AddCount(parts, step.Resources.Wood, "wood");
            AddCount(parts, step.Resources.Gold, "gold");
            AddCount(parts, step.Resources.Stone, "stone");
            AddCount(parts, step.Resources.Builder, "builders");
            if (step.VillagerCount >= 0) parts.Add(step.VillagerCount + " villagers");
            return string.Join(", ", parts.ToArray());
        }

        private string JoinNotes(IList<string> notes, bool forSpeech)
        {
            if (notes == null || notes.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            for (var i = 0; i < notes.Count; i++)
            {
                var converted = ConvertNote(notes[i], forSpeech);
                if (string.IsNullOrEmpty(converted)) continue;
                if (sb.Length > 0) sb.Append(forSpeech ? ". " : "\n");
                sb.Append(converted);
            }
            return sb.ToString();
        }

        private static void AddCount(List<string> parts, int count, string label)
        {
            if (count >= 0) parts.Add(count + " " + label);
        }

        private static string StripExtension(string file)
        {
            if (string.IsNullOrEmpty(file)) return file;
            var lower = file.ToLowerInvariant();
            if (lower.EndsWith(".webp") || lower.EndsWith(".png") || lower.EndsWith(".jpg") || lower.EndsWith(".jpeg"))
            {
                var dot = file.LastIndexOf('.');
                if (dot > 0) return file.Substring(0, dot);
            }
            return file;
        }

        private static string StripTrailingNumber(string file)
        {
            if (string.IsNullOrEmpty(file)) return file;
            var dash = file.LastIndexOf('-');
            if (dash <= 0 || dash == file.Length - 1) return file;
            for (var i = dash + 1; i < file.Length; i++)
            {
                if (file[i] < '0' || file[i] > '9') return file;
            }
            return file.Substring(0, dash);
        }

        private static string Humanize(string file)
        {
            var chars = file.Replace('_', ' ').Replace('-', ' ').Trim();
            return CollapseSpace(chars);
        }

        private static string CollapseSpace(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            var space = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (space)
                {
                    sb.Append(' ');
                    space = false;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
