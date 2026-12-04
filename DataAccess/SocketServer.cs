using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DataAccess
{
    public class SocketServer
    {
        private readonly int _port;
        private Socket? _listenerSocket;
        private Socket? _clientHandler;
        private Thread? _serverThread;
        private bool _isRunning;

        public event Action<long, double>? DataReceived;
        public event Action<string>? StatusChanged;

        public SocketServer(int port = 2000)
        {
            _port = port;
        }

        public void Connect()
        {
            if (_isRunning) return;

            _isRunning = true;
            _serverThread = new Thread(ListenLoop)
            {
                IsBackground = true,
                Name = "ServerSocketListenerThread"
            };
            _serverThread.Start();
        }

        private void ListenLoop()
        {
            try
            {
                var ipEndPoint = new IPEndPoint(IPAddress.Any, _port);
                _listenerSocket = new Socket(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                _listenerSocket.Bind(ipEndPoint);
                _listenerSocket.Listen(10);

                StatusChanged?.Invoke($"Lytter på port {_port} (venter på ESP32)...");

                while (_isRunning)
                {
                    _clientHandler = _listenerSocket.Accept();
                    StatusChanged?.Invoke("Klient forbundet!");
                    Receive();
                    StatusChanged?.Invoke("Klient afbrød. Venter på ny forbindelse...");
                }
            }
            catch (SocketException ex)
            {
                if (_isRunning)
                {
                    StatusChanged?.Invoke($"Socket-fejl: {ex.Message}");
                }
            }
            finally
            {
                _listenerSocket?.Close();
            }
        }

        public void Receive()
        {
            if (_clientHandler == null) return;

            try
            {
                using var stream = new NetworkStream(_clientHandler, ownsSocket: false);
                using var reader = new StreamReader(stream, Encoding.UTF8);

                while (_isRunning && _clientHandler.Connected)
                {
                    string? line = reader.ReadLine();
                    if (line == null) break;

                    string[] values = line.Trim().Split(',');
                    if (values.Length == 2 &&
                        long.TryParse(values[0].Trim(), out long time) &&
                        double.TryParse(values[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double voltage))
                    {
                        DataReceived?.Invoke(time, voltage);
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
        }

        public void Stop()
        {
            _isRunning = false;
            _clientHandler?.Close();
            _listenerSocket?.Close();
        }
    }
}