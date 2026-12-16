using System;
using System.Diagnostics;
using System.Management;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BlockCocCocWorker
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private ManagementEventWatcher? _watcher;
        private CancellationToken _stoppingToken;

        public Worker(ILogger<Worker> logger)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _stoppingToken = stoppingToken;

            try
            {
                var query = new WqlEventQuery("SELECT * FROM Win32_ProcessStartTrace");
                _watcher = new ManagementEventWatcher(query);
                _watcher.EventArrived += OnProcessStarted;
                _watcher.Start();

                _logger.LogInformation("Process watcher started.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start process watcher.");
            }

            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown.
            }
        }

        private async void OnProcessStarted(object sender, EventArrivedEventArgs e)
        {
            try
            {
                int pid = Convert.ToInt32(e.NewEvent.Properties["ProcessID"].Value);
                await Task.Delay(300, _stoppingToken);

                using var process = Process.GetProcessById(pid);
                string? exePath = process.MainModule?.FileName;
                if (string.IsNullOrEmpty(exePath))
                    return;

                if (!IsBlockedPublisher(exePath))
                    return;

                process.Kill(true);
                _logger.LogWarning("Blocked browser: {path}", exePath);
            }
            catch (OperationCanceledException)
            {
            }
            catch (ArgumentException)
            {
                // The process exited before it could be inspected.
            }
            catch (InvalidOperationException)
            {
                // The process exited or its handle is no longer available.
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                _logger.LogDebug(ex, "Unable to inspect or terminate a started process.");
            }
        }

        private bool IsBlockedPublisher(string exePath)
        {
            try
            {
#pragma warning disable SYSLIB0057 // This overload reads Authenticode-signing certificates from an executable.
                using var x509 = X509Certificate.CreateFromSignedFile(exePath);
#pragma warning restore SYSLIB0057
                var subject = x509.Subject;

                return subject.Contains("Mozilla", StringComparison.OrdinalIgnoreCase) ||
                       subject.Contains("Opera", StringComparison.OrdinalIgnoreCase) ||
                       subject.Contains("Coc Coc", StringComparison.OrdinalIgnoreCase) ||
                       subject.Contains("Brave", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public override Task StopAsync(CancellationToken cancellationToken)
        {
            if (_watcher != null)
                _watcher.EventArrived -= OnProcessStarted;
            _watcher?.Stop();
            _watcher?.Dispose();
            _watcher = null;
            _logger.LogInformation("Worker stopped.");
            return base.StopAsync(cancellationToken);
        }
    }
}
