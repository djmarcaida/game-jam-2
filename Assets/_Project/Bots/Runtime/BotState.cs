namespace KnownIssues.Bots
{
    /// <summary>What a bot is doing right now.</summary>
    public enum BotState
    {
        /// <summary>Following its route, or parked at the end of a park route.</summary>
        Patrol,

        /// <summary>Running at the player.</summary>
        Chase,

        /// <summary>Walking back to its route after losing the player.</summary>
        Return
    }
}
