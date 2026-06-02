using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;

namespace SchoolBellSystem.Data.Repositories
{
    /// <summary>
    /// Zil olayı veri erişim katmanı
    /// </summary>
    public class BellEventRepository : IRepository<BellEvent>
    {
        private readonly DatabaseContext _db;

        public BellEventRepository(DatabaseContext db) => _db = db;

        public async Task<BellEvent?> GetByIdAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM BellEvents WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<IEnumerable<BellEvent>> GetAllAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM BellEvents ORDER BY BellTime ASC";
                using var reader = cmd.ExecuteReader();
                var list = new List<BellEvent>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<IEnumerable<BellEvent>> GetByScheduleIdAsync(int scheduleId)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT * FROM BellEvents 
                    WHERE ScheduleId = @sid AND IsEnabled = 1
                    ORDER BY BellTime ASC";
                cmd.Parameters.AddWithValue("@sid", scheduleId);
                using var reader = cmd.ExecuteReader();
                var list = new List<BellEvent>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        /// <summary>Belirli bir program ve gün için olayları getirir (0=tümü dahil)</summary>
        public async Task<IEnumerable<BellEvent>> GetByScheduleIdAndDayAsync(int scheduleId, int dayOfWeek)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT * FROM BellEvents 
                    WHERE ScheduleId = @sid AND IsEnabled = 1
                          AND (DayOfWeek = @day OR DayOfWeek = 0)
                    ORDER BY BellTime ASC";
                cmd.Parameters.AddWithValue("@sid", scheduleId);
                cmd.Parameters.AddWithValue("@day", dayOfWeek);
                using var reader = cmd.ExecuteReader();
                var list = new List<BellEvent>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        /// <summary>Belirli bir program ve tam gün filtresi (sadece o güne ait olanlar, 0 dahil değil)</summary>
        public async Task<IEnumerable<BellEvent>> GetByScheduleIdExactDayAsync(int scheduleId, int dayOfWeek)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT * FROM BellEvents 
                    WHERE ScheduleId = @sid AND DayOfWeek = @day
                    ORDER BY BellTime ASC";
                cmd.Parameters.AddWithValue("@sid", scheduleId);
                cmd.Parameters.AddWithValue("@day", dayOfWeek);
                using var reader = cmd.ExecuteReader();
                var list = new List<BellEvent>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        /// <summary>Belirli bir dakika için tetiklenmesi gereken zil olaylarını bulur</summary>
        public async Task<IEnumerable<BellEvent>> GetEventsForTimeAsync(int scheduleId, TimeSpan time)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                // Tam dakika eşleştirmesi (saniyeyi görmezden gel)
                string timeStr = $"{time.Hours:D2}:{time.Minutes:D2}";
                cmd.CommandText = @"
                    SELECT * FROM BellEvents 
                    WHERE ScheduleId = @sid AND IsEnabled = 1 
                          AND substr(BellTime, 1, 5) = @time";
                cmd.Parameters.AddWithValue("@sid", scheduleId);
                cmd.Parameters.AddWithValue("@time", timeStr);
                using var reader = cmd.ExecuteReader();
                var list = new List<BellEvent>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<int> InsertAsync(BellEvent entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO BellEvents (ScheduleId, Name, BellTime, EventType, SoundFileId, DurationSeconds, IsEnabled, OrderIndex, Notes, DayOfWeek)
                    VALUES (@sid, @name, @time, @type, @sound, @dur, @enabled, @order, @notes, @day);
                    SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@sid", entity.ScheduleId);
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@time", entity.BellTime.ToString(@"hh\:mm\:ss"));
                cmd.Parameters.AddWithValue("@type", (int)entity.EventType);
                cmd.Parameters.AddWithValue("@sound", entity.SoundFileId.HasValue ? entity.SoundFileId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@dur", entity.DurationSeconds);
                cmd.Parameters.AddWithValue("@enabled", entity.IsEnabled ? 1 : 0);
                cmd.Parameters.AddWithValue("@order", entity.OrderIndex);
                cmd.Parameters.AddWithValue("@notes", entity.Notes ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@day", entity.DayOfWeek);
                return Convert.ToInt32(cmd.ExecuteScalar());
            });
        }

        public async Task<bool> UpdateAsync(BellEvent entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE BellEvents SET
                        Name = @name, BellTime = @time, EventType = @type,
                        SoundFileId = @sound, DurationSeconds = @dur,
                        IsEnabled = @enabled, OrderIndex = @order, Notes = @notes, DayOfWeek = @day
                    WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", entity.Id);
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@time", entity.BellTime.ToString(@"hh\:mm\:ss"));
                cmd.Parameters.AddWithValue("@type", (int)entity.EventType);
                cmd.Parameters.AddWithValue("@sound", entity.SoundFileId.HasValue ? entity.SoundFileId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@dur", entity.DurationSeconds);
                cmd.Parameters.AddWithValue("@enabled", entity.IsEnabled ? 1 : 0);
                cmd.Parameters.AddWithValue("@order", entity.OrderIndex);
                cmd.Parameters.AddWithValue("@notes", entity.Notes ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@day", entity.DayOfWeek);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<bool> DeleteAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM BellEvents WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        /// <summary>Belirli bir program ve güne ait tüm olayları siler</summary>
        public async Task DeleteByScheduleIdAndDayAsync(int scheduleId, int dayOfWeek)
        {
            await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM BellEvents WHERE ScheduleId = @sid AND DayOfWeek = @day";
                cmd.Parameters.AddWithValue("@sid", scheduleId);
                cmd.Parameters.AddWithValue("@day", dayOfWeek);
                cmd.ExecuteNonQuery();
            });
        }

        private static BellEvent MapFromReader(SqliteDataReader r) => new()
        {
            Id              = r.GetInt32(r.GetOrdinal("Id")),
            ScheduleId      = r.GetInt32(r.GetOrdinal("ScheduleId")),
            Name            = r.GetString(r.GetOrdinal("Name")),
            BellTime        = TimeSpan.Parse(r.GetString(r.GetOrdinal("BellTime"))),
            EventType       = (BellEventType)r.GetInt32(r.GetOrdinal("EventType")),
            SoundFileId     = r.IsDBNull(r.GetOrdinal("SoundFileId")) ? null : r.GetInt32(r.GetOrdinal("SoundFileId")),
            DurationSeconds = r.GetInt32(r.GetOrdinal("DurationSeconds")),
            IsEnabled       = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
            OrderIndex      = r.GetInt32(r.GetOrdinal("OrderIndex")),
            Notes           = r.IsDBNull(r.GetOrdinal("Notes")) ? null : r.GetString(r.GetOrdinal("Notes")),
            DayOfWeek       = r.GetInt32(r.GetOrdinal("DayOfWeek")),
        };
    }
}
