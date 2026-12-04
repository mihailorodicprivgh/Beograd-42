namespace Beograd42.Core
{
    /// <summary>
    /// Globalno stanje pauze. Sistemi koji koriste nerealno vreme (skill check-ovi, usporenje, publika)
    /// ga proveravaju sami, jer Time.timeScale = 0 na njih ne utice.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; set; }
    }
}
