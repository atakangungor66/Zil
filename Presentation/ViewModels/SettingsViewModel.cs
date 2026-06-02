using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace SchoolBellSystem.Presentation.ViewModels
{
    public class SettingsViewModel : ViewModelBase
    {
        private readonly SettingsService _settings;
        private readonly BackupService _backupService;
        private readonly SoundFileRepository _soundRepo;
        private string _schoolName = "";
        private bool _startWithWindows;
        private bool _minimizeToTray;
        private bool _showNotifications;
        private int _masterVolume = 80;

        public string SchoolName
        {
            get => _schoolName;
            set => SetProperty(ref _schoolName, value);
        }

        public bool StartWithWindows
        {
            get => _startWithWindows;
            set => SetProperty(ref _startWithWindows, value);
        }

        public bool MinimizeToTray
        {
            get => _minimizeToTray;
            set => SetProperty(ref _minimizeToTray, value);
        }

        public bool ShowNotifications
        {
            get => _showNotifications;
            set => SetProperty(ref _showNotifications, value);
        }

        public int MasterVolume
        {
            get => _masterVolume;
            set => SetProperty(ref _masterVolume, value);
        }

        private System.Collections.ObjectModel.ObservableCollection<Models.SoundFile> _soundFiles = new();
        public System.Collections.ObjectModel.ObservableCollection<Models.SoundFile> SoundFiles
        {
            get => _soundFiles;
            set => SetProperty(ref _soundFiles, value);
        }

        private Models.SoundFile? _defaultSound;
        public Models.SoundFile? DefaultSound
        {
            get => _defaultSound;
            set => SetProperty(ref _defaultSound, value);
        }

        private Models.SoundFile? _startSound;
        public Models.SoundFile? StartSound
        {
            get => _startSound;
            set => SetProperty(ref _startSound, value);
        }

        private Models.SoundFile? _endSound;
        public Models.SoundFile? EndSound
        {
            get => _endSound;
            set => SetProperty(ref _endSound, value);
        }

        public ICommand SaveCommand { get; }
        public ICommand BackupCommand { get; }
        public ICommand RestoreCommand { get; }

        public SettingsViewModel(SettingsService settings, BackupService backupService, SoundFileRepository soundRepo)
        {
            _settings = settings;
            _backupService = backupService;
            _soundRepo = soundRepo;
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            BackupCommand = new AsyncRelayCommand(BackupAsync);
            RestoreCommand = new AsyncRelayCommand(RestoreAsync);
        }

        public override async Task LoadAsync()
        {
            SchoolName = await _settings.GetValueAsync(Models.SettingKeys.SchoolName, "Okul Zil Sistemi");
            StartWithWindows = (await _settings.GetValueAsync(Models.SettingKeys.StartWithWindows, "false")) == "true";
            MinimizeToTray = (await _settings.GetValueAsync(Models.SettingKeys.MinimizeToTray, "true")) == "true";
            ShowNotifications = (await _settings.GetValueAsync(Models.SettingKeys.ShowNotifications, "true")) == "true";
            if (int.TryParse(await _settings.GetValueAsync(Models.SettingKeys.MasterVolume, "80"), out int vol))
                MasterVolume = vol;

            var sounds = await _soundRepo.GetAllAsync();
            SoundFiles = new System.Collections.ObjectModel.ObservableCollection<Models.SoundFile>(sounds);

            if (int.TryParse(await _settings.GetValueAsync(Models.SettingKeys.DefaultSoundId, "0"), out int defId) && defId > 0)
                DefaultSound = System.Linq.Enumerable.FirstOrDefault(sounds, s => s.Id == defId);
                
            if (int.TryParse(await _settings.GetValueAsync(Models.SettingKeys.StartSoundId, "0"), out int startId) && startId > 0)
                StartSound = System.Linq.Enumerable.FirstOrDefault(sounds, s => s.Id == startId);
                
            if (int.TryParse(await _settings.GetValueAsync(Models.SettingKeys.EndSoundId, "0"), out int endId) && endId > 0)
                EndSound = System.Linq.Enumerable.FirstOrDefault(sounds, s => s.Id == endId);
        }

        private async Task SaveAsync()
        {
            await _settings.SetValueAsync(Models.SettingKeys.SchoolName, SchoolName);
            await _settings.SetValueAsync(Models.SettingKeys.StartWithWindows, StartWithWindows.ToString().ToLower());
            await _settings.SetValueAsync(Models.SettingKeys.MinimizeToTray, MinimizeToTray.ToString().ToLower());
            await _settings.SetValueAsync(Models.SettingKeys.ShowNotifications, ShowNotifications.ToString().ToLower());
            await _settings.SetValueAsync(Models.SettingKeys.MasterVolume, MasterVolume.ToString());

            if (DefaultSound != null) await _settings.SetValueAsync(Models.SettingKeys.DefaultSoundId, DefaultSound.Id.ToString());
            if (StartSound != null) await _settings.SetValueAsync(Models.SettingKeys.StartSoundId, StartSound.Id.ToString());
            if (EndSound != null) await _settings.SetValueAsync(Models.SettingKeys.EndSoundId, EndSound.Id.ToString());

            if (StartWithWindows)
                SchoolBellSystem.Helpers.StartupHelper.EnableStartup();
            else
                SchoolBellSystem.Helpers.StartupHelper.DisableStartup();
                
            MessageBox.Show("Ayarlar kaydedildi.", "Bilgi", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task BackupAsync()
        {
            var dialog = new SaveFileDialog
            {
                Title = "Yedekleme Dosyasını Kaydet",
                Filter = "JSON Dosyaları|*.json",
                FileName = $"ZilYedek_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    await _backupService.ExportToJsonAsync(dialog.FileName);
                    MessageBox.Show("Yedekleme başarıyla tamamlandı.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Yedekleme hatası: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task RestoreAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Yedekleme Dosyasını Seç",
                Filter = "JSON Dosyaları|*.json"
            };

            if (dialog.ShowDialog() == true)
            {
                var result = MessageBox.Show("Geri yükleme işlemi mevcut tüm verileri silip yedek dosyasındakileri yükleyecektir. Devam etmek istiyor musunuz?", 
                                             "Onay", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _backupService.ImportFromJsonAsync(dialog.FileName);
                        MessageBox.Show("Geri yükleme başarıyla tamamlandı. Sistemin yenilenmesi için uygulamayı yeniden başlatmanız önerilir.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Geri yükleme hatası: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }
    }
}
