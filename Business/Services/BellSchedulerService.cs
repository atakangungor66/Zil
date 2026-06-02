using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Models;
using System.Collections.Concurrent;
using System.IO;
using System.Timers;

namespace SchoolBellSystem.Business.Services
{
    /// <summary>
    /// ZİL ZAMANLAMA SERVİSİ - Sistemin kalbi
    /// 
    /// Her saniye kontrol yapar ve saat eşleşmesi durumunda zili çalar.
    /// Çift çalma koruması: Aynı zil olayı aynı dakikada ikinci kez çalmaz.
    /// Tatil kontrolü: Resmi tatillerde ve özel günlerde belirtilen kurala göre davranır.
    /// Thread-safe tasarım.
    /// </summary>
    public class BellSchedulerService : IDisposable
    {
        private System.Timers.Timer? _timer;
        private readonly BellScheduleRepository _scheduleRepo;
        private readonly BellEventRepository _eventRepo;
        private readonly HolidayRepository _holidayRepo;
        private readonly SettingRepository _settingRepo;
        private readonly SoundFileRepository _soundRepo;
        private readonly AudioService _audioService;
        private readonly LogService _logService;
        private readonly TimeService _timeService;

        // Çift çalma koruması: bugün çalınan zil olaylarını takip eder
        // Key: "YYYY-MM-DD_BellEventId" formatında
        private readonly ConcurrentDictionary<string, byte> _firedBells = new();

        private bool _isRunning = false;
        private bool _disposed = false;
        private DateTime _lastCheckedDay = DateTime.MinValue;
        private BellSchedule? _currentSchedule;
        private List<BellEvent> _todayEvents = new();
        private Holiday? _todayHoliday;

        private bool _isExamMode = false;
        private bool _isCeremonyMode = false;
 
        // Durum olayları - UI güncellemesi için
        public event EventHandler<BellFiredEventArgs>? BellFired;
        public event EventHandler<string>? StatusChanged;
        public event EventHandler<BellEvent?>? NextBellChanged;
 
        public bool IsRunning => _isRunning;
        public BellSchedule? CurrentSchedule => _currentSchedule;
        public Holiday? TodayHoliday => _todayHoliday;
        public List<BellEvent> TodayEvents => _todayEvents;
        public bool IsExamMode => _isExamMode;
        public bool IsCeremonyMode => _isCeremonyMode;

        public BellSchedulerService(
            BellScheduleRepository scheduleRepo,
            BellEventRepository eventRepo,
            HolidayRepository holidayRepo,
            SettingRepository settingRepo,
            SoundFileRepository soundRepo,
            AudioService audioService,
            LogService logService,
            TimeService timeService)
        {
            _scheduleRepo = scheduleRepo;
            _eventRepo = eventRepo;
            _holidayRepo = holidayRepo;
            _settingRepo = settingRepo;
            _soundRepo = soundRepo;
            _audioService = audioService;
            _logService = logService;
            _timeService = timeService;
        }

        /// <summary>
        /// Zamanlayıcıyı başlatır. Uygulama açılışında çağrılmalıdır.
        /// </summary>
        public async Task StartAsync()
        {
            if (_isRunning) return;

            // Bugünkü verileri yükle
            await RefreshTodayDataAsync();

            // 1 saniyelik hassas timer
            _timer = new System.Timers.Timer(1000);
            _timer.Elapsed += OnTimerElapsed;
            _timer.AutoReset = true;
            _timer.Start();

            _isRunning = true;
            await _logService.InfoAsync("Zil zamanlama servisi başlatıldı", "BellScheduler");
            StatusChanged?.Invoke(this, "Sistem Çalışıyor");
        }

        /// <summary>
        /// Zamanlayıcıyı durdurur.
        /// </summary>
        public async Task StopAsync()
        {
            if (!_isRunning) return;

            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;
            _isRunning = false;

            await _logService.InfoAsync("Zil zamanlama servisi durduruldu", "BellScheduler");
            StatusChanged?.Invoke(this, "Sistem Durdu");
        }

