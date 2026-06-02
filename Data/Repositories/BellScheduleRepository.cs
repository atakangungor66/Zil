using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SchoolBellSystem.Data.Repositories
{
    public class BellScheduleRepository : IRepository<BellSchedule>
    {
        private readonly DatabaseContext _db;

        public BellScheduleRepository(DatabaseContext db) => _db = db;

        public async Task<BellSchedule?> GetByIdAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM BellSchedules WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<IEnumerable<BellSchedule>> GetAllAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM BellSchedules ORDER BY Name ASC";
                using var reader = cmd.ExecuteReader();
                var list = new List<BellSchedule>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<BellSchedule?> GetActiveForTodayAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                
                var day = DateTime.Today.DayOfWeek;
                int dayBit = day switch
                {
                    DayOfWeek.Monday => 1,
                    DayOfWeek.Tuesday => 2,
                    DayOfWeek.Wednesday => 4,
                    DayOfWeek.Thursday => 8,
                    DayOfWeek.Friday => 16,
                    DayOfWeek.Saturday => 32,
                    DayOfWeek.Sunday => 64,
                    _ => 0
                };

                // Find any active schedule that is valid for today
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT * FROM BellSchedules WHERE IsActive = 1 ORDER BY IsDefault DESC, Name ASC";
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        var sched = MapFromReader(reader);
                        if ((sched.ValidDays & dayBit) != 0)
                        {
                            return sched;
                        }
                    }
                }

                return null;
            });
        }

        public async Task<int> InsertAsync(BellSchedule entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO BellSchedules (Name, Description, ScheduleType, IsActive, IsDefault, ValidDays, CreatedAt, UpdatedAt)
                    VALUES (@name, @desc, @type, @active, @def, @days, datetime('now', 'localtime'), datetime('now', 'localtime'));
                    SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@desc", entity.Description);
                cmd.Parameters.AddWithValue("@type", entity.ScheduleType);
                cmd.Parameters.AddWithValue("@active", entity.IsActive ? 1 : 0);
                cmd.Parameters.AddWithValue("@def", entity.IsDefault ? 1 : 0);
                cmd.Parameters.AddWithValue("@days", entity.ValidDays);
                return Convert.ToInt32(cmd.ExecuteScalar());
            });
        }

        public async Task<bool> UpdateAsync(BellSchedule entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE BellSchedules SET
                        Name = @name, Description = @desc, ScheduleType = @type,
                        IsActive = @active, IsDefault = @def, ValidDays = @days,
                        UpdatedAt = datetime('now', 'localtime')
                    WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", entity.Id);
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@desc", entity.Description);
                cmd.Parameters.AddWithValue("@type", entity.ScheduleType);
                cmd.Parameters.AddWithValue("@active", entity.IsActive ? 1 : 0);
                cmd.Parameters.AddWithValue("@def", entity.IsDefault ? 1 : 0);
                cmd.Parameters.AddWithValue("@days", entity.ValidDays);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<bool> DeleteAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM BellSchedules WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        private static BellSchedule MapFromReader(SqliteDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = r.GetString(r.GetOrdinal("Name")),
            Description = r.IsDBNull(r.GetOrdinal("Description")) ? "" : r.GetString(r.GetOrdinal("Description")),
            ScheduleType = r.GetInt32(r.GetOrdinal("ScheduleType")),
            IsActive = r.GetInt32(r.GetOrdinal("IsActive")) == 1,
            IsDefault = r.GetInt32(r.GetOrdinal("IsDefault")) == 1,
            ValidDays = r.GetInt32(r.GetOrdinal("ValidDays")),
            CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
            UpdatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("UpdatedAt")))
        };
    }
}
