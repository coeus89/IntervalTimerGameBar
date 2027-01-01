using System;

namespace IntervalTimer.Core
{
    /// <summary>One AoE4 World player identity resolved from a Profile ID or name search.</summary>
    public sealed class Aoe4PlayerIdentity
    {
        public Aoe4PlayerIdentity(long profileId, string name)
        {
            ProfileId = profileId;
            Name = name ?? string.Empty;
        }

        public long ProfileId { get; }
        public string Name { get; }
    }

    /// <summary>Subset of <c>GET /players/{id}/games/last</c> used to detect match start/stop.</summary>
    public sealed class Aoe4LastGame
    {
        public Aoe4LastGame(long gameId, bool ongoing, string kind, string leaderboard, string map)
        {
            GameId = gameId;
            Ongoing = ongoing;
            Kind = kind ?? string.Empty;
            Leaderboard = leaderboard ?? string.Empty;
            Map = map ?? string.Empty;
        }

        public long GameId { get; }
        public bool Ongoing { get; }
        public string Kind { get; }
        public string Leaderboard { get; }
        public string Map { get; }

        /// <summary>True when the last game is a custom lobby rather than ranked/quick match.</summary>
        public bool IsCustom
        {
            get
            {
                return string.Equals(Kind, "custom", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Leaderboard, "custom", StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>HTTP / API failure talking to AoE4 World.</summary>
    public sealed class Aoe4ApiException : Exception
    {
        public Aoe4ApiException(string message, int statusCode, bool isTransient)
            : base(message)
        {
            StatusCode = statusCode;
            IsTransient = isTransient;
        }

        public Aoe4ApiException(string message, Exception inner)
            : base(message, inner)
        {
            StatusCode = 0;
            IsTransient = true;
        }

        public int StatusCode { get; }
        public bool IsTransient { get; }
        public bool IsNotFound { get { return StatusCode == 404; } }
    }

    public enum Aoe4WatchState
    {
        Disabled,
        NeedsProfile,
        Watching,
        InGame,
        Error
    }

    /// <summary>Snapshot of the match watcher for UI status text.</summary>
    public sealed class Aoe4WatchStatus
    {
        public Aoe4WatchStatus(
            Aoe4WatchState state,
            string message,
            string playerName,
            long profileId,
            long gameId,
            bool ongoing)
        {
            State = state;
            Message = message ?? string.Empty;
            PlayerName = playerName ?? string.Empty;
            ProfileId = profileId;
            GameId = gameId;
            Ongoing = ongoing;
        }

        public Aoe4WatchState State { get; }
        public string Message { get; }
        public string PlayerName { get; }
        public long ProfileId { get; }
        public long GameId { get; }
        public bool Ongoing { get; }
    }

    public sealed class Aoe4MatchEventArgs : EventArgs
    {
        public Aoe4MatchEventArgs(Aoe4LastGame game)
        {
            Game = game;
        }

        public Aoe4LastGame Game { get; }
    }
}
