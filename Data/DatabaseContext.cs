using Microsoft.Data.Sqlite;
using SchoolBellSystem.Models;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SchoolBellSystem.Data
{
    /// <summary>
    /// SQLite veritabanı bağlantı ve şema yönetimi.
    /// Tüm tablo oluşturma, migrasyon ve örnek veri işlemleri burada yapılır.
    /// </summary>
    public class DatabaseContext
    {
        private readonly string _connectionString;
        private static readonly string _dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SchoolBellSystem",
            "school_bell.db");

        public static string DbPath => _dbPath;

        public DatabaseContext()
        {
            // Uygulama veri klasörünü oluştur
            Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);
            _connectionString = $"Data Source={_dbPath};";
        }

        /// <summary>
        /// Yeni bir SQLite bağlantısı döndürür (her çağrıda yeni bağlantı - thread safety için)
        /// </summary>
        public SqliteConnection CreateConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            // WAL modu: Eş zamanlı okuma/yazma performansını artırır
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
            cmd.ExecuteNonQuery();
            return connection;
        }

        /// <summary>
        /// Veritabanını başlatır: Tabloları oluşturur ve örnek verileri ekler
        /// </summary>
        public async Task InitializeAsync()
        {
            await Task.Run(() =>
            {
                using var connection = CreateConnection();
                CreateTables(connection);
                MigrateSchema(connection);
                SeedDefaultData(connection);
            });
        }

        /// <summary>
        /// Mevcut veritabanına yeni sütunları güvenli biçimde ekler (idempotent).
        /// </summary>
        private void MigrateSchema(SqliteConnection connection)
        {
            // BellEvents.DayOfWeek sütunu (v2)
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "ALTER TABLE BellEvents ADD COLUMN DayOfWeek INTEGER DEFAULT 0";
                cmd.ExecuteNonQuery();
            }
            catch { /* sütun zaten varsa hata yut */ }
        }

        private void CreateTables(SqliteConnection connection)
        {
            var sql = @"
                -- =============================================
                -- ZİL PROGRAMLARI TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS BellSchedules (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name        TEXT    NOT NULL,
                    Description TEXT    DEFAULT '',
                    ScheduleType INTEGER DEFAULT 0,
                    IsActive    INTEGER DEFAULT 1,
                    IsDefault   INTEGER DEFAULT 0,
                    ValidDays   INTEGER DEFAULT 31,
                    CreatedAt   TEXT    DEFAULT (datetime('now', 'localtime')),
                    UpdatedAt   TEXT    DEFAULT (datetime('now', 'localtime'))
                );

                -- =============================================
                -- ZİL OLAYLARI TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS BellEvents (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    ScheduleId    INTEGER NOT NULL REFERENCES BellSchedules(Id) ON DELETE CASCADE,
                    Name          TEXT    NOT NULL,
                    BellTime      TEXT    NOT NULL,  -- HH:MM:SS formatında
                    EventType     INTEGER DEFAULT 0,
                    SoundFileId   INTEGER REFERENCES SoundFiles(Id) ON DELETE SET NULL,
                    DurationSeconds INTEGER DEFAULT 5,
                    IsEnabled     INTEGER DEFAULT 1,
                    OrderIndex    INTEGER DEFAULT 0,
                    Notes         TEXT    DEFAULT NULL,
                    DayOfWeek     INTEGER DEFAULT 0
                );

                -- =============================================
                -- SES DOSYALARI TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS SoundFiles (
                    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name            TEXT    NOT NULL,
                    FilePath        TEXT    NOT NULL,
                    FileType        TEXT    DEFAULT 'mp3',
                    FileSizeBytes   INTEGER DEFAULT 0,
                    DurationSeconds INTEGER DEFAULT 0,
                    IsDefault       INTEGER DEFAULT 0,
                    Category        INTEGER DEFAULT 0,
                    AddedAt         TEXT    DEFAULT (datetime('now', 'localtime'))
                );

                -- =============================================
                -- AYARLAR TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS Settings (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Key         TEXT    NOT NULL UNIQUE,
                    Value       TEXT    DEFAULT '',
                    Category    TEXT    DEFAULT 'General',
                    Description TEXT    DEFAULT '',
                    UpdatedAt   TEXT    DEFAULT (datetime('now', 'localtime'))
                );

                -- =============================================
                -- RESMİ TATİLLER VE ÖZEL GÜNLER TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS Holidays (
                    Id               INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name             TEXT    NOT NULL,
                    Date             TEXT    NOT NULL,
                    HolidayType      INTEGER DEFAULT 0,
                    BellsDisabled    INTEGER DEFAULT 1,
                    SpecialSoundId   INTEGER REFERENCES SoundFiles(Id) ON DELETE SET NULL,
                    IsRecurringYearly INTEGER DEFAULT 0,
                    Notes            TEXT    DEFAULT NULL
                );

                -- =============================================
                -- LOG TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS Logs (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp   TEXT    NOT NULL DEFAULT (datetime('now', 'localtime')),
                    Level       INTEGER DEFAULT 1,
                    Category    TEXT    DEFAULT 'System',
                    Message     TEXT    NOT NULL,
                    Details     TEXT    DEFAULT NULL,
                    Source      TEXT    DEFAULT NULL
                );

                -- Log tablosu için indeks (tarih sorgularını hızlandırır)
                CREATE INDEX IF NOT EXISTS idx_logs_timestamp ON Logs(Timestamp DESC);
                CREATE INDEX IF NOT EXISTS idx_logs_level ON Logs(Level);

                -- =============================================
                -- KULLANICILAR TABLOSU
                -- =============================================
                CREATE TABLE IF NOT EXISTS Users (
                    Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username      TEXT    NOT NULL UNIQUE,
                    PasswordHash  TEXT    NOT NULL,
                    FullName      TEXT    DEFAULT '',
                    Role          INTEGER DEFAULT 0,
                    IsActive      INTEGER DEFAULT 1,
                    CreatedAt     TEXT    DEFAULT (datetime('now', 'localtime')),
                    LastLoginAt   TEXT    DEFAULT NULL
                );
            ";

            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        private void SeedDefaultData(SqliteConnection connection)
        {
            // Daha önce seed yapıldıysa tekrar yapma
            using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(*) FROM Settings WHERE Key = 'school_name'";
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count > 0) return;

            // =============================================
            // VARSAYILAN AYARLAR
            // =============================================
            var defaultSettings = new[]
            {
                ("school_name", "Örnek İlköğretim Okulu", "General", "Okul adı"),
                ("start_with_windows", "false", "General", "Windows başlangıcında otomatik aç"),
                ("minimize_to_tray", "true", "General", "Kapat butonunda sistem tepsisine küçült"),
                ("show_notifications", "true", "General", "Zil çalınca bildirim göster"),
                ("language", "tr-TR", "General", "Uygulama dili"),
                ("master_volume", "80", "Audio", "Ana ses seviyesi (0-100)"),
                ("sound_enabled", "true", "Audio", "Ses sistemi etkin mi"),
                ("default_sound_id", "0", "Audio", "Varsayılan zil sesi ID"),
                ("start_sound_id", "0", "Audio", "Ders başlangıç sesi ID"),
                ("end_sound_id", "0", "Audio", "Ders bitiş sesi ID"),
                ("admin_enabled", "true", "Security", "Yönetici şifresi etkin mi"),
                ("admin_password_hash", HashPassword("1234"), "Security", "Yönetici şifre hash"),
                ("active_schedule_id", "1", "Schedule", "Aktif zil programı ID"),
                ("auto_sync_time", "true", "Schedule", "Otomatik saat senkronizasyonu"),
                ("log_retention_days", "30", "Log", "Log saklama süresi (gün)"),
                ("log_level", "1", "Log", "Minimum log seviyesi (0=Debug, 1=Info, 2=Warning, 3=Error)"),
            };

            using var tx = connection.BeginTransaction();
            try
            {
                foreach (var (key, value, category, desc) in defaultSettings)
                {
                    using var cmd = connection.CreateCommand();
                    cmd.CommandText = @"
                        INSERT OR IGNORE INTO Settings (Key, Value, Category, Description)
                        VALUES (@key, @value, @cat, @desc)";
                    cmd.Parameters.AddWithValue("@key", key);
                    cmd.Parameters.AddWithValue("@value", value);
                    cmd.Parameters.AddWithValue("@cat", category);
                    cmd.Parameters.AddWithValue("@desc", desc);
                    cmd.ExecuteNonQuery();
                }

                // =============================================
                // VARSAYILAN KULLANICI (admin / 1234)
                // =============================================
                using var userCmd = connection.CreateCommand();
                userCmd.CommandText = @"
                    INSERT OR IGNORE INTO Users (Username, PasswordHash, FullName, Role)
                    VALUES ('admin', @hash, 'Sistem Yöneticisi', 2)";
                userCmd.Parameters.AddWithValue("@hash", HashPassword("1234"));
                userCmd.ExecuteNonQuery();

                // =============================================
                // ÖRNEK ZİL PROGRAMI - Normal Öğretim
                // =============================================
                using var schedCmd = connection.CreateCommand();
                schedCmd.CommandText = @"
                    INSERT INTO BellSchedules (Name, Description, ScheduleType, IsActive, IsDefault, ValidDays)
                    VALUES ('Normal Öğretim', '5 günlük normal öğretim planı', 0, 1, 1, 31)";
                schedCmd.ExecuteNonQuery();
                long scheduleId;
                using (var idCmd = connection.CreateCommand())
                {
                    idCmd.CommandText = "SELECT last_insert_rowid()";
                    scheduleId = (long)idCmd.ExecuteScalar()!;
                }

                // Normal öğretim ders saatleri (Türkiye standart saatler)
                var bellEvents = new[]
                {
                    ("Okul Açılışı",          "08:00:00", 5, 0),
                    ("1. Ders Başlangıcı",    "08:05:00", 0, 0),
                    ("1. Ders Bitişi",        "08:40:00", 1, 1),
                    ("2. Ders Başlangıcı",    "08:50:00", 2, 2),
                    ("2. Ders Bitişi",        "09:25:00", 1, 3),
                    ("3. Ders Başlangıcı",    "09:35:00", 2, 4),
                    ("3. Ders Bitişi",        "10:10:00", 1, 5),
                    ("4. Ders Başlangıcı",    "10:20:00", 2, 6),
                    ("4. Ders Bitişi",        "10:55:00", 1, 7),
                    ("5. Ders Başlangıcı",    "11:05:00", 2, 8),
                    ("5. Ders Bitişi",        "11:40:00", 1, 9),
                    ("6. Ders Başlangıcı",    "11:50:00", 2, 10),
                    ("6. Ders Bitişi / Öğle Arası", "12:25:00", 3, 11),
                    ("7. Ders Başlangıcı",    "13:10:00", 4, 12),
                    ("7. Ders Bitişi",        "13:45:00", 1, 13),
                    ("8. Ders Başlangıcı",    "13:55:00", 2, 14),
                    ("8. Ders Bitişi / Okul Kapanışı", "14:30:00", 6, 15),
                };

                foreach (var (name, time, evtType, order) in bellEvents)
                {
                    using var evtCmd = connection.CreateCommand();
                    evtCmd.CommandText = @"
                        INSERT INTO BellEvents (ScheduleId, Name, BellTime, EventType, DurationSeconds, IsEnabled, OrderIndex)
                        VALUES (@sid, @name, @time, @type, 5, 1, @order)";
                    evtCmd.Parameters.AddWithValue("@sid", scheduleId);
                    evtCmd.Parameters.AddWithValue("@name", name);
                    evtCmd.Parameters.AddWithValue("@time", time);
                    evtCmd.Parameters.AddWithValue("@type", evtType);
                    evtCmd.Parameters.AddWithValue("@order", order);
                    evtCmd.ExecuteNonQuery();
                }

                // =============================================
                // İKİLİ ÖĞRETİM PLANI (Sabah grubu)
                // =============================================
                using var sched2Cmd = connection.CreateCommand();
                sched2Cmd.CommandText = @"
                    INSERT INTO BellSchedules (Name, Description, ScheduleType, IsActive, IsDefault, ValidDays)
                    VALUES ('İkili Öğretim (Sabah)', 'Sabah grubunun programı', 1, 1, 0, 31)";
                sched2Cmd.ExecuteNonQuery();
                long schedule2Id;
                using (var idCmd2 = connection.CreateCommand())
                {
                    idCmd2.CommandText = "SELECT last_insert_rowid()";
                    schedule2Id = (long)idCmd2.ExecuteScalar()!;
                }

                var morningEvents = new[]
                {
                    ("Sabah Açılışı",         "07:00:00", 5, 0),
                    ("1. Ders Başlangıcı",    "07:05:00", 0, 1),
                    ("1. Ders Bitişi",        "07:40:00", 1, 2),
                    ("2. Ders Başlangıcı",    "07:50:00", 2, 3),
                    ("2. Ders Bitişi",        "08:25:00", 1, 4),
                    ("3. Ders Başlangıcı",    "08:35:00", 2, 5),
                    ("3. Ders Bitişi",        "09:10:00", 1, 6),
                    ("4. Ders Başlangıcı",    "09:20:00", 2, 7),
                    ("4. Ders Bitişi",        "09:55:00", 1, 8),
                    ("5. Ders Başlangıcı",    "10:05:00", 2, 9),
                    ("5. Ders Bitişi",        "10:40:00", 1, 10),
                    ("6. Ders Başlangıcı",    "10:50:00", 2, 11),
                    ("6. Ders Bitişi / Kapanış", "11:25:00", 6, 12),
                };

                foreach (var (name, time, evtType, order) in morningEvents)
                {
                    using var evtCmd = connection.CreateCommand();
                    evtCmd.CommandText = @"
                        INSERT INTO BellEvents (ScheduleId, Name, BellTime, EventType, DurationSeconds, IsEnabled, OrderIndex)
                        VALUES (@sid, @name, @time, @type, 5, 1, @order)";
                    evtCmd.Parameters.AddWithValue("@sid", schedule2Id);
                    evtCmd.Parameters.AddWithValue("@name", name);
                    evtCmd.Parameters.AddWithValue("@time", time);
                    evtCmd.Parameters.AddWithValue("@type", evtType);
                    evtCmd.Parameters.AddWithValue("@order", order);
                    evtCmd.ExecuteNonQuery();
                }

                // =============================================
                // ÖRNEK RESMİ TATİLLER (2025)
                // =============================================
                var holidays = new[]
                {
                    ("Yılbaşı",                      "2025-01-01", 0, true),
                    ("23 Nisan Ulusal Egemenlik",    "2025-04-23", 1, true),
                    ("1 Mayıs İşçi Bayramı",         "2025-05-01", 0, true),
                    ("19 Mayıs Atatürk'ü Anma",      "2025-05-19", 1, true),
                    ("30 Ağustos Zafer Bayramı",      "2025-08-30", 1, true),
                    ("29 Ekim Cumhuriyet Bayramı",    "2025-10-29", 1, true),
                };

                foreach (var (name, date, type, bellsOff) in holidays)
                {
                    using var holCmd = connection.CreateCommand();
                    holCmd.CommandText = @"
                        INSERT INTO Holidays (Name, Date, HolidayType, BellsDisabled, IsRecurringYearly)
                        VALUES (@name, @date, @type, @bellsOff, 1)";
                    holCmd.Parameters.AddWithValue("@name", name);
                    holCmd.Parameters.AddWithValue("@date", date);
                    holCmd.Parameters.AddWithValue("@type", type);
                    holCmd.Parameters.AddWithValue("@bellsOff", bellsOff ? 1 : 0);
                    holCmd.ExecuteNonQuery();
                }

                // İlk log kaydı
                using var logCmd = connection.CreateCommand();
                logCmd.CommandText = @"
                    INSERT INTO Logs (Level, Category, Message, Source)
                    VALUES (1, 'System', 'Veritabanı başarıyla oluşturuldu ve örnek veriler yüklendi.', 'DatabaseContext')";
                logCmd.ExecuteNonQuery();

                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        /// <summary>SHA-256 ile şifre hashler</summary>
        public static string HashPassword(string password)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes).ToLower();
        }

        /// <summary>Şifre doğrulaması</summary>
        public static bool VerifyPassword(string password, string hash)
        {
            return HashPassword(password) == hash;
        }
    }
}
