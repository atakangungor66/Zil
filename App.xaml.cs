using Microsoft.Extensions.DependencyInjection;
using SchoolBellSystem.Business.Services;
using SchoolBellSystem.Data;
using SchoolBellSystem.Data.Repositories;
using SchoolBellSystem.Models;
using SchoolBellSystem.Presentation.ViewModels;
using System;
using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace SchoolBellSystem
{
    public partial class App : System.Windows.Application
    {
        private readonly IServiceProvider _serviceProvider;
        private Forms.NotifyIcon? _notifyIcon;
        private Presentation.Views.MainWindow? _mainWindow;

        public App()
        {
            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();
        }

        private void ConfigureServices(IServiceCollection services)
        {
            // Data
            services.AddSingleton<DatabaseContext>();

            // Repositories
            services.AddSingleton<BellScheduleRepository>();
            services.AddSingleton<BellEventRepository>();
            services.AddSingleton<HolidayRepository>();
            services.AddSingleton<SettingRepository>();
            services.AddSingleton<SoundFileRepository>();

            // Services
            services.AddSingleton<AudioService>();
            services.AddSingleton<LogService>();
            services.AddSingleton<SettingsService>();
            services.AddSingleton<AuthService>();
            services.AddSingleton<BellSchedulerService>();
            services.AddSingleton<BackupService>();
            services.AddSingleton<TimeService>();

            // ViewModels
            services.AddSingleton<DashboardViewModel>();
            services.AddSingleton<ScheduleViewModel>();
            services.AddSingleton<ManualControlViewModel>();
            services.AddSingleton<AudioViewModel>();
            services.AddSingleton<HolidayViewModel>();
            services.AddSingleton<SettingsViewModel>();
            services.AddSingleton<LogViewModel>();
            services.AddSingleton<MainViewModel>();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Shutdown mode
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Setup tray icon
            _notifyIcon = new Forms.NotifyIcon
            {
                Icon = SystemIcons.Application,
                Visible = true,
                Text = "Okul Zil Sistemi"
            };
            
            _notifyIcon.DoubleClick += (s, args) => ShowMainWindow();
            
            var contextMenu = new Forms.ContextMenuStrip();
            contextMenu.Items.Add("Göster", null, (s, args) => ShowMainWindow());
            contextMenu.Items.Add("Çıkış", null, (s, args) => ShutdownApplication());
            _notifyIcon.ContextMenuStrip = contextMenu;

            // Veritabanını başlat
            var db = _serviceProvider.GetRequiredService<DatabaseContext>();
            await db.InitializeAsync();

            // Ana pencereyi göster
            var mainVM = _serviceProvider.GetRequiredService<MainViewModel>();
            _mainWindow = new Presentation.Views.MainWindow
            {
                DataContext = mainVM
            };
            
            _mainWindow.Closing += async (s, args) =>
            {
                var settingsSvc = _serviceProvider.GetRequiredService<SettingsService>();
                string minimizeStr = await settingsSvc.GetValueAsync(SettingKeys.MinimizeToTray, "true");
                bool minimize = minimizeStr.ToLower() == "true";
                
                if (minimize)
                {
                    args.Cancel = true;
                    _mainWindow.Hide();
                }
                else
                {
                    ShutdownApplication();
                }
            };
            
            _mainWindow.Show();

            // Sistemi başlat
            await mainVM.InitializeAsync();
        }

        private void ShowMainWindow()
        {
            if (_mainWindow != null)
            {
                _mainWindow.Show();
                if (_mainWindow.WindowState == WindowState.Minimized)
                    _mainWindow.WindowState = WindowState.Normal;
                _mainWindow.Activate();
            }
        }

        private void ShutdownApplication()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            if (_serviceProvider is IDisposable disposable)
                disposable.Dispose();
            base.OnExit(e);
        }
    }
}
