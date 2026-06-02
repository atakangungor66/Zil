using System;

namespace SchoolBellSystem.Models
{
    public class SoundFile
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string FileType { get; set; } = "mp3";
        public long FileSizeBytes { get; set; }
        public int DurationSeconds { get; set; }
        public bool IsDefault { get; set; }
        public int Category { get; set; }
        public DateTime AddedAt { get; set; } = DateTime.Now;
    }
}
