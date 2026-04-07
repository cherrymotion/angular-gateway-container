using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.IO;
using System.Globalization;

namespace CoherentGateway.Gateway.Services
{
    public class TclStubService : BackgroundService
    {
        private readonly ILogger<TclStubService> _logger;
        private readonly IConfiguration _configuration;
        private readonly object _lock = new object();

        private float _pulseEnergy = 10.0f;
        private float _voltage = 200.0f;
        private float _temperature = 35.0f;

        public TclStubService(ILogger<TclStubService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_configuration.GetValue<bool>("EnableStub"))
            {
                _logger.LogInformation("TclStubService is disabled.");
                return;
            }

            var listener = new TcpListener(IPAddress.Loopback, 4000);
            listener.Start();
            _logger.LogInformation("TclStubService started on 127.0.0.1:4000");

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    var client = await listener.AcceptTcpClientAsync(stoppingToken);
                    _ = HandleClientAsync(client, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Graceful shutdown
            }
            finally
            {
                listener.Stop();
                _logger.LogInformation("TclStubService stopped.");
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken stoppingToken)
        {
            using (client)
            {
                var stream = client.GetStream();
                var reader = new StreamReader(stream, Encoding.UTF8);
                var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                try
                {
                    while (!stoppingToken.IsCancellationRequested)
                    {
                        var line = await reader.ReadLineAsync();
                        if (line == null) break;

                        _logger.LogInformation("Received command: {Command}", line);
                        var response = ProcessCommand(line);
                        await writer.WriteLineAsync(response);
                    }
                }
                catch (IOException ioEx)
                {
                    _logger.LogError(ioEx, "I/O error while handling client. This may occur if the client disconnects abruptly.");
                }
                catch (SocketException sockEx)
                {
                    _logger.LogError(sockEx, "Socket error while handling client. Ensure the client is properly configured.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error while handling client.");
                }
                finally
                {
                    _logger.LogInformation("Client disconnected.");
                }
            }
        }

        private string ProcessCommand(string command)
        {
            var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return "error unknown command";

            var cmd = parts[0].ToUpperInvariant();
            switch (cmd)
            {
                case "SET":
                    if (parts.Length == 3 && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                    {
                        lock (_lock)
                        {
                            switch (parts[1].ToUpperInvariant())
                            {
                                case "PULSEENERGY":
                                    _pulseEnergy = value;
                                    break;
                                case "VOLTAGE":
                                    _voltage = value;
                                    break;
                                case "TEMPERATURE":
                                    _temperature = value;
                                    break;
                                default:
                                    return "error unknown command";
                            }
                        }
                        return "ack OK";
                    }
                    return "error invalid value";

                case "GET":
                    lock (_lock)
                    {
                        return parts[1].ToUpperInvariant() switch
                        {
                            "PULSEENERGY" => $"PulseEnergy {_pulseEnergy}",
                            "VOLTAGE" => $"Voltage {_voltage}",
                            "TEMPERATURE" => $"Temperature {_temperature}",
                            _ => "error unknown command"
                        };
                    }

                default:
                    return "error unknown command";
            }
        }
    }
}