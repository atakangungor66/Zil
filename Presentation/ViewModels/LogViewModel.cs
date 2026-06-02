using SchoolBellSystem.Data;
using SchoolBellSystem.Helpers;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SchoolBellSystem.Presentation.ViewModels
{
    public class LogEntry
    {
        public int Id { get; set; }
        public string Timestamp { get; set; } = "";
        public int Level { get; set; }
        public string Category { get; set; } = "";
        public string Message { get; set; } = "";
        public string? Details { get; set; }

        public string LevelText => Level switch
        {
            0 => "Debug",
            1 => "Bilgi",
            2 => "Uyarı",
            3 => "Hata",
            _ => "?"
        };
    }

    public class LogViewModel : ViewModelBase
    {
        private readonly DatabaseContext _db;
        private ObservableCollection<LogEntry> _logs = new();

        public ObservableCollection<LogEntry> Logs
        {
            get => _logs;
            set => SetProperty(ref _logs, value);
        }

        private string _searchText = "";
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    _ = LoadAsync();
                }
            }
        }
 
        private int _selectedLevelFilterIndex = 0;
        public int SelectedLevelFilterIndex
        {
            get => _selectedLevelFilterIndex;
            set
            {
                if (SetProperty(ref _selectedLevelFilterIndex, value))
                {
                    _ = LoadAsync();
                }
            }
        }
 
        private int _selectedCategoryFilterIndex = 0;
        public int SelectedCategoryFilterIndex
        {
            get => _selectedCategoryFilterIndex;
            set
            {
                if (SetProperty(ref _selectedCategoryFilterIndex, value))
                {
                    _ = LoadAsync();
                }
            }
        }
 
        public ICommand RefreshCommand { get; }
        public ICommand ClearCommand { get; }

        public LogViewModel(DatabaseContext db)
        {
            _db = db;
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            ClearCommand = new AsyncRelayCommand(ClearLogsAsync);
        }

        public override async Task LoadAsync()
        {
            await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                
                var query = "SELECT * FROM Logs";
                var conditions = new System.Collections.Generic.List<string>();
                
                if (_selectedLevelFilterIndex > 0)
                {
                    int levelVal = _selectedLevelFilterIndex - 1;
                    conditions.Add("Level = @level");
                    cmd.Parameters.AddWithValue("@level", levelVal);
                }
                
                if (_selectedCategoryFilterIndex > 0)
                {
                    string cat = _selectedCategoryFilterIndex switch
                    {
                        1 => "System",
                        2 => "Bell",
                        3 => "Schedule",
                        4 => "Holiday",
                        5 => "Audio",
                        6 => "Backup",
                        7 => "TimeSync",
                        _ => ""
                    };
                    if (!string.IsNullOrEmpty(cat))
                    {
                        conditions.Add("Category = @category");
                        cmd.Parameters.AddWithValue("@category", cat);
                    }
                }
                
                if (!string.IsNullOrWhiteSpace(_searchText))
                {
                    conditions.Add("(Message LIKE @search OR Category LIKE @search OR Details LIKE @search)");
                    cmd.Parameters.AddWithValue("@search", $"%{_searchText.Trim()}%");
                }
                
                if (conditions.Count > 0)
                {
                    query += " WHERE " + string.Join(" AND ", conditions);
                }
                
                query += " ORDER BY Timestamp DESC LIMIT 200";
                cmd.CommandText = query;
                
                using var reader = cmd.ExecuteReader();
                var list = new System.Collections.Generic.List<LogEntry>();
                while (reader.Read())
                {
                    list.Add(new LogEntry
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("Id")),
                        Timestamp = reader.GetString(reader.GetOrdinal("Timestamp")),
                        Level = reader.GetInt32(reader.GetOrdinal("Level")),
                        Category = reader.IsDBNull(reader.GetOrdinal("Category")) ? "" : reader.GetString(reader.GetOrdinal("Category")),
                        Message = reader.GetString(reader.GetOrdinal("Message")),
                        Details = reader.IsDBNull(reader.GetOrdinal("Details")) ? null : reader.GetString(reader.GetOrdinal("Details"))
                    });
                }
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    Logs = new ObservableCollection<LogEntry>(list);
                });
            });
        }

        private async Task ClearLogsAsync()
        {
            await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM Logs";
                cmd.ExecuteNonQuery();
            });
            await LoadAsync();
        }
    }
}