        /// <summary>
        /// Her saniye tetiklenen ana döngü
        /// </summary>
        private async void OnTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            try
            {
                var now = _timeService.Now;

                // Gün değişti mi? Yeni güne geçişte verileri yenile
                if (now.Date != _lastCheckedDay)
                {
                    await RefreshTodayDataAsync();
                    // Çalınan zil listesini sıfırla (yeni gün)
                    _firedBells.Clear();
                }

                // Sistem ses kapalıysa çalma
                var soundEnabled = await _settingRepo.GetValueAsync(SettingKeys.SoundEnabled, "true");
                if (soundEnabled != "true") return;
 
                // Sınav veya Tören modu aktifse çalma
                if (_isExamMode || _isCeremonyMode) return;
 
                // Tatil kontrolü - ziller devre dışıysa çalma
                if (_todayHoliday?.BellsDisabled == true) return;

                // Aktif program yoksa çalma
                if (_currentSchedule == null || _todayEvents.Count == 0) return;

                // Şu anki dakika için zil olaylarını kontrol et (saniye bazında, ilk saniyede çal)
                if (now.Second != 0) return; // Sadece her dakikanın 0. saniyesinde kontrol et

                var currentTime = now.TimeOfDay;
                var matchingEvents = _todayEvents
                    .Where(e => e.BellTime.Hours == currentTime.Hours &&
                                e.BellTime.Minutes == currentTime.Minutes &&
                                e.IsEnabled)
                    .ToList();

                foreach (var bellEvent in matchingEvents)
                {
                    // Çift çalma koruması
                    string key = $"{now:yyyy-MM-dd}_{bellEvent.Id}";
                    if (_firedBells.TryAdd(key, 0))
                    {
                        // Zili çal (UI thread'i engellemeden)
                        _ = FireBellAsync(bellEvent, now);
                    }
                }

                // Sonraki zil olayını UI'ye bildir
                var nextEvent = GetNextBellEvent(currentTime);
                NextBellChanged?.Invoke(this, nextEvent);
            }
            catch (Exception ex)
            {
                await _logService.ErrorAsync($"Timer hatası: {ex.Message}", "BellScheduler", ex.ToString());
            }
        }

        /// <summary>
        /// Zil çalar ve olayı kaydeder
        /// </summary>
        private async Task FireBellAsync(BellEvent bellEvent, DateTime fireTime)
        {
            try
            {
                // Ses dosyasını belirle
                string? soundPath = null;
                if (bellEvent.SoundFileId.HasValue)
                {
                    // Olaya özel ses
                    var sound = await GetSoundFilePathAsync(bellEvent.SoundFileId.Value);
                    soundPath = sound;
                }
                else
                {
                    // Olay tipine göre varsayılan ses
                    soundPath = await GetDefaultSoundPathAsync(bellEvent.EventType);
                }

                if (!string.IsNullOrEmpty(soundPath) && File.Exists(soundPath))
                {
                    await _audioService.PlayAsync(soundPath, bellEvent.DurationSeconds);
                }

                // Log yaz
                await _logService.InfoAsync(
                    $"Zil çaldı: {bellEvent.Name} ({bellEvent.BellTimeFormatted})",
                    "Bell",
                    $"Program: {_currentSchedule?.Name}, Olay ID: {bellEvent.Id}");

                // UI olayını tetikle
                BellFired?.Invoke(this, new BellFiredEventArgs(bellEvent, fireTime));
            }
            catch (Exception ex)
            {
                await _logService.ErrorAsync($"Zil çalma hatası: {ex.Message}", "Bell", ex.ToString());
            }
        }

        /// <summary>
        /// Manuel zil çalma - Kullanıcı tetiklemeli
        /// </summary>
        public async Task RingManualAsync(string? soundPath = null, int durationSeconds = 5)
        {
            try
            {
                if (string.IsNullOrEmpty(soundPath))
                    soundPath = await GetDefaultSoundPathAsync(BellEventType.Custom);

                if (!string.IsNullOrEmpty(soundPath) && File.Exists(soundPath))
                    await _audioService.PlayAsync(soundPath, durationSeconds);

                await _logService.InfoAsync("Manuel zil çalındı", "Bell", "Kullanıcı tarafından tetiklendi");
            }
            catch (Exception ex)
            {
                await _logService.ErrorAsync($"Manuel zil hatası: {ex.Message}", "Bell");
                throw;
            }
        }

