using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SchoolBellSystem.Data.Repositories
{
    public class HolidayRepository : IRepository<Holiday>
    {
        private readonly DatabaseContext _db;

        public HolidayRepository(DatabaseContext db) => _db = db;

        public async Task<Holiday?> GetByIdAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Holidays WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<IEnumerable<Holiday>> GetAllAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Holidays ORDER BY Date ASC";
                using var reader = cmd.ExecuteReader();
                var list = new List<Holiday>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<Holiday?> GetForDateAsync(DateTime date)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                string exactDateStr = date.ToString("yyyy-mm-dd"); // wait, MM should be uppercase for month: "yyyy-MM-dd"
                string recurringDateStr = date.ToString("MM-dd");
                
                cmd.CommandText = @"
                    SELECT * FROM Holidays 
                    WHERE Date = @exactDate 
                       OR (IsRecurringYearly = 1 AND substr(Date, 6, 5) = @recurringDate)";
                cmd.Parameters.AddWithValue("@exactDate", date.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@recurringDate", recurringDateStr);
                
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<int> InsertAsync(Holiday entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO Holidays (Name, Date, HolidayType, BellsDisabled, SpecialSoundId, IsRecurringYearly, Notes)
                    VALUES (@name, @date, @type, @disabled, @sound, @recur, @notes);
                    SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@date", entity.Date);
                cmd.Parameters.AddWithValue("@type", entity.HolidayType);
                cmd.Parameters.AddWithValue("@disabled", entity.BellsDisabled ? 1 : 0);
                cmd.Parameters.AddWithValue("@sound", entity.SpecialSoundId.HasValue ? entity.SpecialSoundId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@recur", entity.IsRecurringYearly ? 1 : 0);
                cmd.Parameters.AddWithValue("@notes", entity.Notes ?? (object)DBNull.Value);
                return Convert.ToInt32(cmd.ExecuteScalar());
            });
        }

        public async Task<bool> UpdateAsync(Holiday entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE Holidays SET
                        Name = @name, Date = @date, HolidayType = @type,
                        BellsDisabled = @disabled, SpecialSoundId = @sound,
                        IsRecurringYearly = @recur, Notes = @notes
                    WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", entity.Id);
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@date", entity.Date);
                cmd.Parameters.AddWithValue("@type", entity.HolidayType);
                cmd.Parameters.AddWithValue("@disabled", entity.BellsDisabled ? 1 : 0);
                cmd.Parameters.AddWithValue("@sound", entity.SpecialSoundId.HasValue ? entity.SpecialSoundId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@recur", entity.IsRecurringYearly ? 1 : 0);
                cmd.Parameters.AddWithValue("@notes", entity.Notes ?? (object)DBNull.Value);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<bool> DeleteAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM Holidays WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        private static Holiday MapFromReader(SqliteDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = r.GetString(r.GetOrdinal("Name")),
            Date = r.GetString(r.GetOrdinal("Date")),
            HolidayType = r.GetInt32(r.GetOrdinal("HolidayType")),
            BellsDisabled = r.GetInt32(r.GetOrdinal("BellsDisabled")) == 1,
            SpecialSoundId = r.IsDBNull(r.GetOrdinal("SpecialSoundId")) ? null : r.GetInt32(r.GetOrdinal("SpecialSoundId")),
            IsRecurringYearly = r.GetInt32(r.GetOrdinal("IsRecurringYearly")) == 1,
            Notes = r.IsDBNull(r.GetOrdinal("Notes")) ? null : r.GetString(r.GetOrdinal("Notes"))
        };
    }
}
