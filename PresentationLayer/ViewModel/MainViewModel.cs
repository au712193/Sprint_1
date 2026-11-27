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
        private readonly Dictionary<int, MonitoringSession> _sessionsByRoom = new();

        private CancellationTokenSource? _alarmLoopCts;
        private IAudioPlayer? _alarmPlayer;

        private string _departmentName = "Afsnit: ETA Psyk";
        private string _loggedInUser = "Gruppe Eta";
        private string _currentTime = DateTime.Now.ToString("HH:mm");

        public MainViewModel()
        {
            Rooms = new ObservableCollection<PatientRoomViewModel>();

            for (int roomNumber = 1; roomNumber <= 6; roomNumber++)
            {
                var room = new PatientRoomViewModel(roomNumber)
                {
                    PatientName = "Ledig stue",
                    IsConnected = false,
                    ConnectionDetails = "siden –",
                    HasAlarm = false,
                    IsAcknowledged = false,
                    IsSnoozed = false,
                    AlarmPriority = AlarmPriority.None
                };

                room.PropertyChanged += OnRoomPropertyChanged;
                Rooms.Add(room);
            }
        }

        public void SetSession(int roomNumber, MonitoringSession session)
        {
            _sessionsByRoom[roomNumber] = session;

            PatientRoomViewModel? room = GetRoom(roomNumber);
            if (room is not null)
            {
                room.AlarmStopped += () =>
                {
                    StopAlarmSoundIfNoUnacknowledgedAlarms();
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
                    if (targetRoom is null)
                    {
                        return;
                    }

                    targetRoom.IsConnected = isConnected;

                    if (isConnected)
                    {
                        targetRoom.PatientName = GetPatientNameForRoom(roomNumber);
                        targetRoom.ConnectionDetails = string.Empty;
                    }
                    else
                    {
                        targetRoom.PatientName = "Ledig stue";
                        targetRoom.ConnectionDetails = $"afbrudt {DateTime.Now:HH:mm}";
                    }

                    SortRooms();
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

            session.ReferenceCompleted += (targetRoomNumber, result) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    PatientRoomViewModel? targetRoom = GetRoom(targetRoomNumber);
                    if (targetRoom is not null)
                    {
                        targetRoom.SetReferenceValues(result.RmssdMs, result.HeartRateBpm);
                    }
                });
            };
        }

        private static string GetPatientNameForRoom(int roomNumber) => roomNumber switch
        {
            2 => "Patient (Armbånd)",
            3 => "Patient (MockTest 1)",
            4 => "Patient (MockTest 2)",
            _ => $"Patient (Stue {roomNumber})"
        };

        private void SortRooms()
        {
            var sorted = Rooms
                .OrderByDescending(r => r.HasAlarm)
                .ThenByDescending(r => r.AlarmPriority)
                .ThenByDescending(r => r.IsSnoozed)
                .ThenByDescending(r => r.IsConnected)
                .ThenBy(r => r.RoomNumber)
                .ToList();

            for (int targetIndex = 0; targetIndex < sorted.Count; targetIndex++)
            {
                PatientRoomViewModel item = sorted[targetIndex];
                int currentIndex = Rooms.IndexOf(item);

                if (currentIndex != targetIndex)
                {
                    Rooms.Move(currentIndex, targetIndex);
                }
            }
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
                SortRooms();
                room.IsAcknowledged = false;
                room.IsSnoozed = false;
            }
            else if (alarm is AuditiveAlarm auditive)
            {
                string soundFile = ResolveSoundFile(auditive.Priority);
                StartAlarmSound(soundFile, auditive.Volume, auditive.RepeatIntervalMs);
            }
        }

        private static string ResolveSoundFile(AlarmPriority priority) => priority switch
        {
            AlarmPriority.Low => "LowPriorityAlarm.wav",
            AlarmPriority.Medium => "MediumPriorityAlarm.wav",
            _ => "LowPriorityAlarm.wav"
        };

        private void StartAlarmSound(string fileName, int volume, int repeatIntervalMs)
        {
            StopAlarmSound();
            _alarmLoopCts = new CancellationTokenSource();
            _ = StartAlarmLoopAsync(fileName, volume, repeatIntervalMs, _alarmLoopCts.Token);
        }

        private async Task StartAlarmLoopAsync(string fileName, int volume, int repeatIntervalMs, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await PlayAlarmBurstAsync(fileName, volume);
                    await Task.Delay(repeatIntervalMs, token);
                }
            }
            catch (TaskCanceledException)
            {
                // Forventet når alarmen kvitteres eller stoppes
            }
        }

        private async Task PlayAlarmBurstAsync(string fileName, int volume)
        {
            try
            {
                Stream stream = await FileSystem.OpenAppPackageFileAsync(fileName);
                _alarmPlayer?.Stop();
                _alarmPlayer?.Dispose();
                _alarmPlayer = AudioManager.Current.CreatePlayer(stream);
                _alarmPlayer.Volume = Math.Clamp(volume / 100.0, 0.0, 1.0);
                _alarmPlayer.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Kunne ikke afspille {fileName}: {ex.Message}");
            }
        }

        public string DepartmentName
        {
            get => _departmentName;
            set
            {
                if (_departmentName == value) return;
                _departmentName = value;
                OnPropertyChanged();
            }
        }

        public string LoggedInUser
        {
            get => _loggedInUser;
            set
            {
                if (_loggedInUser == value) return;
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
                if (_currentTime == value) return;
                _currentTime = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LoginText));
            }
        }

        public string LoginText => $"Logget ind: {LoggedInUser} · {CurrentTime}";

        public ObservableCollection<PatientRoomViewModel> Rooms { get; }

        public int ActiveDeviceCount => Rooms.Count(room => room.HasPatient && room.IsConnected);

        public int InactiveDeviceCount => Rooms.Count(room => !room.IsConnected);

        public void Update(MonitoringData data)
        {
            if (MainThread.IsMainThread)
            {
                SetValues(data);
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() => SetValues(data));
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
            SortRooms();

            if (data.Priority == AlarmPriority.None)
            {
                room.HasAlarm = false;
                room.IsSnoozed = data.IsSnoozed;
                StopAlarmSoundIfNoUnacknowledgedAlarms();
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

        private void OnRoomPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PatientRoomViewModel.IsConnected))
            {
                UpdateDeviceCounts();
            }
            else if (sender is PatientRoomViewModel room &&
                (e.PropertyName == nameof(PatientRoomViewModel.IsAcknowledged) ||
                 e.PropertyName == nameof(PatientRoomViewModel.HasAlarm)))
            {
                if (room.IsAcknowledged || !room.HasAlarm)
                {
                    StopAlarmSoundIfNoUnacknowledgedAlarms();
                }
            }
        }

        private void StopAlarmSoundIfNoUnacknowledgedAlarms()
        {
            if (!Rooms.Any(r => r.HasAlarm && !r.IsAcknowledged))
            {
                StopAlarmSound();
            }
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

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}