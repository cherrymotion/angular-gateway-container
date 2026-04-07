using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CoherentGateway.Gateway.Services
{
    public static class TclClient
    {
        public static async Task<string> SendCommandAsync(string host, int port, string command, CancellationToken ct)
        {
            using var client = new TcpClient();

            try
            {
                await client.ConnectAsync(host, port, ct);
                using var stream = client.GetStream();
                using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                using var reader = new StreamReader(stream, Encoding.UTF8);

                await writer.WriteLineAsync(command);
                var response = await reader.ReadLineAsync();

                if (response == null)
                {
                    throw new TclCommunicationException("No response received from server.");
                }

                return response;
            }
            catch (Exception ex) when (ex is SocketException || ex is IOException)
            {
                throw new TclCommunicationException("Error communicating with server.", ex);
            }
        }
    }

    public class TclCommunicationException : Exception
    {
        public TclCommunicationException(string message) : base(message) { }

        public TclCommunicationException(string message, Exception innerException) : base(message, innerException) { }
    }
}