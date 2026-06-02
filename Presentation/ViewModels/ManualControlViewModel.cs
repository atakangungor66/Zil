using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using SchoolBellSystem.Models;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SchoolBellSystem.Presentation.ViewModels
{
    public class ManualControlViewModel : ViewModelBase
    {
        private readonly BellSchedulerService _scheduler;
        private readonly SoundFileRepository _soundRepo;
        private string _statusText = "Hazır";
        private bool _isRinging;

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public bool IsRinging
        {
            get => _isRinging;
            set => SetProperty(ref _isRinging, value);
        }

        private ObservableCollection<SoundFile> _soundFiles = new();
        public ObservableCollection<SoundFile> SoundFiles
        {
            get => _soundFiles;
            set => SetProperty(ref _soundFiles, value);
        }

        private SoundFile? _selectedSound;
        public SoundFile? SelectedSound
        {
            get => _selectedSound;
            set => SetProperty(ref _selectedSound, value);
        }

        public ICommand RingNowCommand { get; }
        public ICommand StopCommand { get; }

        public ManualControlViewModel(BellSchedulerService scheduler, SoundFileRepository soundRepo)
        {
            _scheduler = scheduler;
            _soundRepo = soundRepo;
            RingNowCommand = new AsyncRelayCommand(RingNowAsync);
            StopCommand = new RelayCommand(StopRinging);
        }

        public override async Task LoadAsync()
        {
            var sounds = await _soundRepo.GetAllAsync();
            SoundFiles = new ObservableCollection<SoundFile>(sounds);
        }

        private async Task RingNowAsync()
        {
            IsRinging = true;
            StatusText = "Zil çalıyor...";
            await _scheduler.RingManualAsync(SelectedSound?.FilePath);
            StatusText = "Zil çaldı";
            IsRinging = false;
        }

        private void StopRinging()
        {
            StatusText = "Durduruldu";
            IsRinging = false;
        }
    }
}
