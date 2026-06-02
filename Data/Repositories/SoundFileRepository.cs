using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SchoolBellSystem.Data.Repositories
{
    public class SoundFileRepository : IRepository<SoundFile>
    {
        private readonly DatabaseContext _db;

        public SoundFileRepository(DatabaseContext db) => _db = db;

        public async Task<SoundFile?> GetByIdAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM SoundFiles WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using var reader = cmd.ExecuteReader();
                return reader.Read() ? MapFromReader(reader) : null;
            });
        }

        public async Task<IEnumerable<SoundFile>> GetAllAsync()
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM SoundFiles ORDER BY Name ASC";
                using var reader = cmd.ExecuteReader();
                var list = new List<SoundFile>();
                while (reader.Read()) list.Add(MapFromReader(reader));
                return list;
            });
        }

        public async Task<int> InsertAsync(SoundFile entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO SoundFiles (Name, FilePath, FileType, FileSizeBytes, DurationSeconds, IsDefault, Category, AddedAt)
                    VALUES (@name, @path, @type, @size, @dur, @def, @cat, datetime('now', 'localtime'));
                    SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@path", entity.FilePath);
                cmd.Parameters.AddWithValue("@type", entity.FileType);
                cmd.Parameters.AddWithValue("@size", entity.FileSizeBytes);
                cmd.Parameters.AddWithValue("@dur", entity.DurationSeconds);
                cmd.Parameters.AddWithValue("@def", entity.IsDefault ? 1 : 0);
                cmd.Parameters.AddWithValue("@cat", entity.Category);
                return Convert.ToInt32(cmd.ExecuteScalar());
            });
        }

        public async Task<bool> UpdateAsync(SoundFile entity)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    UPDATE SoundFiles SET
                        Name = @name, FilePath = @path, FileType = @type,
                        FileSizeBytes = @size, DurationSeconds = @dur,
                        IsDefault = @def, Category = @cat
                    WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", entity.Id);
                cmd.Parameters.AddWithValue("@name", entity.Name);
                cmd.Parameters.AddWithValue("@path", entity.FilePath);
                cmd.Parameters.AddWithValue("@type", entity.FileType);
                cmd.Parameters.AddWithValue("@size", entity.FileSizeBytes);
                cmd.Parameters.AddWithValue("@dur", entity.DurationSeconds);
                cmd.Parameters.AddWithValue("@def", entity.IsDefault ? 1 : 0);
                cmd.Parameters.AddWithValue("@cat", entity.Category);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        public async Task<bool> DeleteAsync(int id)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM SoundFiles WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteNonQuery() > 0;
            });
        }

        private static SoundFile MapFromReader(SqliteDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = r.GetString(r.GetOrdinal("Name")),
            FilePath = r.GetString(r.GetOrdinal("FilePath")),
            FileType = r.IsDBNull(r.GetOrdinal("FileType")) ? "mp3" : r.GetString(r.GetOrdinal("FileType")),
            FileSizeBytes = r.IsDBNull(r.GetOrdinal("FileSizeBytes")) ? 0 : r.GetInt64(r.GetOrdinal("FileSizeBytes")),
            DurationSeconds = r.IsDBNull(r.GetOrdinal("DurationSeconds")) ? 0 : r.GetInt32(r.GetOrdinal("DurationSeconds")),
            IsDefault = r.IsDBNull(r.GetOrdinal("IsDefault")) ? false : r.GetInt32(r.GetOrdinal("IsDefault")) == 1,
            Category = r.IsDBNull(r.GetOrdinal("Category")) ? 0 : r.GetInt32(r.GetOrdinal("Category")),
            AddedAt = DateTime.Parse(r.GetString(r.GetOrdinal("AddedAt")))
        };
    }
}
