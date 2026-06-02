using SchoolBellSystem.Models;
using System;
using System.Threading.Tasks;

namespace SchoolBellSystem.Business.Services
{
    public class AuthService
    {
        private readonly Data.DatabaseContext _db;
        private User? _currentUser;

        public User? CurrentUser => _currentUser;
        public bool IsLoggedIn => _currentUser != null;

        public AuthService(Data.DatabaseContext db) => _db = db;

        public async Task<bool> LoginAsync(string username, string password)
        {
            return await Task.Run(() =>
            {
                using var conn = _db.CreateConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT * FROM Users WHERE Username = @user AND IsActive = 1";
                cmd.Parameters.AddWithValue("@user", username);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    string hash = reader.GetString(reader.GetOrdinal("PasswordHash"));
                    if (Data.DatabaseContext.VerifyPassword(password, hash))
                    {
                        _currentUser = new User
                        {
                            Id = reader.GetInt32(reader.GetOrdinal("Id")),
                            Username = reader.GetString(reader.GetOrdinal("Username")),
                            FullName = reader.GetString(reader.GetOrdinal("FullName")),
                            Role = reader.GetInt32(reader.GetOrdinal("Role")),
                            IsActive = true
                        };

                        using var updateCmd = conn.CreateCommand();
                        updateCmd.CommandText = "UPDATE Users SET LastLoginAt = datetime('now', 'localtime') WHERE Id = @id";
                        updateCmd.Parameters.AddWithValue("@id", _currentUser.Id);
                        updateCmd.ExecuteNonQuery();

                        return true;
                    }
                }
                return false;
            });
        }

        public void Logout()
        {
            _currentUser = null;
        }
    }
}
