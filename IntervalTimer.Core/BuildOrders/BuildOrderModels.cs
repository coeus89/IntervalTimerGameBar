using System.Collections.Generic;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>One RTS Overlay / aoe4guides build order in overlay JSON form.</summary>
    public sealed class BuildOrder
    {
        public string Name { get; set; }
        public IList<string> Civilizations { get; set; }
        public string Author { get; set; }
        public string Source { get; set; }
        public IList<BuildOrderStep> Steps { get; set; }

        public BuildOrder()
        {
            Name = string.Empty;
            Civilizations = new List<string>();
            Author = string.Empty;
            Source = string.Empty;
            Steps = new List<BuildOrderStep>();
        }

        public string CivilizationLabel
        {
            get
            {
                if (Civilizations == null || Civilizations.Count == 0) return string.Empty;
                if (Civilizations.Count == 1) return Civilizations[0] ?? string.Empty;
                return string.Join(", ", Civilizations);
            }
        }
    }

    /// <summary>One step. Negative counts mean the overlay should hide that value.</summary>
    public sealed class BuildOrderStep
    {
        public int PopulationCount { get; set; }
        public int VillagerCount { get; set; }
        public int Age { get; set; }
        public BuildOrderResources Resources { get; set; }
        public IList<string> Notes { get; set; }
        public string TimeText { get; set; }
        /// <summary>Parsed <c>m:ss</c> in seconds, or -1 when missing/invalid.</summary>
        public int TimeSeconds { get; set; }

        public BuildOrderStep()
        {
            PopulationCount = -1;
            VillagerCount = -1;
            Age = -1;
            Resources = new BuildOrderResources();
            Notes = new List<string>();
            TimeText = string.Empty;
            TimeSeconds = -1;
        }
    }

    /// <summary>Resource targets for a step. Negative values are hidden.</summary>
    public sealed class BuildOrderResources
    {
        public int Food { get; set; }
        public int Wood { get; set; }
        public int Gold { get; set; }
        public int Stone { get; set; }
        public int Builder { get; set; }

        public BuildOrderResources()
        {
            Food = -1;
            Wood = -1;
            Gold = -1;
            Stone = -1;
            Builder = -1;
        }
    }

    /// <summary>Parser output. <see cref="Success"/> is false when the payload cannot be used.</summary>
    public sealed class BuildOrderParseResult
    {
        public bool Success { get; set; }
        public BuildOrder BuildOrder { get; set; }
        public IList<string> Errors { get; set; }
        public IList<string> Warnings { get; set; }

        public BuildOrderParseResult()
        {
            Errors = new List<string>();
            Warnings = new List<string>();
        }

        public static BuildOrderParseResult Fail(string error)
        {
            var result = new BuildOrderParseResult();
            result.Success = false;
            result.Errors.Add(error ?? "Unknown parse error.");
            return result;
        }
    }
}
