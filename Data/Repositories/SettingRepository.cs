using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SchoolBellSystem.Data.Repositories
{
    public class SettingRepository : IRepository<Setting>
    {
        private readonly DatabaseContext _db;

        public SettingRepository(DatabaseContext db) => _db = db;

        public async Task<Setting?> GetByIdAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Settings WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<Setting?> GetByKeyAsync(string key)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Settings WHERE Key = @key";
                cmd.Parameters.AddWithValue("@key", key);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<string> GetValueAsync(string key, string defaultValue = "")
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT Value FROM Settings WHERE Key = @key";
                cmd.Parameters.AddWithValue("@key", key);
                var val = cmd.ExecuteScalar();
                return val != null ? val.ToString()! : defaultValue;
            });
        }

        public async Task<bool> SetValueAsync(string key, string value)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO Settings (Key, Value, Category, Description, UpdatedAt)
                    VALUES (@key, @value, 'General', '', datetime('now', 'localtime'))
                    ON CONFLICT(Key) DO UPDATE SET 
                        Value = @value,
                        UpdatedAt = datetime('now', 'localtime')";
                cmd.Parameters.AddWithValue("@key", key);
                cmd.Parameters.AddWithValue("@value", value);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<IEnumerable<Setting>> GetAllAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Settings";
                using var reader = cmd.ExecuteReader();
                var list = new List<Setting>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<int> InsertAsync(Setting entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO Settings (Key, Value, Category, Description, UpdatedAt)
                    VALUES (@key, @value, @cat, @desc, datetime('now', 'localtime'));
                    SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@key", entity.Key);
                cmd.Parameters.AddWithValue("@value", entity.Value);
                cmd.Parameters.AddWithValue("@cat", entity.Category);
                cmd.Parameters.AddWithValue("@desc", entity.Description);
                return Convert.ToInt32(cmd.ExecuteScalar());
            });
        }

        public async Task<bool> UpdateAsync(Setting entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE Settings SET
                        Value = @value, Category = @cat, Description = @desc,
                        UpdatedAt = datetime('now', 'localtime')
                    WHERE Key = @key";
                cmd.Parameters.AddWithValue("@key", entity.Key);
                cmd.Parameters.AddWithValue("@value", entity.Value);
                cmd.Parameters.AddWithValue("@cat", entity.Category);
                cmd.Parameters.AddWithValue("@desc", entity.Description);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<bool> DeleteAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM Settings WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        private static Setting MapFromReader(SqliteDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Key = r.GetString(r.GetOrdinal("Key")),
            Value = r.IsDBNull(r.GetOrdinal("Value")) ? "" : r.GetString(r.GetOrdinal("Value")),
            Category = r.IsDBNull(r.GetOrdinal("Category")) ? "General" : r.GetString(r.GetOrdinal("Category")),
            Description = r.IsDBNull(r.GetOrdinal("Description")) ? "" : r.GetString(r.GetOrdinal("Description")),
            UpdatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("UpdatedAt")))
        };
    }
}
