using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using SchoolBellSystem.Models;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace SchoolBellSystem.Presentation.ViewModels
{
    /// <summary>
    /// Gösterge paneli ViewModel.
    /// Canlı saat, geri sayım, bugünkü program ve sistem durumunu gösterir.
    /// </summary>
    public class DashboardViewModel : ViewModelBase
    {
        private readonly BellSchedulerService _scheduler;
        private readonly BellEventRepository _eventRepo;
        private readonly SettingsService _settings;
        private readonly TimeService _timeService;
        private readonly DispatcherTimer _clockTimer;

        // ─── Canlı Saat ───
        private string _currentTime = "--:--:--";
        private string _currentDate = "";

        // ─── Durum Kartları ───
        private int _todayBellCount;
        private int _firedBellCount;
        private string _nextBellName = "—";
        private string _nextBellTime = "—";
        private string _countdown = "—";
        private string _activeScheduleName = "—";
        private string _systemStatusText = "Başlatılıyor...";
        private bool _isHolidayToday;
        private string _holidayName = "";

        // ─── Bugünkü Program ───
        private ObservableCollection<BellEventRow> _todayEvents = new();

        #region Properties

        public string CurrentTime
        {
            get => _currentTime;
            set => SetProperty(ref _currentTime, value);
        }

        public string CurrentDate
        {
            get => _currentDate;
            set => SetProperty(ref _currentDate, value);
        }

        public int TodayBellCount
        {
            get => _todayBellCount;
            set => SetProperty(ref _todayBellCount, value);
        }

        public int FiredBellCount
        {
            get => _firedBellCount;
            set => SetProperty(ref _firedBellCount, value);
        }

        public string NextBellName
        {
            get => _nextBellName;
            set => SetProperty(ref _nextBellName, value);
        }

        public string NextBellTime
        {
            get => _nextBellTime;
            set => SetProperty(ref _nextBellTime, value);
        }

        public string Countdown
        {
            get => _countdown;
            set => SetProperty(ref _countdown, value);
        }

        public string ActiveScheduleName
        {
            get => _activeScheduleName;
            set => SetProperty(ref _activeScheduleName, value);
        }

        public string SystemStatusText
        {
            get => _systemStatusText;
            set => SetProperty(ref _systemStatusText, value);
        }

        public bool IsHolidayToday
        {
            get => _isHolidayToday;
            set => SetProperty(ref _isHolidayToday, value);
        }

        public string HolidayName
        {
            get => _holidayName;
            set => SetProperty(ref _holidayName, value);
        }

        public ObservableCollection<BellEventRow> TodayEvents
        {
            get => _todayEvents;
            set => SetProperty(ref _todayEvents, value);
        }
 
        public bool IsExamMode
        {
            get => _scheduler.IsExamMode;
            set
            {
                if (_scheduler.IsExamMode != value)
                {
                    _ = ToggleExamModeAsync(value);
                }
            }
        }
 
        public bool IsCeremonyMode
        {
            get => _scheduler.IsCeremonyMode;
            set
            {
                if (_scheduler.IsCeremonyMode != value)
                {
                    _ = ToggleCeremonyModeAsync(value);
                }
            }
        }
 
        public bool IsAnySpecialModeActive => IsExamMode || IsCeremonyMode;
 
        public string SpecialModeWarningText
        {
            get
            {
                if (IsExamMode && IsCeremonyMode) return "Sınav ve Tören modları aktif. Ziller çalmayacaktır.";
                if (IsExamMode) return "Sınav modu aktif. Ziller sessize alındı.";
                if (IsCeremonyMode) return "Tören modu aktif. Ziller çalmayacaktır.";
                return "";
            }
        }

        #endregion

        public DashboardViewModel(
            BellSchedulerService scheduler,
            BellEventRepository eventRepo,
            SettingsService settings,
            TimeService timeService)
        {
            _scheduler = scheduler;
            _eventRepo = eventRepo;
            _settings = settings;
            _timeService = timeService;

            // Her saniye güncellenen saat timer'ı
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) => UpdateClock();
            _clockTimer.Start();

            // Zil çalındığında güncelle
            _scheduler.BellFired += (s, e) =>
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(async () =>
                {
                    FiredBellCount++;
                    await MarkEventAsFiredAsync(e.BellEvent.Id);
                });
            };

            UpdateClock();
        }

        /// <summary>
        /// Dashboard verilerini yükler
        /// </summary>
        public override async Task LoadAsync()
        {
            await Task.CompletedTask;
            // Tarih
            CurrentDate = _timeService.Now.ToString("dd MMMM yyyy dddd", new System.Globalization.CultureInfo("tr-TR"));

            // Aktif program
            var schedule = _scheduler.CurrentSchedule;
            ActiveScheduleName = schedule?.Name ?? "Program Yok";

            // Tatil kontrolü
            var holiday = _scheduler.TodayHoliday;
            IsHolidayToday = holiday != null;
            HolidayName = holiday?.Name ?? "";
 
            OnPropertyChanged(nameof(IsExamMode));
            OnPropertyChanged(nameof(IsCeremonyMode));
            OnPropertyChanged(nameof(IsAnySpecialModeActive));
            OnPropertyChanged(nameof(SpecialModeWarningText));
            HolidayName = holiday?.Name ?? "";

            // Bugünkü olaylar
            var events = _scheduler.TodayEvents;
            TodayBellCount = events.Count;

            var now = _timeService.Now.TimeOfDay;
            var rows = new ObservableCollection<BellEventRow>();
            int firedCount = 0;

            foreach (var evt in events)
            {
                bool isFired = evt.BellTime <= now;
                if (isFired) firedCount++;

                rows.Add(new BellEventRow
                {
                    Time = evt.BellTimeFormatted,
                    Name = evt.Name,
                    Status = isFired ? "✅ Çaldı" : "⏳ Bekliyor",
                    IsFired = isFired
                });
            }

            TodayEvents = rows;
            FiredBellCount = firedCount;

            // Sistem durumu
            SystemStatusText = _scheduler.IsRunning ? "Sistem Aktif" : "Sistem Durduruldu";
        }

        /// <summary>
        /// Her saniye saat ve geri sayımı günceller
        /// </summary>
        private void UpdateClock()
        {
            var now = _timeService.Now;
            CurrentTime = now.ToString("HH:mm:ss");

            // Sonraki zil geri sayımı
            var next = _scheduler.GetNextBellEvent();
            if (next != null)
            {
                NextBellName = next.Name;
                NextBellTime = next.BellTimeFormatted;

                var remaining = next.BellTime - now.TimeOfDay;
                if (remaining.TotalSeconds > 0)
                {
                    Countdown = $"{(int)remaining.TotalHours:D2}:{remaining.Minutes:D2}:{remaining.Seconds:D2}";
                }
                else
                {
                    Countdown = "00:00:00";
                }
            }
            else
            {
                NextBellName = "Bugün zil kalmadı";
                NextBellTime = "—";
                Countdown = "—";
            }
        }

        /// <summary>
        /// Zil çalındığında ilgili satırı işaretler
        /// </summary>
        private async Task MarkEventAsFiredAsync(int eventId)
        {
            // Tablodaki durumu güncelle
            await LoadAsync();
        }
 
        private async Task ToggleExamModeAsync(bool value)
        {
            await _settings.SetValueAsync("exam_mode_enabled", value ? "true" : "false");
            await _scheduler.RefreshTodayDataAsync();
            OnPropertyChanged(nameof(IsExamMode));
            OnPropertyChanged(nameof(IsAnySpecialModeActive));
            OnPropertyChanged(nameof(SpecialModeWarningText));
        }
 
        private async Task ToggleCeremonyModeAsync(bool value)
        {
            await _settings.SetValueAsync("ceremony_mode_enabled", value ? "true" : "false");
            await _scheduler.RefreshTodayDataAsync();
            OnPropertyChanged(nameof(IsCeremonyMode));
            OnPropertyChanged(nameof(IsAnySpecialModeActive));
            OnPropertyChanged(nameof(SpecialModeWarningText));
        }
    }

    /// <summary>
    /// Bugünkü program tablosu satırı
    /// </summary>
    public class BellEventRow
    {
        public string Time { get; set; } = "";
        public string Name { get; set; } = "";
        public string Status { get; set; } = "";
        public bool IsFired { get; set; }
    }
}
