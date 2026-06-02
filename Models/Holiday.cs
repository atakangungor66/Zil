namespace SchoolBellSystem.Models
{
    public class Holiday
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public int HolidayType { get; set; }
        public bool BellsDisabled { get; set; } = true;
        public int? SpecialSoundId { get; set; }
        public bool IsRecurringYearly { get; set; } = false;
        public string? Notes { get; set; }
    }
}
