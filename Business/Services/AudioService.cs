using NAudio.Wave;
using SchoolBellSystem.Models;
using System.IO;

namespace SchoolBellSystem.Business.Services
{
    /// <summary>
    /// Ses oynatma servisi.
    /// NAudio kütüphanesi kullanarak MP3 ve WAV dosyalarını çalar.
    /// Thread-safe ve çift çalma korumalıdır.
    /// </summary>
    public class AudioService : IDisposable
    {
        private WaveOutEvent? _waveOut;
        private AudioFileReader? _audioReader;
        private readonly object _lock = new();
        private bool _isPlaying = false;
        private float _volume = 0.8f; // 0.0 - 1.0
        private bool _disposed = false;

        // Oynatma tamamlandığında tetiklenir
        public event EventHandler<string>? PlaybackCompleted;
        public event EventHandler<string>? PlaybackError;

        public bool IsPlaying => _isPlaying;
        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Math.Clamp(value, 0f, 1f);
                lock (_lock)
                {
                    if (_waveOut != null)
                        _waveOut.Volume = _volume;
                }
            }
        }

        /// <summary>
        /// Verilen dosya yolundaki ses dosyasını çalar.
        /// Zaten çalıyorsa önce durdurur.
        /// </summary>
        public async Task PlayAsync(string filePath, int? durationSeconds = null)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException($"Ses dosyası bulunamadı: {filePath}");

            await Task.Run(() =>
            {
                lock (_lock)
                {
                    // Önceki oynatmayı durdur
                    StopInternal();

                    try
                    {
                        _audioReader = new AudioFileReader(filePath)
                        {
                            Volume = _volume
                        };
                        _waveOut = new WaveOutEvent();
                        _waveOut.Init(_audioReader);
                        _waveOut.PlaybackStopped += OnPlaybackStopped;
                        _waveOut.Volume = _volume;
                        _isPlaying = true;
                        _waveOut.Play();
                    }
                    catch (Exception ex)
                    {
                        _isPlaying = false;
                        PlaybackError?.Invoke(this, $"Ses çalarken hata: {ex.Message}");
                    }
                }
            });

            // Süre sınırı varsa belirtilen süre sonra durdur
            if (durationSeconds.HasValue && durationSeconds.Value > 0)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(durationSeconds.Value * 1000);
                    Stop();
                });
            }
        }

        /// <summary>
        /// SoundFile modeli kullanarak ses çalar
        /// </summary>
        public async Task PlaySoundFileAsync(SoundFile soundFile)
        {
            if (soundFile == null) throw new ArgumentNullException(nameof(soundFile));
            await PlayAsync(soundFile.FilePath, soundFile.DurationSeconds > 0 ? soundFile.DurationSeconds : null);
        }

        /// <summary>
        /// Mevcut oynatmayı durdurur
        /// </summary>
        public void Stop()
        {
            lock (_lock)
            {
                StopInternal();
            }
        }

        private void StopInternal()
        {
            try
            {
                if (_waveOut != null)
                {
                    _waveOut.PlaybackStopped -= OnPlaybackStopped;
                    if (_waveOut.PlaybackState == PlaybackState.Playing)
                        _waveOut.Stop();
                    _waveOut.Dispose();
                    _waveOut = null;
                }
                _audioReader?.Dispose();
                _audioReader = null;
                _isPlaying = false;
            }
            catch { /* Durdurma hatalarını sessizce geç */ }
        }

        private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            _isPlaying = false;
            if (e.Exception != null)
                PlaybackError?.Invoke(this, e.Exception.Message);
            else
                PlaybackCompleted?.Invoke(this, "Oynatma tamamlandı");
        }

        /// <summary>
        /// Ses dosyasının süresini saniye cinsinden döndürür
        /// </summary>
        public static int GetDurationSeconds(string filePath)
        {
            try
            {
                using var reader = new AudioFileReader(filePath);
                return (int)reader.TotalTime.TotalSeconds;
            }
            catch { return 0; }
        }

        /// <summary>
        /// Ses dosyasının geçerli bir format olup olmadığını kontrol eder
        /// </summary>
        public static bool IsValidSoundFile(string filePath)
        {
            if (!File.Exists(filePath)) return false;
            var ext = Path.GetExtension(filePath).ToLower();
            return ext is ".mp3" or ".wav" or ".aiff" or ".ogg";
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                Stop();
                _disposed = true;
                GC.SuppressFinalize(this);
            }
        }
    }
}
