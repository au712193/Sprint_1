using BusinessLogic;
using Microsoft.Maui.ApplicationModel;
using Plugin.Maui.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

using AlarmPriority =
    BusinessLogic.AlarmController.AlarmPriority;

namespace PresentationLayer.ViewModel
{
    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private readonly Dictionary<int, MonitoringSession> _sessionsByRoom = new();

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
                new PatientRoomViewModel(2)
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
                _sessionsByRoom?.Values.ToList().ForEach(s => s.ResetAlarm());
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

        public void RegisterSession(int roomNumber, MonitoringSession session)
        {
            _sessionsByRoom[roomNumber] = session;

            PatientRoomViewModel? room = GetRoom(roomNumber);
            if (room is not null)
            {
                room.PatientName = roomNumber == 2
                    ? "Patient (Armbånd)"
                    : "Patient (Mocktest)";

                room.AlarmStopped += () =>
                {
                    StopAlarmSound();
                    if (_sessionsByRoom.TryGetValue(roomNumber, out MonitoringSession? targetSession))
                    {
                        targetSession.ResetAlarm();
                    }
                };
            }

            session.ConnectionChanged += isConnected =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    PatientRoomViewModel? targetRoom = GetRoom(roomNumber);
                    if (targetRoom is null) return;

                    targetRoom.IsConnected = isConnected;
                    targetRoom.ConnectionDetails = isConnected
                        ? string.Empty
                        : $"afbrudt {DateTime.Now:HH:mm}";

                    UpdateDeviceCounts();
                });
            };

            session.AlarmTriggered += alarm =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    HandleAlarm(roomNumber, alarm);
                });
            };
        }

        public void SetSession(int roomNumber, MonitoringSession session)
        {
            _sessionsByRoom[roomNumber] = session;

            _sessionsByRoom[roomNumber].ConnectionChanged += isConnected =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    PatientRoomViewModel? room = GetRoom(roomNumber);
                    if (room is null)
                    {
                        return;
                    }

                    room.IsConnected = isConnected;
                    room.ConnectionDetails = isConnected
                        ? string.Empty
                        : $"afbrudt {DateTime.Now:HH:mm}";

                    UpdateDeviceCounts();
                });
            };

            _sessionsByRoom[roomNumber].AlarmTriggered += alarm =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    HandleAlarm(roomNumber, alarm);
                });
            };
        }
        private void HandleAlarm(int roomNumber, IAlarm alarm)
        {
            PatientRoomViewModel? room = GetRoom(roomNumber);
            if (room is null || !alarm.IsActive)
            {
                return;
            }

            if (alarm is VisualAlarm)
            {
                room.AlarmPriority = alarm.Priority;
                room.HasAlarm = true;
                room.IsAcknowledged = false;
                room.IsSnoozed = false;
            }
            else if (alarm is AuditiveAlarm auditive)
            {
                _ = StartAlarmSoundAsync(auditive.Sound, auditive.Volume);
            }
        }

        private static string ResolveSoundFile(string soundKey) => soundKey switch
        {
            "StressAlarm" => "BEEP_AND_KICK_k10.wav",
            _ => "BEEP_AND_KICK_k10.wav"
        };

        private async Task StartAlarmSoundAsync(string soundKey, int volume)
        {

            try
            {
                if (_alarmPlayer == null)
                {
                    string soundFileName = ResolveSoundFile(soundKey);
                    _alarmPlayer = AudioManager.Current.CreatePlayer(soundFileName);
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
                Console.WriteLine($"Kunne ikke afspille {"BEEP_AND_KICK_k10.wav"}: {ex.Message}");
            }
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
            PatientRoomViewModel? room = GetRoom(data.RoomNumber);
            if (room is null)
            {
                return;
            }

            room.CurrentPrv = data.PrvMs;
            room.CurrentHeartRate = data.HeartRateBpm;
            room.AlarmPriority = data.Priority;

            if (data.Priority == AlarmPriority.None)
            {
                room.HasAlarm = false;
                room.IsSnoozed = data.IsSnoozed;
                StopAlarmSound();
            }

            UpdateDeviceCounts();
        }
        private PatientRoomViewModel? GetRoom(int roomNumber) =>
        Rooms.FirstOrDefault(r => r.RoomNumber == roomNumber);

        private void UpdateDeviceCounts()
        {
            OnPropertyChanged(nameof(ActiveDeviceCount));
            OnPropertyChanged(nameof(InactiveDeviceCount));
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
        private void StopAlarmSound()
        {
            if (_alarmPlayer != null &&
                _alarmPlayer.IsPlaying)
            {
                _alarmPlayer.Stop();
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