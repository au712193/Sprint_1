using BusinessLogic;
using Microsoft.Maui.ApplicationModel;
using Plugin.Maui.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PresentationLayer.ViewModel
{
    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private const int ConnectedRoomNumber = 2; // Stue 2 er den aktive stue, som MAUI overvåger
        private MonitoringSession? _session; // Reference til den aktive overvågningssession, som MainViewModel observerer
        private IAudioPlayer? _alarmPlayer; // Reference til lydafspilleren, som afspiller alarm.wav i loop

        private string _departmentName = "Afsnit: Psykiatrisk Katrinebjerg"; // Navnet på afdelingen, som vises i UI'et
        private string _loggedInUser = "Gruppe Eta"; // Navnet på den loggede bruger, som vises i UI'et
        private string _currentTime = DateTime.Now.ToString("HH:mm"); // Den aktuelle tid, som vises i UI'et

        public MainViewModel() // Initialiserer MainViewModel med en liste af PatientRoomViewModel'er, som repræsenterer stuerne i afdelingen
        {
            var connectedPatient = new PatientRoomViewModel(ConnectedRoomNumber) // Initialiserer en PatientRoomViewModel for den aktive stue (Stue 2), som MAUI overvåger
            {
                PatientName = "Patient (Test)", // Navnet på patienten, som vises i UI'et
                IsConnected = false, // Indikerer om patienten er tilsluttet MAUI (via TcpClient)
                ConnectionDetails = "", // Viser detaljer om forbindelsen (fx "afbrudt 12:34"), hvis patienten ikke er tilsluttet
                HasAlarm = false, // Indikerer om der er en aktiv alarm for patienten
                IsAcknowledged = false, // Indikerer om personalet har kvitteret alarmen (via "Kvittér" knappen)
                IsSnoozed = false // Indikerer om alarmen er sat på snooze (via "Stop Alarm" knappen)
            };

            connectedPatient.AlarmStopped += () => // Event handler, som kaldes når personalet trykker "Stop Alarm" i MAUI
            {
                StopAlarmSound(); // Stopper afspilningen af alarm.wav, hvis den er i gang
                _session?.ResetAlarm(); // Kalder ResetAlarm() på den aktive overvågningssession, som nulstiller alarmen og sætter den i snooze, hvis RMSSD stadig er under +15 % grænsen
            };

            Rooms = new ObservableCollection<PatientRoomViewModel> // Initialiserer en ObservableCollection af PatientRoomViewModel'er, som repræsenterer stuerne i afdelingen
            {
                connectedPatient,// Tilføjer den aktive stue (Stue 2) som første element i listen
                new PatientRoomViewModel(1) { PatientName = "Ledig stue", IsConnected = false, ConnectionDetails = "siden –" }, // Tilføjer de øvrige stuer (Stue 1, 3, 4, 5, 6) som ledige stuer med standardværdier
                new PatientRoomViewModel(3) { PatientName = "Ledig stue", IsConnected = false, ConnectionDetails = "siden –" }, 
                new PatientRoomViewModel(4) { PatientName = "Ledig stue", IsConnected = false, ConnectionDetails = "siden –" },
                new PatientRoomViewModel(5) { PatientName = "Ledig stue", IsConnected = false, ConnectionDetails = "siden –" },
                new PatientRoomViewModel(6) { PatientName = "Ledig stue", IsConnected = false, ConnectionDetails = "siden –" }
            };

            foreach (PatientRoomViewModel room in Rooms) // Tilføjer en event handler til PropertyChanged for hver PatientRoomViewModel i listen, som opdaterer ActiveDeviceCount og InactiveDeviceCount, når IsConnected ændres
            {
                room.PropertyChanged += OnRoomPropertyChanged; // Tilføjer en event handler til PropertyChanged for hver PatientRoomViewModel i listen, som opdaterer ActiveDeviceCount og InactiveDeviceCount, når IsConnected ændres
            }
        }

        public void SetSession(MonitoringSession session) // Sætter den aktive overvågningssession, som MainViewModel observerer, og tilføjer en event handler til ConnectionChanged, som opdaterer UI'et, når forbindelsen til patienten ændres
        {
            _session = session; // Sætter den aktive overvågningssession, som MainViewModel observerer
            _session.ConnectionChanged += isConnected => // Tilføjer en event handler til ConnectionChanged, som opdaterer UI'et, når forbindelsen til patienten ændres
            {
                MainThread.BeginInvokeOnMainThread(() => // Opdaterer UI'et på hovedtråden, da ConnectionChanged kan blive kaldt fra en baggrundstråd
                {
                    var room = Rooms.FirstOrDefault(r => r.RoomNumber == ConnectedRoomNumber);// Finder den PatientRoomViewModel, som repræsenterer den aktive stue (Stue 2), som MAUI overvåger
                    if (room is null) return;// Hvis der ikke findes en PatientRoomViewModel for den aktive stue, gør intet

                    room.IsConnected = isConnected;// Opdaterer IsConnected for den aktive stue, som MAUI overvåger
                    room.ConnectionDetails = isConnected ? string.Empty : $"afbrudt {DateTime.Now:HH:mm}";// Opdaterer ConnectionDetails for den aktive stue, som MAUI overvåger, hvis forbindelsen er afbrudt
                    OnPropertyChanged(nameof(ActiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når forbindelsen til patienten ændres
                    OnPropertyChanged(nameof(InactiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når forbindelsen til patienten ændres
                });
            };

            _session.AlarmTriggered += alarm => // Tilføjer en event handler til AlarmTriggered, som opdaterer UI'et, når alarmen udløses
            {
                MainThread.BeginInvokeOnMainThread(() => // Opdaterer UI'et på hovedtråden, da AlarmTriggered kan blive kaldt fra en baggrundstråd
                {
                    var room = Rooms.FirstOrDefault(r => r.RoomNumber == ConnectedRoomNumber);// Finder den PatientRoomViewModel, som repræsenterer den aktive stue (Stue 2), som MAUI overvåger
                    if (room is null) return;// Hvis der ikke findes en PatientRoomViewModel for den aktive stue, gør intet
                    room.HasAlarm = true;// Opdaterer HasAlarm for den aktive stue, som MAUI overvåger
                    room.IsAcknowledged = false;// Opdaterer IsAcknowledged for den aktive stue, som MAUI overvåger
                    room.IsSnoozed = false;// Opdaterer IsSnoozed for den aktive stue, som MAUI overvåger
                    _ = StartAlarmSoundAsync("BEEP_AND_KICK_k10.wav", 100); // Starter alarm.wav i loop
                });
            };
        }

        public string DepartmentName // Navnet på afdelingen, som vises i UI'et
        {
            get => _departmentName;// Returnerer navnet på afdelingen, som vises i UI'et
            set
            {
                if (_departmentName == value) return;// Hvis navnet på afdelingen ikke ændres, gør intet
                _departmentName = value;// Opdaterer navnet på afdelingen, som vises i UI'et
                OnPropertyChanged();// Opdaterer UI'et, når navnet på afdelingen ændres
            }
        }

        public string LoggedInUser// Navnet på den loggede bruger, som vises i UI'et
        {
            get => _loggedInUser;// Returnerer navnet på den loggede bruger, som vises i UI'et
            set
            {
                if (_loggedInUser == value) return;// Hvis navnet på den loggede bruger ikke ændres, gør intet
                _loggedInUser = value;// Opdaterer navnet på den loggede bruger, som vises i UI'et
                OnPropertyChanged();// Opdaterer UI'et, når navnet på den loggede bruger ændres
                OnPropertyChanged(nameof(LoginText));// Opdaterer LoginText, som viser navnet på den loggede bruger og den aktuelle tid, når navnet på den loggede bruger ændres
            }
        }

        public string CurrentTime// Den aktuelle tid, som vises i UI'et
        {
            get => _currentTime;// Returnerer den aktuelle tid, som vises i UI'et
            set
            {
                if (_currentTime == value) return;// Hvis den aktuelle tid ikke ændres, gør intet
                _currentTime = value;// Opdaterer den aktuelle tid, som vises i UI'et
                OnPropertyChanged();// Opdaterer UI'et, når den aktuelle tid ændres
                OnPropertyChanged(nameof(LoginText));// Opdaterer LoginText, som viser navnet på den loggede bruger og den aktuelle tid, når den aktuelle tid ændres
            }
        }

        public string LoginText => $"Logget ind: {LoggedInUser} · {CurrentTime}";// Returnerer en tekststreng, som viser navnet på den loggede bruger og den aktuelle tid, som vises i UI'et

        public ObservableCollection<PatientRoomViewModel> Rooms { get; }// Returnerer en ObservableCollection af PatientRoomViewModel'er, som repræsenterer stuerne i afdelingen, og som opdateres automatisk i UI'et, når der tilføjes eller fjernes stuer

        public int ActiveDeviceCount =>// Returnerer antallet af aktive enheder (stuer med patienter, som er tilsluttet MAUI)
            Rooms.Count(room => room.HasPatient && room.IsConnected);// Returnerer antallet af aktive enheder (stuer med patienter, som er tilsluttet MAUI)

        public int InactiveDeviceCount =>// Returnerer antallet af inaktive enheder (stuer med patienter, som ikke er tilsluttet MAUI)
            Rooms.Count(room => !room.IsConnected);// Returnerer antallet af inaktive enheder (stuer med patienter, som ikke er tilsluttet MAUI)

        public void Update(string status, double prv, IAlarm? alarm = null)// Opdaterer status og PRV for den aktive stue (Stue 2), som MAUI overvåger, og opdaterer UI'et på hovedtråden, hvis Update() kaldes fra en baggrundstråd
        {
            if (MainThread.IsMainThread)// Opdaterer status og PRV for den aktive stue (Stue 2), som MAUI overvåger, og opdaterer UI'et på hovedtråden, hvis Update() kaldes fra en baggrundstråd
            {
                SetValues(status, prv, alarm);// Opdaterer status og PRV for den aktive stue (Stue 2), som MAUI overvåger, og opdaterer UI'et på hovedtråden, hvis Update() kaldes fra en baggrundstråd
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() => SetValues(status, prv, alarm));// Opdaterer status og PRV for den aktive stue (Stue 2), som MAUI overvåger, og opdaterer UI'et på hovedtråden, hvis Update() kaldes fra en baggrundstråd
            }
        }

        private void SetValues(string newStatus, double newPrv, IAlarm? newAlarm)// Opdaterer status og PRV for den aktive stue (Stue 2), som MAUI overvåger, og opdaterer UI'et på hovedtråden, hvis Update() kaldes fra en baggrundstråd
        {
            PatientRoomViewModel? room =// Finder den PatientRoomViewModel, som repræsenterer den aktive stue (Stue 2), som MAUI overvåger
                Rooms.FirstOrDefault(r => r.RoomNumber == ConnectedRoomNumber);// Finder den PatientRoomViewModel, som repræsenterer den aktive stue (Stue 2), som MAUI overvåger

            if (room is null) return;// Hvis der ikke findes en PatientRoomViewModel for den aktive stue, gør intet

            room.CurrentPrv = newPrv;// Opdaterer CurrentPrv for den aktive stue (Stue 2), som MAUI overvåger

            bool alarmTriggered =// Tjekker om den nye status indikerer, at alarmen er udløst (fx "Alarm" eller "Tærskel overskredet")
                newStatus.Equals("Alarm", StringComparison.OrdinalIgnoreCase) ||// Tjekker om den nye status indikerer, at alarmen er udløst (fx "Alarm" eller "Tærskel overskredet")
                newStatus.Equals("Tærskel overskredet", StringComparison.OrdinalIgnoreCase);// Tjekker om den nye status indikerer, at alarmen er udløst (fx "Alarm" eller "Tærskel overskredet")

            bool isSnoozed =// Tjekker om den nye status indikerer, at alarmen er sat på snooze (fx "Snoozed")
                newStatus.Equals("Snoozed", StringComparison.OrdinalIgnoreCase);// Tjekker om den nye status indikerer, at alarmen er sat på snooze (fx "Snoozed")

            if (alarmTriggered && !room.HasAlarm)// Hvis alarmen er udløst, og der ikke allerede er en aktiv alarm for den aktive stue (Stue 2), som MAUI overvåger
            {
                room.HasAlarm = true;// Opdaterer HasAlarm for den aktive stue (Stue 2), som MAUI overvåger, så UI'et viser alarmen som aktiv
                room.IsAcknowledged = false;// Opdaterer IsAcknowledged for den aktive stue (Stue 2), som MAUI overvåger, så UI'et viser alarmen som ikke kvitteret
                room.IsSnoozed = false;// Opdaterer IsSnoozed for den aktive stue (Stue 2), som MAUI overvåger, så UI'et viser alarmen som ikke sat på snooze
                _ = StartAlarmSoundAsync("BEEP_AND_KICK_k10.wav", 100); // Starter alarm.wav i loop
            }
            else if (!alarmTriggered)// Hvis alarmen ikke er udløst, og der allerede er en aktiv alarm for den aktive stue (Stue 2), som MAUI overvåger
            {
                room.HasAlarm = false;// Opdaterer HasAlarm for den aktive stue (Stue 2), som MAUI overvåger, så UI'et viser alarmen som inaktiv
                room.IsSnoozed = isSnoozed;// Opdaterer IsSnoozed for den aktive stue (Stue 2), som MAUI overvåger, så UI'et viser alarmen som sat på snooze, hvis den nye status indikerer det
                StopAlarmSound();// Stopper afspilningen af alarm.wav, hvis den er i gang
            }

            OnPropertyChanged(nameof(ActiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når status og PRV for den aktive stue (Stue 2) ændres
            OnPropertyChanged(nameof(InactiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når status og PRV for den aktive stue (Stue 2) ændres
        }

        private void OnRoomPropertyChanged(object? sender, PropertyChangedEventArgs e)// Event handler, som opdaterer ActiveDeviceCount og InactiveDeviceCount, når IsConnected ændres for en PatientRoomViewModel i listen
        {
            if (e.PropertyName == nameof(PatientRoomViewModel.IsConnected))// Hvis IsConnected ændres for en PatientRoomViewModel i listen, opdateres ActiveDeviceCount og InactiveDeviceCount
            {
                OnPropertyChanged(nameof(ActiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når IsConnected ændres for en PatientRoomViewModel i listen
                OnPropertyChanged(nameof(InactiveDeviceCount));// Opdaterer ActiveDeviceCount og InactiveDeviceCount, når IsConnected ændres for en PatientRoomViewModel i listen
            }
            else if (sender is PatientRoomViewModel room &&// Hvis IsAcknowledged eller HasAlarm ændres for en PatientRoomViewModel i listen, slukkes lyden af alarm.wav, hvis personalet har kvitteret alarmen eller stoppet alarmen
                     (e.PropertyName == nameof(PatientRoomViewModel.IsAcknowledged) ||// Hvis IsAcknowledged eller HasAlarm ændres for en PatientRoomViewModel i listen, slukkes lyden af alarm.wav, hvis personalet har kvitteret alarmen eller stoppet alarmen
                      e.PropertyName == nameof(PatientRoomViewModel.HasAlarm)))// Hvis IsAcknowledged eller HasAlarm ændres for en PatientRoomViewModel i listen, slukkes lyden af alarm.wav, hvis personalet har kvitteret alarmen eller stoppet alarmen
            {
                // Sluk lyden så snart personalet trykker "Kvittér" eller "Stop Alarm"
                if (room.IsAcknowledged || !room.HasAlarm)// Hvis personalet har kvitteret alarmen eller stoppet alarmen, slukkes lyden af alarm.wav
                {
                    StopAlarmSound();// Slukker lyden af alarm.wav, hvis personalet har kvitteret alarmen eller stoppet alarmen
                }
            }
        }
        private async Task StartAlarmSoundAsync(string soundFileName, int volume)
        {
            try
            {
                if (_alarmPlayer == null)
                {
                    var stream = await FileSystem.OpenAppPackageFileAsync(soundFileName);
                    _alarmPlayer = AudioManager.Current.CreatePlayer(stream);
                    _alarmPlayer.Loop = true;
                }

                _alarmPlayer.Volume = Math.Clamp(volume / 100.0, 0.0, 1.0);

                if (!_alarmPlayer.IsPlaying)
                {
                    _alarmPlayer.Play();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Kunne ikke afspille {soundFileName}: {ex.Message}");
            }
        }
        private void StopAlarmSound() // Stopper afspilningen af alarm.wav, hvis den er i gang, og håndterer eventuelle fejl ved afspilning
        {
            if (_alarmPlayer != null && _alarmPlayer.IsPlaying) // Hvis alarm.wav afspilles, stopper afspilleren
            {
                _alarmPlayer.Stop(); // Stopper afspilleren, som afspiller alarm.wav i loop
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)// Kaldes når en property ændres, og opdaterer UI'et via INotifyPropertyChanged
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));// Kaldes når en property ændres, og opdaterer UI'et via INotifyPropertyChanged
        }
    }
}