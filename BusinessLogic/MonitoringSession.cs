using System;
using System.Collections.Generic;
using System.Text;
using DataAccess;

namespace BusinessLogic
{
    public class MonitoringSession
    {
        private int _sessionId;
        private double _baselinePRV;
        private double _threshold;
        private string _status = "Normal";

        // Observer-listen og afhængigheder jf. UML
        private readonly List<IObserver> _observers = new(); // Liste til at holde styr på observere, der skal informeres om statusændringer
        private readonly PRVAnalysis _prvAnalysis = new(); // Instans af PRVAnalysis-klassen til at udføre analyse af PRV-værdier
        private readonly SocketServer _socketServer; // Afhængighed til SocketServer, som håndterer modtagelse af data fra ESP32

        public MonitoringSession(SocketServer socketServer) // Konstruktør, der modtager en instans af SocketServer som afhængighed
        {
            _socketServer = socketServer; // Initialiserer SocketServer-afhængigheden
            // Lytter på modtagne data fra socket-tråden i DataAccess
            _socketServer.OnDataReceived += HandleIncomingData; // Abonnerer på DataReceived-eventet fra SocketServer for at håndtere modtagne data
        }

        public void Attach(IObserver observer) // Metode til at tilføje en observer til listen, så den kan informeres om statusændringer
        {
            if (!_observers.Contains(observer)) // Tjekker, om observeren allerede er tilføjet for at undgå dubletter
            {
                _observers.Add(observer); // Tilføjer observeren til listen, så den kan modtage opdateringer om statusændringer
            }
        }

        public void Detach(IObserver observer) // Metode til at fjerne en observer fra listen, så den ikke længere modtager opdateringer
        {
            _observers.Remove(observer); // Fjerner observeren fra listen, så den ikke længere modtager opdateringer om statusændringer
        }

        private void HandleIncomingData(string data) // Metode, der håndterer modtagne data fra SocketServer og udfører analyse og tærskelkontrol
        {
            // Konverterer den modtagne streng til talværdi
            if (double.TryParse(data, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double prv)) // Forsøger at konvertere den modtagne tekst til en double-værdi
            {
                analysePRV(); // Udfører analyse af PRV-værdier baseret på tidligere målinger
                CheckThreshold(prv); // Kontrollerer, om den aktuelle PRV-værdi overskrider tærsklen og affyrer alarmer, hvis nødvendigt
            }
        }

        public void analysePRV() // Metode til at udføre analyse af PRV-værdier baseret på tidligere målinger
        {
            _prvAnalysis.calculatePRV(); // Kalder metoden i PRVAnalysis-klassen for at udføre beregninger og analyse af PRV-værdier
        }

        // Overloaded checkThreshold der modtager den aktuelle måling
        public void CheckThreshold(double currentPrv) // Metode til at kontrollere, om den aktuelle PRV-værdi overskrider tærsklen
        {
            bool hasDeviation = _prvAnalysis.detectDeviation(); // Tjekker, om der er en afvigelse i PRV-værdien baseret på tidligere målinger

            if (hasDeviation || currentPrv < (_baselinePRV - _threshold)) // Hvis der er en afvigelse, eller den aktuelle PRV-værdi er under tærsklen, affyrer vi alarmer
            {
                _status = "Alarm"; // Opdaterer status til "Alarm" for at indikere, at der er en afvigelse eller en lav PRV-værdi

                // Opretter og affyrer alarmer jf. UML
                IAlarm visual = new VisualAlarm { Timestamp = DateTime.Now }; // Opretter en visuel alarm med det aktuelle tidspunkt
                IAlarm auditive = new AuditiveAlarm { Timestamp = DateTime.Now }; // Opretter en auditiv alarm med det aktuelle tidspunkt

                visual.send($"PRV afvigelse detekteret: {currentPrv:F1}"); // Sender en visuel alarm med den aktuelle PRV-værdi
                auditive.send($"Akustisk advarsel for PRV: {currentPrv:F1}"); // Sender en auditiv alarm med den aktuelle PRV-værdi
            }
            else // Hvis der ikke er nogen afvigelse, og den aktuelle PRV-værdi er over tærsklen, opdaterer vi status til "Normal"
            {
                _status = "Normal"; // Opdaterer status til "Normal" for at indikere, at alt er inden for normale grænser
            }

            Notify(_status, currentPrv); // Informerer alle observere om den aktuelle status og PRV-værdi
        }

        public void checkThreshold() // Overloaded checkThreshold uden parametre, som kan bruges til at udføre tærskelkontrol baseret på tidligere målinger
        {
            // Pladsholder jf. klassediagram
        }

        private void Notify(string status, double prv) // Metode til at informere alle observere om den aktuelle status og PRV-værdi
        {
            foreach (var observer in _observers) // Itererer gennem listen af observere og kalder deres Update-metode for at informere dem om statusændringen
            {
                observer.update(status, prv); // Kalder Update-metoden på hver observer og sender den aktuelle status og PRV-værdi som parametre
            }
        }
    }
}