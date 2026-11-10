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

        public event Action<double> DataReceived; // Event til at informere om modtagne data (PRV-værdier)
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

        public void Receive() // Metode til at modtage data fra den forbundne klient (ESP32)
        {
            byte[] buffer = new byte[1024]; // Buffer til at modtage data fra klienten

            while (_isRunning && _clientHandler != null && _clientHandler.Connected) // Fortsætter med at modtage data, så længe serveren kører, og klienten er forbundet
            {
                try // Forsøger at modtage data fra klienten
                {
                    int bytesRead = _clientHandler.Receive(buffer, SocketFlags.None); // Blokerer tråden, indtil data modtages fra klienten
                    if (bytesRead == 0) break; // Forbindelsen lukket fra klientsiden

                    string receivedText = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim(); // Konverterer de modtagne bytes til en streng og fjerner eventuelle whitespace-tegn

                    // Send bekræftelse retur jf. diagram og pensum
                    Send(); // Sender en "ACK" tilbage til klienten for at bekræfte modtagelsen af data

                    // Parse PRV-værdien (uanset om den sendes som "62.4" eller indeholder komma/punktum)
                    if (double.TryParse(receivedText, NumberStyles.Any, CultureInfo.InvariantCulture, out double prvValue)) // Forsøger at konvertere den modtagne tekst til en double-værdi
                    {
                        DataReceived?.Invoke(prvValue); // Informerer om den modtagne PRV-værdi via eventet
                    }
                }
                catch (SocketException) // Håndterer socket-fejl, f.eks. hvis klienten afbryder forbindelsen
                {
                    break; // Netværksfejl eller abrupt afbrydelse
                }
            }
        }

        public void Send() // Metode til at sende en bekræftelse ("ACK") tilbage til klienten (ESP32) efter modtagelse af data
        {
            try // Forsøger at sende en "ACK" tilbage til klienten
            {
                if (_clientHandler != null && _clientHandler.Connected) // Kontrollerer, om klienten er forbundet, før der sendes data
                {
                    byte[] ackBytes = Encoding.UTF8.GetBytes("ACK\n"); // Konverterer "ACK" til bytes, som kan sendes over socketen
                    _clientHandler.Send(ackBytes, SocketFlags.None); // Sender "ACK" tilbage til klienten for at bekræfte modtagelsen af data
                }
            }
            catch (SocketException) // Håndterer socket-fejl, f.eks. hvis klienten afbryder forbindelsen under send
            {
                // Ignoreres eller logges ved afbrydelse
            }
        }

        public void Stop() // Metode til at stoppe serveren og lukke forbindelser
        {
            _isRunning = false; // Indikerer, at serveren ikke længere kører
            _clientHandler?.Close(); // Lukker klientforbindelsen, hvis den er oprettet
            _listenerSocket?.Close(); // Lukker lytte-socketen, hvis den er oprettet
        }
    }
}