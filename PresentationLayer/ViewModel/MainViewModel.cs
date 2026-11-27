using BusinessLogic;
using Microsoft.Maui.ApplicationModel;
using Plugin.Maui.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AlarmPriority = BusinessLogic.AlarmController.AlarmPriority;

namespace PresentationLayer.ViewModel
{
    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private CancellationTokenSource? _alarmLoopCts;
        private const int ConnectedRoomNumber = 2;

        private MonitoringSession? _session;
        private IAudioPlayer? _alarmPlayer;

        private string _departmentName =
            "Afsnit: Psykiatrisk Katrinebjerg";

        private string _loggedInUser =
            "Gruppe Eta";

        private string _currentTime =
            DateTime.Now.ToString("HH:mm");

        public MainViewModel()
        {
            PatientRoomViewModel connectedPatient =
                new PatientRoomViewModel(ConnectedRoomNumber)
                {
                    PatientName = "Patient (Test)",
                    IsConnected = false,
                    ConnectionDetails = string.Empty,
                    HasAlarm = false,
                    IsAcknowledged = false,
                    IsSnoozed = false,
                    AlarmPriority = AlarmPriority.None
                };

            connectedPatient.AlarmStopped += () =>
            {
                // Stopper alarmlyden i PresentationLayer.
                StopAlarmSound();

                // Nulstiller alarmen i BusinessLogic.
                // AlarmController vælger herefter Monitoring
                // eller Snoozed afhængigt af PRV og puls.
                _session?.ResetAlarm();
            };

            Rooms =
                new ObservableCollection<PatientRoomViewModel>
                {
                    connectedPatient,

                    new PatientRoomViewModel(1)
                    {
                        PatientName = "Ledig stue",
                        IsConnected = false,
                        ConnectionDetails = "siden –"
                    },

                    new PatientRoomViewModel(3)
                    {
                        PatientName = "Ledig stue",
                        IsConnected = false,
                        ConnectionDetails = "siden –"
                    },

                    new PatientRoomViewModel(4)
                    {
                        PatientName = "Ledig stue",
                        IsConnected = false,
                        ConnectionDetails = "siden –"
                    },

                    new PatientRoomViewModel(5)
                    {
                        PatientName = "Ledig stue",
                        IsConnected = false,
                        ConnectionDetails = "siden –"
                    },

                    new PatientRoomViewModel(6)
                    {
                        PatientName = "Ledig stue",
                        IsConnected = false,
                        ConnectionDetails = "siden –"
                    }
                };

            foreach (PatientRoomViewModel room in Rooms)
            {
                room.PropertyChanged += OnRoomPropertyChanged;
            }
        }
        public void SetSession(
        MonitoringSession session)
        {
            _session = session;

            _session.ConnectionChanged +=
                isConnected =>
                {
                    MainThread.BeginInvokeOnMainThread(
                () =>
                    {
                        PatientRoomViewModel? room =
                    Rooms.FirstOrDefault(
                        room =>
                        room.RoomNumber ==
                        ConnectedRoomNumber);

                        if (room is null)
                        {
                            return;
                        }

                        room.IsConnected = isConnected;

                        room.ConnectionDetails =
                    isConnected
                    ? string.Empty
                    : $"afbrudt {DateTime.Now:HH:mm}";

                        OnPropertyChanged(
                    nameof(ActiveDeviceCount));

                        OnPropertyChanged(
                    nameof(InactiveDeviceCount));
                    });
                };

            _session.AlarmTriggered +=
            alarm =>
            {
                MainThread.BeginInvokeOnMainThread(
            () =>
                {
                    HandleAlarm(alarm);
                });
            };

        }
        private void HandleAlarm(
        IAlarm alarm)
        {
            PatientRoomViewModel? room =
                Rooms.FirstOrDefault(
                    r =>
                    r.RoomNumber ==
                    ConnectedRoomNumber);

            if (room is null)
            {
                return;
            }

            if (alarm is VisualAlarm visual)
            {
                if (visual.IsActive)
                {
                    room.AlarmPriority =
                        visual.Priority;

                    room.HasAlarm = true;

                    room.IsAcknowledged = false;

                    room.IsSnoozed = false;
                }
                else
                {
                    room.HasAlarm = false;
                    room.AlarmPriority =
                        AlarmPriority.None;
                }
            }
            else if (
                alarm is AuditiveAlarm auditive &&
                auditive.IsActive)
            {
                string soundFile =
                    ResolveSoundFile(
                        auditive.Priority);

                StartAlarmSound(
                    soundFile,
                    auditive.Volume,
                    auditive.RepeatIntervalMs);
            }
        }

