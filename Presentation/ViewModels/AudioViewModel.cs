using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using SchoolBellSystem.Models;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace SchoolBellSystem.Presentation.ViewModels
{
    /// <summary>
    /// Ses kütüphanesi yönetimi — dosya import, silme, önizleme
    /// </summary>
    public class AudioViewModel : ViewModelBase
    {
        private readonly SoundFileRepository _soundRepo;
        private readonly AudioService _audioService;
        private readonly LogService _log;
        private ObservableCollection<SoundFile> _soundFiles = new();
        private SoundFile? _selectedSound;

        public ObservableCollection<SoundFile> SoundFiles
        {
            get => _soundFiles;
            set => SetProperty(ref _soundFiles, value);
        }

        public SoundFile? SelectedSound
        {
            get => _selectedSound;
            set => SetProperty(ref _selectedSound, value);
        }

        public ICommand ImportCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand PlayCommand { get; }
        public ICommand StopCommand { get; }
        public ICommand RefreshCommand { get; }

        public AudioViewModel(SoundFileRepository soundRepo, AudioService audioService, LogService log)
        {
            _soundRepo = soundRepo;
            _audioService = audioService;
            _log = log;

            ImportCommand = new AsyncRelayCommand(ImportAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            PlayCommand = new AsyncRelayCommand(PlayAsync);
            StopCommand = new RelayCommand(() => _audioService.Stop());
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
        }

        public override async Task LoadAsync()
        {
            var list = await _soundRepo.GetAllAsync();
            SoundFiles = new ObservableCollection<SoundFile>(list);
        }

        private async Task ImportAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Ses Dosyası Seç",
                Filter = "Ses Dosyaları|*.mp3;*.wav|MP3|*.mp3|WAV|*.wav",
                Multiselect = true
            };

            if (dialog.ShowDialog() != true) return;

            // Ses dosyalarını uygulama klasörüne kopyala
            var soundDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SchoolBellSystem", "Sounds");
            Directory.CreateDirectory(soundDir);

            foreach (var file in dialog.FileNames)
            {
                try
                {
                    var fileName = Path.GetFileName(file);
                    var destPath = Path.Combine(soundDir, fileName);

                    // Aynı isimde varsa yeniden adlandır
                    int counter = 1;
                    while (File.Exists(destPath))
                    {
                        destPath = Path.Combine(soundDir,
                            $"{Path.GetFileNameWithoutExtension(fileName)}_{counter}{Path.GetExtension(fileName)}");
                        counter++;
                    }

                    File.Copy(file, destPath);

                    var duration = AudioService.GetDurationSeconds(destPath);
                    var fileInfo = new FileInfo(destPath);

                    var soundFile = new SoundFile
                    {
                        Name = Path.GetFileNameWithoutExtension(file),
                        FilePath = destPath,
                        FileType = Path.GetExtension(file).TrimStart('.').ToLower(),
                        FileSizeBytes = fileInfo.Length,
                        DurationSeconds = duration
                    };

                    await _soundRepo.InsertAsync(soundFile);
                    await _log.InfoAsync($"Ses dosyası eklendi: {soundFile.Name}", "Audio");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Dosya eklenemedi: {Path.GetFileName(file)}\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

            await LoadAsync();
        }

        private async Task DeleteAsync()
        {
            if (SelectedSound == null) return;

            var result = MessageBox.Show($"'{SelectedSound.Name}' ses dosyasını silmek istiyor musunuz?",
                "Sil", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            // Fiziksel dosyayı sil
            try { if (File.Exists(SelectedSound.FilePath)) File.Delete(SelectedSound.FilePath); } catch { }

            await _soundRepo.DeleteAsync(SelectedSound.Id);
            await _log.InfoAsync($"Ses dosyası silindi: {SelectedSound.Name}", "Audio");
            SelectedSound = null;
            await LoadAsync();
        }

        private async Task PlayAsync()
        {
            if (SelectedSound == null) return;
            try
            {
                await _audioService.PlayAsync(SelectedSound.FilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ses çalınamadı: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
