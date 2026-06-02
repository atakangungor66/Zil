using System;
using System.Threading.Tasks;

namespace SchoolBellSystem.Business.Services
{
    public class LogService
    {
        private readonly Data.DatabaseContext _db;

        public LogService(Data.DatabaseContext db) => _db = db;

        public async Task LogAsync(int level, string category, string message, string? details = null, string? source = null)
        {
            await Task.Run(() =>
            {
                try
                {
                    using var conn = _db.CreateConnection();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO Logs (Level, Category, Message, Details, Source)
                        VALUES (@level, @cat, @msg, @details, @source)";
                    cmd.Parameters.AddWithValue("@level", level);
                    cmd.Parameters.AddWithValue("@cat", category);
                    cmd.Parameters.AddWithValue("@msg", message);
                    cmd.Parameters.AddWithValue("@details", details ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@source", source ?? (object)DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
                catch { /* Ignore logging errors to avoid application crash */ }
            });
        }

        public async Task InfoAsync(string message, string category = "System", string? details = null, string? source = null)
        {
            await LogAsync(1, category, message, details, source);
        }

        public async Task ErrorAsync(string message, string category = "System", string? details = null, string? source = null)
        {
            await LogAsync(3, category, message, details, source);
        }

        public async Task WarningAsync(string message, string category = "System", string? details = null, string? source = null)
        {
            await LogAsync(2, category, message, details, source);
        }

        public async Task DebugAsync(string message, string category = "System", string? details = null, string? source = null)
        {
            await LogAsync(0, category, message, details, source);
        }
    }
}
