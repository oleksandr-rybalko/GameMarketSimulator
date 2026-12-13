namespace GameMarketSim.Core
{
    /// <summary>
    /// High-level phases of a game session. Drives which 2D room and which UI is shown.
    /// </summary>
    public enum GamePhase
    {
        Office = 0,
        DayReport = 1,
        Evening = 2,
        GameOver = 3,
        Victory = 4,
        MainMenu = 5
    }
}
