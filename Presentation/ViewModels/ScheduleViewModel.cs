using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using SchoolBellSystem.Models;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MessageBox = System.Windows.MessageBox;

namespace SchoolBellSystem.Presentation.ViewModels
{
    /// <summary>
    /// Zil programları ve olayların CRUD yönetimi — Gün bazlı düzenleme desteği
    /// </summary>
    public class ScheduleViewModel : ViewModelBase
    {
        private readonly BellScheduleRepository _scheduleRepo;
        private readonly BellEventRepository _eventRepo;
        private readonly LogService _log;
        private readonly BellSchedulerService _scheduler;

        private BellSchedule? _selectedSchedule;
        private BellEvent? _selectedEvent;
        private ObservableCollection<BellSchedule> _schedules = new();
        private ObservableCollection<BellEvent> _events = new();

        // ─── Yeni Program Formu ───
        private string _newScheduleName = "";
        private string _newScheduleDesc = "";

        // ─── Yeni Olay Formu ───
        private string _newEventName = "";
        private string _newEventTime = "08:00";
        private int _newEventDuration = 5;
        private int _selectedEventTypeIndex;

        // ─── Toplu Oluşturma Sihirbazı ───
        private int _wizardClassCount = 8;
        private string _wizardStartTime = "08:00";
        private int _wizardClassDuration = 40;
        private int _wizardBreakDuration = 10;
        private bool _wizardHasLunchBreak = true;
        private int _wizardLunchBreakAfterClass = 4;
        private int _wizardLunchBreakDuration = 60;

        // ─── Gün Seçimi ───
        private int _selectedDayIndex = 0; // 0=Pzt ... 6=Paz

        #region Properties

        public ObservableCollection<BellSchedule> Schedules
        {
            get => _schedules;
            set => SetProperty(ref _schedules, value);
        }

        public ObservableCollection<BellEvent> Events
        {
            get => _events;
            set => SetProperty(ref _events, value);
        }

        public BellSchedule? SelectedSchedule
        {
            get => _selectedSchedule;
            set 
            { 
                if (SetProperty(ref _selectedSchedule, value)) 
                {
                    UpdateDaySelectionFromSchedule();
                    _ = LoadEventsAsync(); 
                }
            }
        }

        public BellEvent? SelectedEvent
        {
            get => _selectedEvent;
            set => SetProperty(ref _selectedEvent, value);
        }

        /// <summary>
        /// Seçili gün tab indeksi: 0=Pzt, 1=Sal, 2=Çar, 3=Per, 4=Cum, 5=Cmt, 6=Paz
        /// </summary>
        public int SelectedDayIndex
        {
            get => _selectedDayIndex;
            set
            {
                if (SetProperty(ref _selectedDayIndex, value))
                {
                    _ = LoadEventsAsync();
                }
            }
        }

        /// <summary>Seçili günün Türkçe adı</summary>
        public string SelectedDayName => _selectedDayIndex switch
        {
            0 => "Pazartesi",
            1 => "Salı",
            2 => "Çarşamba",
            3 => "Perşembe",
            4 => "Cuma",
            5 => "Cumartesi",
            6 => "Pazar",
            _ => ""
        };

        /// <summary>Seçili günün DB DayOfWeek değeri (1-7)</summary>
        private int SelectedDayOfWeek => _selectedDayIndex + 1;

        public string NewScheduleName { get => _newScheduleName; set => SetProperty(ref _newScheduleName, value); }
        public string NewScheduleDesc { get => _newScheduleDesc; set => SetProperty(ref _newScheduleDesc, value); }
        public string NewEventName { get => _newEventName; set => SetProperty(ref _newEventName, value); }
        public string NewEventTime { get => _newEventTime; set => SetProperty(ref _newEventTime, value); }
        public int NewEventDuration { get => _newEventDuration; set => SetProperty(ref _newEventDuration, value); }
        public int SelectedEventTypeIndex { get => _selectedEventTypeIndex; set => SetProperty(ref _selectedEventTypeIndex, value); }

