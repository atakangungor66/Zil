using System;

namespace SchoolBellSystem.Models
{
    public class BellEvent
    {
        public int Id { get; set; }
        public int ScheduleId { get; set; }
        public string Name { get; set; } = string.Empty;
        public TimeSpan BellTime { get; set; }
        public BellEventType EventType { get; set; } = BellEventType.ClassStart;
        public int? SoundFileId { get; set; }
        public int DurationSeconds { get; set; } = 5;
        public bool IsEnabled { get; set; } = true;
        public int OrderIndex { get; set; } = 0;
        public string? Notes { get; set; }

        /// <summary>
        /// Hangi gün için geçerli: 0=Tümü, 1=Pzt, 2=Sal, 3=Çar, 4=Per, 5=Cum, 6=Cmt, 7=Paz
        /// </summary>
        public int DayOfWeek { get; set; } = 0;

        public string BellTimeFormatted => BellTime.ToString(@"hh\:mm");
        public int DisplayIndex => OrderIndex + 1;
    }
}

