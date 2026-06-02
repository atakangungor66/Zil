using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Helpers;
using SchoolBellSystem.Models;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MessageBox = System.Windows.MessageBox;

namespace SchoolBellSystem.Presentation.ViewModels
{
    public class HolidayViewModel : ViewModelBase
    {
        private readonly HolidayRepository _holidayRepo;
        private readonly LogService _log;

        private ObservableCollection<Holiday> _holidays = new();
        private Holiday? _selectedHoliday;

        private string _newHolidayName = "";
        private DateTime _newHolidayDate = DateTime.Now;
        private bool _isRecurring = false;

        public ObservableCollection<Holiday> Holidays
        {
            get => _holidays;
            set => SetProperty(ref _holidays, value);
        }

        public Holiday? SelectedHoliday
        {
            get => _selectedHoliday;
            set => SetProperty(ref _selectedHoliday, value);
        }

        public string NewHolidayName
        {
            get => _newHolidayName;
            set => SetProperty(ref _newHolidayName, value);
        }

        public DateTime NewHolidayDate
        {
            get => _newHolidayDate;
            set => SetProperty(ref _newHolidayDate, value);
        }

        public bool IsRecurring
        {
            get => _isRecurring;
            set => SetProperty(ref _isRecurring, value);
        }

        public ICommand AddHolidayCommand { get; }
        public ICommand DeleteHolidayCommand { get; }

        public HolidayViewModel(HolidayRepository holidayRepo, LogService log)
        {
            _holidayRepo = holidayRepo;
            _log = log;

            AddHolidayCommand = new AsyncRelayCommand(AddHolidayAsync);
            DeleteHolidayCommand = new AsyncRelayCommand(DeleteHolidayAsync);
        }

        public override async Task LoadAsync()
        {
            var list = await _holidayRepo.GetAllAsync();
            Holidays = new ObservableCollection<Holiday>(list);
        }

        private async Task AddHolidayAsync()
        {
            if (string.IsNullOrWhiteSpace(NewHolidayName))
            {
                MessageBox.Show("Tatil adı giriniz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var holiday = new Holiday
            {
                Name = NewHolidayName.Trim(),
                Date = NewHolidayDate.ToString("yyyy-MM-dd"),
                IsRecurringYearly = IsRecurring
            };

            await _holidayRepo.InsertAsync(holiday);
            await _log.InfoAsync($"Tatil eklendi: {holiday.Name} ({holiday.Date:dd.MM.yyyy})", "Holiday");

            NewHolidayName = "";
            IsRecurring = false;
            await LoadAsync();
        }

        private async Task DeleteHolidayAsync()
        {
            if (SelectedHoliday == null) return;
            var result = MessageBox.Show($"'{SelectedHoliday.Name}' tatilini silmek istiyor musunuz?",
                "Sil", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            await _holidayRepo.DeleteAsync(SelectedHoliday.Id);
            await _log.InfoAsync($"Tatil silindi: {SelectedHoliday.Name}", "Holiday");
            SelectedHoliday = null;
            await LoadAsync();
        }
    }
}
