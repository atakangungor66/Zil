using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Helpers;
using System.Windows;
using System.Windows.Input;

namespace SchoolBellSystem.Presentation.ViewModels
{
    /// <summary>
    /// Ana pencere ViewModel - Navigasyon ve genel uygulama durumu
    /// </summary>
    public class MainViewModel : ViewModelBase
    {
        private readonly SettingsService _settings;
        private readonly BellSchedulerService _scheduler;
        private readonly AuthService _auth;
        private readonly LogService _log;

        private ViewModelBase? _currentViewModel;
        private string _statusMessage = "Yükleniyor...";
        private string _schoolName = "Okul Zil Sistemi";
        private string _systemStatus = "●";
        private string _systemStatusColor = "#FF9800";
        private bool _isMenuExpanded = true;
        private int _selectedMenuIndex = 0;

        // Tüm alt ViewModel'ler burada tutulur
        public DashboardViewModel DashboardVM { get; }
        public ScheduleViewModel ScheduleVM { get; }
        public ManualControlViewModel ManualControlVM { get; }
        public AudioViewModel AudioVM { get; }
        public SettingsViewModel SettingsVM { get; }
        public LogViewModel LogVM { get; }
        public HolidayViewModel HolidayVM { get; }

        public ViewModelBase? CurrentViewModel
        {
            get => _currentViewModel;
            set => SetProperty(ref _currentViewModel, value);
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public string SchoolName
        {
            get => _schoolName;
            set => SetProperty(ref _schoolName, value);
        }

        public string SystemStatus
        {
            get => _systemStatus;
            set => SetProperty(ref _systemStatus, value);
        }

        public string SystemStatusColor
        {
            get => _systemStatusColor;
            set => SetProperty(ref _systemStatusColor, value);
        }

        public bool IsMenuExpanded
        {
            get => _isMenuExpanded;
            set => SetProperty(ref _isMenuExpanded, value);
        }

        public int SelectedMenuIndex
        {
            get => _selectedMenuIndex;
            set => SetProperty(ref _selectedMenuIndex, value);
        }

        // Navigasyon komutları
        public ICommand NavigateDashboardCommand { get; }
        public ICommand NavigateScheduleCommand { get; }
        public ICommand NavigateManualCommand { get; }
        public ICommand NavigateAudioCommand { get; }
        public ICommand NavigateSettingsCommand { get; }
        public ICommand NavigateLogCommand { get; }
        public ICommand NavigateHolidayCommand { get; }
        public ICommand ToggleMenuCommand { get; }
        public ICommand StartSystemCommand { get; }
        public ICommand StopSystemCommand { get; }

        public MainViewModel(
            SettingsService settings,
            BellSchedulerService scheduler,
            AuthService auth,
            LogService log,
            DashboardViewModel dashboardVM,
            ScheduleViewModel scheduleVM,
            ManualControlViewModel manualControlVM,
            AudioViewModel audioVM,
            SettingsViewModel settingsVM,
            LogViewModel logVM,
            HolidayViewModel holidayVM)
        {
            _settings  = settings;
            _scheduler = scheduler;
            _auth      = auth;
            _log       = log;

            DashboardVM    = dashboardVM;
            ScheduleVM     = scheduleVM;
            ManualControlVM = manualControlVM;
            AudioVM        = audioVM;
            SettingsVM     = settingsVM;
            LogVM          = logVM;
            HolidayVM      = holidayVM;

            // Navigasyon komutları
            NavigateDashboardCommand = new RelayCommand(() => NavigateTo(DashboardVM, 0));
            NavigateScheduleCommand  = new RelayCommand(() => NavigateTo(ScheduleVM, 1));
            NavigateManualCommand    = new RelayCommand(() => NavigateTo(ManualControlVM, 2));
            NavigateAudioCommand     = new RelayCommand(() => NavigateTo(AudioVM, 3));
            NavigateHolidayCommand   = new RelayCommand(() => NavigateTo(HolidayVM, 4));
            NavigateSettingsCommand  = new AsyncRelayCommand(NavigateToSettingsAsync);
            NavigateLogCommand       = new RelayCommand(() => NavigateTo(LogVM, 6));
            ToggleMenuCommand        = new RelayCommand(() => IsMenuExpanded = !IsMenuExpanded);
            StartSystemCommand       = new AsyncRelayCommand(StartSystemAsync);
            StopSystemCommand        = new AsyncRelayCommand(StopSystemAsync);

            // Zamanlayıcı durum değişikliklerini dinle
            _scheduler.StatusChanged += (s, msg) =>
            {
                StatusMessage    = msg;
                SystemStatus     = _scheduler.IsRunning ? "●" : "○";
                SystemStatusColor = _scheduler.IsRunning ? "#4CAF50" : "#F44336";
            };

            // Dashboard'a git (varsayılan)
            CurrentViewModel = DashboardVM;
        }

        public async Task InitializeAsync()
        {
            SchoolName = await _settings.GetSchoolNameAsync();
            await _scheduler.StartAsync();
            await DashboardVM.LoadAsync();
        }

        private void NavigateTo(ViewModelBase vm, int menuIndex)
        {
            CurrentViewModel  = vm;
            SelectedMenuIndex = menuIndex;

            // Her gezinmede ilgili ViewModel'i yenile
            if (vm is DashboardViewModel dashboard)
                _ = dashboard.LoadAsync();
            else if (vm is ScheduleViewModel schedule)
                _ = schedule.LoadAsync();
            else if (vm is AudioViewModel audio)
                _ = audio.LoadAsync();
            else if (vm is HolidayViewModel holiday)
                _ = holiday.LoadAsync();
            else if (vm is LogViewModel logVm)
                _ = logVm.LoadAsync();
        }

        private async Task NavigateToSettingsAsync()
        {
            var dialog = new SchoolBellSystem.Presentation.Views.PasswordDialog();
            if (dialog.ShowDialog() == true)
            {
                var password = dialog.Password;
                bool isAuth = await _auth.LoginAsync("admin", password);
                if (isAuth)
                {
                    NavigateTo(SettingsVM, 5);
                }
                else
                {
                    System.Windows.MessageBox.Show("Hatalı şifre!", "Hata", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            }
        }

        private async Task StartSystemAsync()
        {
            await _scheduler.StartAsync();
        }

        private async Task StopSystemAsync()
        {
            await _scheduler.StopAsync();
        }
    }
}
