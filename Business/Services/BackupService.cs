using Newtonsoft.Json;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace SchoolBellSystem.Business.Services
{
    public class BackupData
    {
        public List<BellSchedule> Schedules { get; set; } = new();
        public List<BellEvent> Events { get; set; } = new();
        public List<Holiday> Holidays { get; set; } = new();
        public List<Setting> Settings { get; set; } = new();
    }

    public class BackupService
    {
        private readonly BellScheduleRepository _scheduleRepo;
        private readonly BellEventRepository _eventRepo;
        private readonly HolidayRepository _holidayRepo;
        private readonly SettingRepository _settingRepo;

        public BackupService(
            BellScheduleRepository scheduleRepo,
            BellEventRepository eventRepo,
            HolidayRepository holidayRepo,
            SettingRepository settingRepo)
        {
            _scheduleRepo = scheduleRepo;
            _eventRepo = eventRepo;
            _holidayRepo = holidayRepo;
            _settingRepo = settingRepo;
        }

        public async Task ExportToJsonAsync(string filePath)
        {
            var data = new BackupData
            {
                Schedules = (List<BellSchedule>)await _scheduleRepo.GetAllAsync(),
                Events = (List<BellEvent>)await _eventRepo.GetAllAsync(),
                Holidays = (List<Holiday>)await _holidayRepo.GetAllAsync(),
                Settings = (List<Setting>)await _settingRepo.GetAllAsync()
            };

            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            await File.WriteAllTextAsync(filePath, json);
        }

        public async Task ImportFromJsonAsync(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Yedek dosyası bulunamadı.");

            string json = await File.ReadAllTextAsync(filePath);
            var data = JsonConvert.DeserializeObject<BackupData>(json);

            if (data == null)
                throw new InvalidOperationException("Yedek verisi geçersiz.");

            // Clear current data and insert new data
            // To ensure database integrity, ideally this should be in a transaction.
            // For simplicity, we just delete all and insert.
            
            // Delete all
            var schedules = await _scheduleRepo.GetAllAsync();
            foreach (var s in schedules) await _scheduleRepo.DeleteAsync(s.Id);
            
            var holidays = await _holidayRepo.GetAllAsync();
            foreach (var h in holidays) await _holidayRepo.DeleteAsync(h.Id);

            // Re-insert
            foreach (var schedule in data.Schedules)
            {
                int oldId = schedule.Id;
                schedule.Id = 0; // Reset ID for SQLite AUTOINCREMENT
                await _scheduleRepo.InsertAsync(schedule);
                // In a real app we'd need to map the old schedule IDs to new ones for events, 
                // but if we insert them with original IDs (turning on IDENTITY_INSERT if possible) or just map them:
                // For SQLite we can just map old ID to new ID.
                var allSchedules = await _scheduleRepo.GetAllAsync();
                var newSchedule = System.Linq.Enumerable.Last(allSchedules);
                
                foreach (var evt in data.Events)
                {
                    if (evt.ScheduleId == oldId)
                    {
                        evt.Id = 0;
                        evt.ScheduleId = newSchedule.Id;
                        await _eventRepo.InsertAsync(evt);
                    }
                }
            }

            foreach (var holiday in data.Holidays)
            {
                holiday.Id = 0;
                await _holidayRepo.InsertAsync(holiday);
            }

            foreach (var setting in data.Settings)
            {
                await _settingRepo.SetValueAsync(setting.Key, setting.Value);
            }
        }
    }
}