        public int WizardClassCount { get => _wizardClassCount; set => SetProperty(ref _wizardClassCount, value); }
        public string WizardStartTime { get => _wizardStartTime; set => SetProperty(ref _wizardStartTime, value); }
        public int WizardClassDuration { get => _wizardClassDuration; set => SetProperty(ref _wizardClassDuration, value); }
        public int WizardBreakDuration { get => _wizardBreakDuration; set => SetProperty(ref _wizardBreakDuration, value); }
        public bool WizardHasLunchBreak { get => _wizardHasLunchBreak; set => SetProperty(ref _wizardHasLunchBreak, value); }
        public int WizardLunchBreakAfterClass { get => _wizardLunchBreakAfterClass; set => SetProperty(ref _wizardLunchBreakAfterClass, value); }
        public int WizardLunchBreakDuration { get => _wizardLunchBreakDuration; set => SetProperty(ref _wizardLunchBreakDuration, value); }

        // ─── Geçerli Günler Seçimi (Schedule düzeyinde) ───
        private bool _isUpdatingDays;
        
        private bool _isMondaySelected;
        public bool IsMondaySelected { get => _isMondaySelected; set { if (SetProperty(ref _isMondaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isTuesdaySelected;
        public bool IsTuesdaySelected { get => _isTuesdaySelected; set { if (SetProperty(ref _isTuesdaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isWednesdaySelected;
        public bool IsWednesdaySelected { get => _isWednesdaySelected; set { if (SetProperty(ref _isWednesdaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isThursdaySelected;
        public bool IsThursdaySelected { get => _isThursdaySelected; set { if (SetProperty(ref _isThursdaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isFridaySelected;
        public bool IsFridaySelected { get => _isFridaySelected; set { if (SetProperty(ref _isFridaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isSaturdaySelected;
        public bool IsSaturdaySelected { get => _isSaturdaySelected; set { if (SetProperty(ref _isSaturdaySelected, value)) UpdateScheduleValidDays(); } }

        private bool _isSundaySelected;
        public bool IsSundaySelected { get => _isSundaySelected; set { if (SetProperty(ref _isSundaySelected, value)) UpdateScheduleValidDays(); } }

        #endregion

        #region Commands

        public ICommand AddScheduleCommand { get; }
        public ICommand DeleteScheduleCommand { get; }
        public ICommand AddEventCommand { get; }
        public ICommand DeleteEventCommand { get; }
        public ICommand RefreshCommand { get; }
        public ICommand GenerateScheduleCommand { get; }
        public ICommand CopyToAllDaysCommand { get; }
        public ICommand SelectDayCommand { get; }

        #endregion

        public ScheduleViewModel(BellScheduleRepository scheduleRepo, BellEventRepository eventRepo, LogService log, BellSchedulerService scheduler)
        {
            _scheduleRepo = scheduleRepo;
            _eventRepo = eventRepo;
            _log = log;
            _scheduler = scheduler;

            AddScheduleCommand = new AsyncRelayCommand(AddScheduleAsync);
            DeleteScheduleCommand = new AsyncRelayCommand(DeleteScheduleAsync);
            AddEventCommand = new AsyncRelayCommand(AddEventAsync);
            DeleteEventCommand = new AsyncRelayCommand(DeleteEventAsync);
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            GenerateScheduleCommand = new AsyncRelayCommand(GenerateScheduleAsync);
            CopyToAllDaysCommand = new AsyncRelayCommand(CopyToAllDaysAsync);
            SelectDayCommand = new RelayCommand<int>(day => SelectedDayIndex = day);
        }

        public override async Task LoadAsync()
        {
            var list = await _scheduleRepo.GetAllAsync();
            Schedules = new ObservableCollection<BellSchedule>(list);
            if (Schedules.Count > 0 && SelectedSchedule == null)
                SelectedSchedule = Schedules[0];
        }

        private async Task LoadEventsAsync()
        {
            if (_selectedSchedule == null) { Events = new(); return; }
            var list = await _eventRepo.GetByScheduleIdExactDayAsync(_selectedSchedule.Id, SelectedDayOfWeek);
            Events = new ObservableCollection<BellEvent>(list);
            OnPropertyChanged(nameof(SelectedDayName));
        }

        private void UpdateDaySelectionFromSchedule()
        {
            _isUpdatingDays = true;
            if (_selectedSchedule == null)
            {
                IsMondaySelected = IsTuesdaySelected = IsWednesdaySelected = IsThursdaySelected = IsFridaySelected = IsSaturdaySelected = IsSundaySelected = false;
            }
            else
            {
                int days = _selectedSchedule.ValidDays;
                IsMondaySelected = (days & 1) != 0;
                IsTuesdaySelected = (days & 2) != 0;
                IsWednesdaySelected = (days & 4) != 0;
                IsThursdaySelected = (days & 8) != 0;
                IsFridaySelected = (days & 16) != 0;
                IsSaturdaySelected = (days & 32) != 0;
                IsSundaySelected = (days & 64) != 0;
            }
            _isUpdatingDays = false;
        }

        private async void UpdateScheduleValidDays()
        {
            if (_isUpdatingDays || _selectedSchedule == null) return;

            int days = 0;
            if (IsMondaySelected) days |= 1;
            if (IsTuesdaySelected) days |= 2;
            if (IsWednesdaySelected) days |= 4;
            if (IsThursdaySelected) days |= 8;
            if (IsFridaySelected) days |= 16;
            if (IsSaturdaySelected) days |= 32;
            if (IsSundaySelected) days |= 64;

            _selectedSchedule.ValidDays = days;
            await _scheduleRepo.UpdateAsync(_selectedSchedule);
            await _scheduler.RefreshTodayDataAsync();
        }

        private async Task AddScheduleAsync()
        {
            if (string.IsNullOrWhiteSpace(NewScheduleName))
            {
                MessageBox.Show("Program adı giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var schedule = new BellSchedule
            {
                Name = NewScheduleName.Trim(),
                Description = NewScheduleDesc.Trim(),
                IsActive = true,
                ValidDays = 31 // Ptesi-Cuma
            };

            await _scheduleRepo.InsertAsync(schedule);
            await _log.InfoAsync($"Yeni program oluşturuldu: {schedule.Name}", "Schedule");
            await _scheduler.RefreshTodayDataAsync();

            NewScheduleName = "";
            NewScheduleDesc = "";
            await LoadAsync();
        }

        private async Task DeleteScheduleAsync()
        {
            if (SelectedSchedule == null) return;
            var result = MessageBox.Show(
                $"'{SelectedSchedule.Name}' programını silmek istediğinize emin misiniz?\nBu programa ait tüm zil olayları da silinecektir.",
                "Programı Sil", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            await _scheduleRepo.DeleteAsync(SelectedSchedule.Id);
            await _log.InfoAsync($"Program silindi: {SelectedSchedule.Name}", "Schedule");
            await _scheduler.RefreshTodayDataAsync();
            SelectedSchedule = null;
            await LoadAsync();
        }

        private async Task AddEventAsync()
        {
            if (SelectedSchedule == null || string.IsNullOrWhiteSpace(NewEventName))
            {
                MessageBox.Show("Bir program seçin ve olay adı giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TimeSpan.TryParse(NewEventTime, out var time))
            {
                MessageBox.Show("Geçerli bir saat giriniz (HH:MM).", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var evt = new BellEvent
            {
                ScheduleId = SelectedSchedule.Id,
                Name = NewEventName.Trim(),
                BellTime = time,
                EventType = (BellEventType)SelectedEventTypeIndex,
                DurationSeconds = NewEventDuration,
                IsEnabled = true,
                OrderIndex = Events.Count,
                DayOfWeek = SelectedDayOfWeek
            };

            await _eventRepo.InsertAsync(evt);
            await _log.InfoAsync($"Yeni zil olayı eklendi: {evt.Name} ({evt.BellTimeFormatted}) - {SelectedDayName}", "Schedule");
            await _scheduler.RefreshTodayDataAsync();

            NewEventName = "";
            NewEventTime = "08:00";
            await LoadEventsAsync();
        }

        private async Task DeleteEventAsync()
        {
            if (SelectedEvent == null) return;
            await _eventRepo.DeleteAsync(SelectedEvent.Id);
            await _log.InfoAsync($"Zil olayı silindi: {SelectedEvent.Name}", "Schedule");
            await _scheduler.RefreshTodayDataAsync();
            SelectedEvent = null;
            await LoadEventsAsync();
        }

        /// <summary>
        /// Seçili günün programını haftanın diğer tüm günlerine kopyalar
        /// </summary>
        private async Task CopyToAllDaysAsync()
        {
            if (SelectedSchedule == null)
            {
                MessageBox.Show("Lütfen önce bir program seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                $"'{SelectedDayName}' gününün zil saatleri diğer tüm günlere kopyalanacaktır.\nDiğer günlerin mevcut ayarları silinecektir.\n\nDevam etmek istiyor musunuz?",
                "Tüm Günlere Kopyala", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            // Seçili günün olaylarını oku
            var sourceEvents = await _eventRepo.GetByScheduleIdExactDayAsync(SelectedSchedule.Id, SelectedDayOfWeek);
            var sourceList = sourceEvents.ToList();

            // Diğer 6 günün olaylarını sil ve yeniden oluştur
            for (int day = 1; day <= 7; day++)
            {
                if (day == SelectedDayOfWeek) continue; // Kaynak günü atla

                // O güne ait tüm olayları sil
                await _eventRepo.DeleteByScheduleIdAndDayAsync(SelectedSchedule.Id, day);

                // Kaynak olayları yeni güne kopyala
                int order = 0;
                foreach (var src in sourceList)
                {
                    var copy = new BellEvent
                    {
                        ScheduleId = SelectedSchedule.Id,
                        Name = src.Name,
                        BellTime = src.BellTime,
                        EventType = src.EventType,
                        SoundFileId = src.SoundFileId,
                        DurationSeconds = src.DurationSeconds,
                        IsEnabled = src.IsEnabled,
                        OrderIndex = order++,
                        Notes = src.Notes,
                        DayOfWeek = day
                    };
                    await _eventRepo.InsertAsync(copy);
                }
            }

            await _log.InfoAsync($"'{SelectedDayName}' günü tüm günlere kopyalandı ({sourceList.Count} olay)", "Schedule");
            await _scheduler.RefreshTodayDataAsync();
            MessageBox.Show($"{SelectedDayName} gününün programı diğer tüm günlere başarıyla kopyalandı.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task GenerateScheduleAsync()
        {
            if (SelectedSchedule == null)
            {
                MessageBox.Show("Lütfen önce bir program seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!TimeSpan.TryParse(WizardStartTime, out var currentTime))
            {
                MessageBox.Show("Geçerli bir başlangıç saati giriniz (HH:MM).", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                $"Bu işlem '{SelectedDayName}' gününe ait tüm zil olaylarını silip yeniden oluşturacaktır.\nDevam etmek istiyor musunuz?",
                "Onay", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            // Seçili günün olaylarını sil
            await _eventRepo.DeleteByScheduleIdAndDayAsync(SelectedSchedule.Id, SelectedDayOfWeek);

            int order = 0;

            for (int i = 1; i <= WizardClassCount; i++)
            {
                // Giriş Zili
                var startEvt = new BellEvent
                {
                    ScheduleId = SelectedSchedule.Id,
                    Name = $"{i}. Ders Giriş",
                    BellTime = currentTime,
                    EventType = BellEventType.ClassStart,
                    DurationSeconds = 5,
                    IsEnabled = true,
                    OrderIndex = order++,
                    DayOfWeek = SelectedDayOfWeek
                };
                await _eventRepo.InsertAsync(startEvt);

                // Ders süresi ekle
                currentTime = currentTime.Add(TimeSpan.FromMinutes(WizardClassDuration));

                // Çıkış Zili
                var endEvt = new BellEvent
                {
                    ScheduleId = SelectedSchedule.Id,
                    Name = $"{i}. Ders Çıkış",
                    BellTime = currentTime,
                    EventType = BellEventType.ClassEnd,
                    DurationSeconds = 5,
                    IsEnabled = true,
                    OrderIndex = order++,
                    DayOfWeek = SelectedDayOfWeek
                };
                await _eventRepo.InsertAsync(endEvt);

                // Teneffüs veya Öğle Arası ekle (Son ders değilse)
                if (i < WizardClassCount)
                {
                    if (WizardHasLunchBreak && i == WizardLunchBreakAfterClass)
                    {
                        currentTime = currentTime.Add(TimeSpan.FromMinutes(WizardLunchBreakDuration));
                    }
                    else
                    {
                        currentTime = currentTime.Add(TimeSpan.FromMinutes(WizardBreakDuration));
                    }
                }
            }

            await _log.InfoAsync($"Zil programı sihirbaz ile oluşturuldu: {SelectedSchedule.Name} - {SelectedDayName}", "Schedule");
            await _scheduler.RefreshTodayDataAsync();
            await LoadEventsAsync();
            MessageBox.Show($"{SelectedDayName} günü için program başarıyla oluşturuldu.", "Başarılı", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