        private static string ResolveSoundFile(
        AlarmPriority priority)
        {
            return priority switch
            {
                AlarmPriority.Low =>
                    "LowPriorityAlarm.wav",

                AlarmPriority.Medium =>
                    "MediumPriorityAlarm.wav",

                _ => throw new NotSupportedException()
            };
        }

        public string DepartmentName
        {
            get => _departmentName;

            set
            {
                if (_departmentName == value)
                {
                    return;
                }

                _departmentName = value;

                OnPropertyChanged();
            }
        }

        public string LoggedInUser
        {
            get => _loggedInUser;

            set
            {
                if (_loggedInUser == value)
                {
                    return;
                }

                _loggedInUser = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(LoginText));
            }
        }

        public string CurrentTime
        {
            get => _currentTime;

            set
            {
                if (_currentTime == value)
                {
                    return;
                }

                _currentTime = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(LoginText));
            }
        }

        public string LoginText =>
            $"Logget ind: {LoggedInUser} · {CurrentTime}";

        public ObservableCollection<PatientRoomViewModel>
            Rooms
        { get; }

        public int ActiveDeviceCount =>
            Rooms.Count(
                room =>
                    room.HasPatient &&
                    room.IsConnected);

        public int InactiveDeviceCount =>
            Rooms.Count(
                room => !room.IsConnected);

        // Denne metode implementerer den nye IObserver.
        // MonitoringData indeholder både PRV, puls,
        // alarmprioritet og snooze-status.
        public void Update(MonitoringData data)
        {
            if (MainThread.IsMainThread)
            {
                SetValues(data);
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(
                    () => SetValues(data));
            }
        }

        private void SetValues(MonitoringData data)
        {
            PatientRoomViewModel? room =
                Rooms.FirstOrDefault(
                    room =>
                    room.RoomNumber ==
                    ConnectedRoomNumber);

            if (room is null)
            {
                return;
            }

            room.CurrentPrv = data.PrvMs;
            room.CurrentHeartRate =
                data.HeartRateBpm;

            OnPropertyChanged(
                nameof(ActiveDeviceCount));

            OnPropertyChanged(
                nameof(InactiveDeviceCount));
        }

        private void OnRoomPropertyChanged(
            object? sender,
            PropertyChangedEventArgs e)
        {
            if (e.PropertyName ==
                nameof(PatientRoomViewModel.IsConnected))
            {
                OnPropertyChanged(
                    nameof(ActiveDeviceCount));

                OnPropertyChanged(
                    nameof(InactiveDeviceCount));
            }
            else if (
                sender is PatientRoomViewModel room &&
                (e.PropertyName ==
                    nameof(
                        PatientRoomViewModel
                            .IsAcknowledged) ||
                 e.PropertyName ==
                    nameof(
                        PatientRoomViewModel
                            .HasAlarm)))
            {
                // Lyden stoppes, når personalet trykker
                // "Kvittér" eller når alarmen stoppes.
                if (room.IsAcknowledged ||
                    !room.HasAlarm)
                {
                    StopAlarmSound();
                }
            }
        }

        private void StartAlarmSound(
        string fileName,
        int volume,
        int repeatIntervalMs)
        {
            StopAlarmSound();

            _alarmLoopCts =
                new CancellationTokenSource();

            _ = StartAlarmLoopAsync(
                fileName,
                volume,
                repeatIntervalMs,
                _alarmLoopCts.Token);
        }

        private async Task StartAlarmLoopAsync(
        string fileName,
        int volume,
        int repeatIntervalMs,
        CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await PlayAlarmBurst(
                        fileName,
                        volume);

                    await Task.Delay(
                        repeatIntervalMs,
                        token);
                }
            }
            catch (TaskCanceledException)
            {
                // forventet
            }
        }

        private async Task PlayAlarmBurst(
        string fileName,
        int volume)
        {
            Stream stream =
                await FileSystem
                    .OpenAppPackageFileAsync(
                        fileName);

            _alarmPlayer?.Stop();
            _alarmPlayer?.Dispose();

            _alarmPlayer =
                AudioManager.Current
                    .CreatePlayer(stream);

            _alarmPlayer.Volume =
                Math.Clamp(
                    volume / 100.0,
                    0.0,
                    1.0);

            _alarmPlayer.Play();
        }


        private void StopAlarmSound()
        {
            _alarmLoopCts?.Cancel();
            _alarmLoopCts?.Dispose();
            _alarmLoopCts = null;

            if (_alarmPlayer != null)
            {
                _alarmPlayer.Stop();
                _alarmPlayer.Dispose();
                _alarmPlayer = null;
            }
        }

        public event PropertyChangedEventHandler?
            PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName]
            string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(
                    propertyName));
        }
    }
}