        /// <summary>
        /// Bugünkü program verilerini veritabanından yükler
        /// </summary>
        public async Task RefreshTodayDataAsync()
        {
            _lastCheckedDay = _timeService.Today;
 
            // Sınav ve Tören modunu yükle
            var examVal = await _settingRepo.GetValueAsync("exam_mode_enabled", "false");
            _isExamMode = examVal == "true";
            var ceremonyVal = await _settingRepo.GetValueAsync("ceremony_mode_enabled", "false");
            _isCeremonyMode = ceremonyVal == "true";
 
            // Tatil kontrolü
            _todayHoliday = await _holidayRepo.GetForDateAsync(_timeService.Today);

            // Aktif programı bul
            _currentSchedule = await _scheduleRepo.GetActiveForTodayAsync();

            // Bugünün zil olaylarını yükle (gün bazlı)
            if (_currentSchedule != null)
            {
                int todayDayIndex = _timeService.Now.DayOfWeek switch
                {
                    System.DayOfWeek.Monday => 1,
                    System.DayOfWeek.Tuesday => 2,
                    System.DayOfWeek.Wednesday => 3,
                    System.DayOfWeek.Thursday => 4,
                    System.DayOfWeek.Friday => 5,
                    System.DayOfWeek.Saturday => 6,
                    System.DayOfWeek.Sunday => 7,
                    _ => 0
                };
                var events = await _eventRepo.GetByScheduleIdAndDayAsync(_currentSchedule.Id, todayDayIndex);
                _todayEvents = events.OrderBy(e => e.BellTime).ToList();
            }
            else
            {
                _todayEvents = new List<BellEvent>();
            }

            StatusChanged?.Invoke(this, _currentSchedule != null
                ? $"Program: {_currentSchedule.Name}"
                : "Aktif program bulunamadı");
        }

        /// <summary>
        /// Mevcut saatten sonraki ilk zil olayını döndürür
        /// </summary>
        public BellEvent? GetNextBellEvent(TimeSpan? fromTime = null)
        {
            var time = fromTime ?? _timeService.Now.TimeOfDay;
            return _todayEvents
                .Where(e => e.IsEnabled && e.BellTime > time)
                .OrderBy(e => e.BellTime)
                .FirstOrDefault();
        }

        /// <summary>
        /// Sonraki zile kalan süreyi döndürür
        /// </summary>
        public TimeSpan? GetTimeUntilNextBell()
        {
            var next = GetNextBellEvent();
            if (next == null) return null;
            var remaining = next.BellTime - _timeService.Now.TimeOfDay;
            return remaining.TotalSeconds > 0 ? remaining : null;
        }

        private async Task<string?> GetSoundFilePathAsync(int soundFileId)
        {
            try
            {
                var soundFile = await _soundRepo.GetByIdAsync(soundFileId);
                return soundFile?.FilePath;
            }
            catch { return null; }
        }

        private async Task<string?> GetDefaultSoundPathAsync(BellEventType eventType)
        {
            string settingKey = eventType switch
            {
                BellEventType.ClassStart => SettingKeys.StartSoundId,
                BellEventType.ClassEnd   => SettingKeys.EndSoundId,
                _                        => SettingKeys.DefaultSoundId
            };

            var soundIdStr = await _settingRepo.GetValueAsync(settingKey, "0");
            if (int.TryParse(soundIdStr, out int soundId) && soundId > 0)
                return await GetSoundFilePathAsync(soundId);

            return null;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _timer?.Stop();
                _timer?.Dispose();
                _disposed = true;
                GC.SuppressFinalize(this);
            }
        }
    }

    /// <summary>
    /// Zil çalındığında tetiklenen olay argümanları
    /// </summary>
    public class BellFiredEventArgs : EventArgs
    {
        public BellEvent BellEvent { get; }
        public DateTime FireTime { get; }

        public BellFiredEventArgs(BellEvent bellEvent, DateTime fireTime)
        {
            BellEvent = bellEvent;
            FireTime = fireTime;
        }
    }
}
