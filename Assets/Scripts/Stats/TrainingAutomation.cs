namespace BerserkIdle.Stats
{
    // Saved values: retain this ordering for compatibility.
    public enum TrainingAutomationMode { Off, Balanced, Attack, Health }

    public static class TrainingAutomation
    {
        public const int UnlockStage = 5;
        public const float Interval = 2f;
        public const int GoldReserve = 100;
        public static bool IsValid(TrainingAutomationMode mode) => mode >= TrainingAutomationMode.Off && mode <= TrainingAutomationMode.Health;
        public static string Name(TrainingAutomationMode mode) => mode == TrainingAutomationMode.Balanced ? "BALANCED"
            : mode == TrainingAutomationMode.Attack ? "ATK" : mode == TrainingAutomationMode.Health ? "HP" : "OFF";
    }
}
