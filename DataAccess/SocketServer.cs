using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DataAccess
{
    public class SocketServer
    {
        private Socket? _listenerSocket; // Socket til at lytte efter indkommende klientforbindelser
        private Socket? _clientHandler; // Socket til at håndtere den forbundne klient
        private Thread? _serverThread; // Baggrundstråd til at lytte efter klientforbindelser
        private bool _isRunning; // Flag til at indikere, om serveren kører

        public event Action<long, double> DataReceived; // Event til at informere om modtagne data (PRV-værdier)
        public event Action<string> StatusChanged; // Event til at informere om statusændringer (f.eks. klientforbindelse, fejl)

        public void Connect() // Metode til at starte serveren og lytte efter klientforbindelser
        {
            if (_isRunning) return; // Undgå at starte serveren igen, hvis den allerede kører

            _isRunning = true; // Indikerer, at serveren kører

            // Opretter en eksplicit baggrundstråd iht. pensum og <<thread>> i klassediagrammet
            _serverThread = new Thread(ListenLoop) // Start lytte-loopet i en separat tråd
            {
                IsBackground = true, // Sørger for, at tråden ikke forhindrer applikationen i at lukke
                Name = "ServerSocketListenerThread" // Navngiver tråden for nemmere fejlfinding
            };
            _serverThread.Start(); // Starter tråden, som vil køre ListenLoop-metoden
        }

        private void ListenLoop() // Metode, der kører i baggrundstråden og håndterer klientforbindelser
        {
            try // Opretter en TCP/IP-socket og binder den til port 2000
            {
                IPAddress ipAddress = IPAddress.Any; // Lytter på alle tilgængelige netværksinterfaces
                IPEndPoint ipEndPoint = new IPEndPoint(ipAddress, 2000); // Port 2000 er valgt til kommunikation med ESP32

                _listenerSocket = new Socket(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp); // Opretter en TCP-socket
                _listenerSocket.Bind(ipEndPoint); // Binder socketen til den specificerede IP-adresse og port
                _listenerSocket.Listen(10); // Starter lytning efter indkommende forbindelser med en backlog på 10

                StatusChanged?.Invoke($"Lytter på port 2000 (venter på ESP32)..."); // Informerer om, at serveren er klar til at modtage forbindelser

                // Ydre løkke: Tillader ny klientforbindelse hvis ESP32 genstarter eller mister Wi-Fi
                while (_isRunning) // Fortsætter med at lytte efter nye klientforbindelser, så længe serveren kører
                {
                    _clientHandler = _listenerSocket.Accept(); // Blokerer tråden, indtil en klient (ESP32) opretter forbindelse
                    StatusChanged?.Invoke("Klient forbundet!"); // Informerer om, at en klient er forbundet

                    Receive(); // Håndterer modtagelsen for den forbundne klient

                    StatusChanged?.Invoke("Klient afbrød. Venter på ny forbindelse..."); // Informerer om, at klienten har afbrudt forbindelsen, og serveren venter på en ny forbindelse
                }
            }
            catch (SocketException ex) // Håndterer socket-relaterede fejl, f.eks. hvis porten allerede er i brug
            {
                StatusChanged?.Invoke($"Socket-fejl: {ex.Message}"); // Informerer om socket-fejl
            }
            finally // Sørger for, at socketen lukkes korrekt, når serveren stopper
            {
                _listenerSocket?.Close(); // Lukker lytte-socketen, hvis den er oprettet
            }
        }

        public void Receive()
        {
            if (_clientHandler == null) return;

            string logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                $"maaling_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

            try
            {
                using var stream = new NetworkStream(_clientHandler, ownsSocket: false);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                using var log = new StreamWriter(logPath);   // NY: logfil
                log.WriteLine("Sample,Value");                // NY: overskrift

                while (_isRunning && _clientHandler.Connected)
                {
                    string? line = reader.ReadLine();
                    if (line == null) break;

                    string[] values = line.Trim().Split(',');
                    if (values.Length == 2 &&
                        long.TryParse(values[0].Trim(), out long sample) &&
                        double.TryParse(values[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double value))
                    {
                        log.WriteLine(line.Trim());   // NY: gem linjen
                        DataReceived?.Invoke(sample, value);
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
        }


        public void Stop() // Metode til at stoppe serveren og lukke forbindelser
        {
            _isRunning = false; // Indikerer, at serveren ikke længere kører
            _clientHandler?.Close(); // Lukker klientforbindelsen, hvis den er oprettet
            _listenerSocket?.Close(); // Lukker lytte-socketen, hvis den er oprettet
        }
    }
}