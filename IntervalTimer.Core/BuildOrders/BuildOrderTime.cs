namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Parses RTS Overlay <c>m:ss</c> timestamps. Digits only; -1 if invalid.</summary>
    public static class BuildOrderTime
    {
        public static int ParseToSeconds(string timeText)
        {
            if (timeText == null) return -1;
            var split = timeText.Split(':');
            if (split.Length != 2) return -1;
            int minutes;
            int seconds;
            if (!TryParseDigits(split[0], out minutes)) return -1;
            if (!TryParseDigits(split[1], out seconds)) return -1;
            return 60 * minutes + seconds;
        }

        public static string FormatElapsed(int totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            var minutes = totalSeconds / 60;
            var seconds = totalSeconds % 60;
            return minutes.ToString() + ":" + seconds.ToString("00");
        }

        private static bool TryParseDigits(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c < '0' || c > '9') return false;
                // Guard overflow on absurd inputs.
                if (value > (int.MaxValue - (c - '0')) / 10) return false;
                value = value * 10 + (c - '0');
            }
            return true;
        }
    }
}
