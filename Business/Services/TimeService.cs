using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using SchoolBellSystem.Models;

namespace SchoolBellSystem.Business.Services
{
    public class TimeService : IDisposable
    {
        private readonly SettingsService _settings;
        private readonly LogService _log;
        private TimeSpan _offset = TimeSpan.Zero;
        private System.Threading.Timer? _syncTimer;
        private bool _isDisposed;

        public DateTime Now => DateTime.Now + _offset;
        public DateTime Today => Now.Date;
        public TimeSpan Offset => _offset;

        public TimeService(SettingsService settings, LogService log)
        {
            _settings = settings;
            _log = log;

            // Start periodic sync (every 1 hour, first run after 2 seconds)
            _syncTimer = new System.Threading.Timer(async _ => await SyncTimeAsync(), null, 2000, 3600000);
        }

        public async Task SyncTimeAsync()
        {
            try
            {
                var autoSync = await _settings.GetValueAsync(SettingKeys.AutoSyncTime, "true");
                if (autoSync != "true")
                {
                    _offset = TimeSpan.Zero;
                    return;
                }

                // Run NTP network request in a background task to prevent blocking the UI/Scheduler
                var ntpTime = await Task.Run(() => GetNtpTime("pool.ntp.org"));
                if (ntpTime.HasValue)
                {
                    var localTimeNow = DateTime.Now;
                    _offset = ntpTime.Value - localTimeNow;
                    await _log.InfoAsync($"NTP saat senkronizasyonu başarılı. Sunucu Saati: {ntpTime.Value:HH:mm:ss}, Fark: {_offset.TotalSeconds:F2} sn", "TimeSync");
                }
            }
            catch (Exception ex)
            {
                await _log.WarningAsync($"NTP saat senkronizasyonu başarısız (Yerel saat kullanılacak): {ex.Message}", "TimeSync");
            }
        }

        private static DateTime? GetNtpTime(string ntpServer)
        {
            try
            {
                var ntpData = new byte[48];
                ntpData[0] = 0x1B; // LI = 0 (no warning), VN = 3 (IPv4 only), Mode = 3 (Client)

                var addresses = Dns.GetHostAddresses(ntpServer);
                if (addresses.Length == 0) return null;

                var ipEndPoint = new IPEndPoint(addresses[0], 123);
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Connect(ipEndPoint);
                    socket.ReceiveTimeout = 3000; // 3 seconds timeout
                    socket.Send(ntpData);
                    socket.Receive(ntpData);
                }

                const byte serverReplyTime = 40;
                ulong intPart = BitConverter.ToUInt32(ntpData, serverReplyTime);
                ulong fractPart = BitConverter.ToUInt32(ntpData, serverReplyTime + 4);

                intPart = SwapEndianness(intPart);
                fractPart = SwapEndianness(fractPart);

                var milliseconds = (intPart * 1000) + ((fractPart * 1000) / 0x100000000L);
                var networkDateTime = (new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)).AddMilliseconds((long)milliseconds);

                return networkDateTime.ToLocalTime();
            }
            catch
            {
                return null;
            }
        }

        private static uint SwapEndianness(ulong x)
        {
            return (uint)(((x & 0x000000ff) << 24) +
                           ((x & 0x0000ff00) << 8) +
                           ((x & 0x00ff0000) >> 8) +
                           ((x & 0xff000000) >> 24));
        }

        public void Dispose()
        {
            if (!_isDisposed)
            {
                _syncTimer?.Dispose();
                _isDisposed = true;
                GC.SuppressFinalize(this);
            }
        }
    }
}
