namespace BallSort
{
    public enum GameSessionState
    {
        /// <summary>The player may make moves.</summary>
        Playing,

        /// <summary>Every bottle is empty or completed. Terminal.</summary>
        Won,

        /// <summary>Not solved and no legal transfer exists between any two bottles. Terminal until restart (or a future continue).</summary>
        NoAvailableMoves
    }
}
