using System;
using System.Diagnostics;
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

        public Worker(ILogger<Worker> logger)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Process sweep started. Processes will be checked every five minutes.");
            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    SweepProcesses();
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown.
            }
        }

        private void SweepProcesses()
        {
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        string? exePath = process.MainModule?.FileName;
                        if (string.IsNullOrEmpty(exePath) || !IsBlockedPublisher(exePath))
                            continue;

                        process.Kill(true);
                        _logger.LogWarning("Blocked browser: {path}", exePath);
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
                        _logger.LogDebug(ex, "Unable to inspect or terminate a process.");
                    }
                }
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
    }
}
