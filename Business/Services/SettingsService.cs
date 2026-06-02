using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Models;
using System.Threading.Tasks;

namespace SchoolBellSystem.Business.Services
{
    public class SettingsService
    {
        private readonly SettingRepository _settingRepo;

        public SettingsService(SettingRepository settingRepo) => _settingRepo = settingRepo;

        public async Task<string> GetSchoolNameAsync()
        {
            return await _settingRepo.GetValueAsync(SettingKeys.SchoolName, "Okul Zil Sistemi");
        }

        public async Task<string> GetValueAsync(string key, string defaultValue = "")
        {
            return await _settingRepo.GetValueAsync(key, defaultValue);
        }

        public async Task<bool> SetValueAsync(string key, string value)
        {
            return await _settingRepo.SetValueAsync(key, value);
        }
    }
}
