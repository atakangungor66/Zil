using Microsoft.Win32;

namespace SchoolBellSystem.Helpers
{
    /// <summary>
    /// Windows başlangıç kayıt defteri yöneticisi
    /// </summary>
    public static class StartupHelper
    {
        private const string AppName = "SchoolBellSystem";
        private const string RunKey  = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>
        /// Uygulamayı Windows başlangıcına ekler
        /// </summary>
        public static void EnableStartup()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                key?.SetValue(AppName, $"\"{Environment.ProcessPath}\" --minimized");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Startup kaydı hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Uygulamayı Windows başlangıcından kaldırır
        /// </summary>
        public static void DisableStartup()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                key?.DeleteValue(AppName, throwOnMissingValue: false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Startup kaldırma hatası: {ex.Message}");
            }
        }

        /// <summary>
        /// Başlangıç kayıtlı mı kontrol eder
        /// </summary>
        public static bool IsStartupEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return key?.GetValue(AppName) != null;
            }
            catch { return false; }
        }
    }
}
