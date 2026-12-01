using BusinessLogic;
using Microsoft.Maui.ApplicationModel;
using Plugin.Maui.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;

using AlarmPriority = BusinessLogic.AlarmController.AlarmPriority;

namespace PresentationLayer.ViewModel
{
    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private readonly Dictionary<int, MonitoringSession> _sessionsByRoom = new();
        private CancellationTokenSource? _alarmLoopCts;
        private IAudioPlayer? _alarmPlayer;
        private IAudioPlayer? _lowAlarmPlayer;
        private IAudioPlayer? _mediumAlarmPlayer;
        private string? _activeAlarmFile;

        private string _departmentName = "Afsnit: ETA Psyk";
        private string _loggedInUser = "Gruppe Eta";

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<PatientRoomViewModel> Rooms { get; }
        public int ActiveDeviceCount => Rooms.Count(room => room.HasPatient && room.IsConnected);
        public int InactiveDeviceCount => Rooms.Count(room => !room.IsConnected);
        public string LoginText => $"Logget ind: {LoggedInUser} · {DateTime.Now:HH:mm}";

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

        public MainViewModel()
        {
            Rooms = new ObservableCollection<PatientRoomViewModel>();

            for (int roomNumber = 1; roomNumber <= 6; roomNumber++)
            {
                var room = new PatientRoomViewModel(roomNumber)
                {
                    PatientName = "Ledig stue",
                    IsConnected = false,
                    ConnectionDetails = "siden –"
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
                    if (targetRoom is null) return;

                    targetRoom.IsConnected = isConnected;
                    targetRoom.PatientName = isConnected ? GetPatientNameForRoom(roomNumber) : "Ledig stue";
                    targetRoom.ConnectionDetails = isConnected ? string.Empty : $"afbrudt {DateTime.Now:HH:mm}";

                    SortRooms();
                    UpdateDeviceCounts();
                });
            };

            session.AlarmTriggered += alarm =>
            {
                MainThread.BeginInvokeOnMainThread(() => HandleAlarm(roomNumber, alarm));
            };

            session.ReferenceCompleted += (targetRoomNumber, result) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    GetRoom(targetRoomNumber)?.SetReferenceValues(result.RmssdMs, result.HeartRateBpm);
                });
            };
        }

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
            if (room is null) return;

            bool sortNeeded =
                room.AlarmPriority != data.Priority ||
                room.IsSnoozed != data.IsSnoozed ||
                (data.Priority == AlarmPriority.None && room.HasAlarm);

            room.CurrentPrv = data.PrvMs;
            room.CurrentHeartRate = data.HeartRateBpm;
            room.AlarmPriority = data.Priority;
            room.IsSnoozed = data.IsSnoozed;

            if (data.Priority == AlarmPriority.None)
            {
                room.HasAlarm = false;
            }

            if (sortNeeded)
            {
                SortRooms();
            }
        }

        private void HandleAlarm(int roomNumber, IAlarm alarm)
        {
            PatientRoomViewModel? room = GetRoom(roomNumber);
            if (room is null) return;

            if (!alarm.IsActive)
            {
                if (alarm is VisualAlarm)
                {
                    room.HasAlarm = false;
                    room.AlarmPriority = AlarmPriority.None;
                    SortRooms();
                }
                else if (alarm is AuditiveAlarm)
                {
                    StopAlarmSoundIfNoUnacknowledgedAlarms();
                }
                return;
            }

            if (alarm is VisualAlarm)
            {
                room.AlarmPriority = alarm.Priority;
                room.HasAlarm = true;
                room.IsAcknowledged = false;
                room.IsSnoozed = false;
                SortRooms();
            }
            else if (alarm is AuditiveAlarm auditive)
            {
                string soundFile = ResolveSoundFile(auditive.Priority);
                StartAlarmSound(soundFile, auditive.Volume, auditive.RepeatIntervalMs);
            }
        }

        private async Task<IAudioPlayer?> GetOrCreatePlayerAsync(string fileName)
        {
            IAudioPlayer? existing = fileName == "MediumPriorityAlarm.wav"
                ? _mediumAlarmPlayer
                : _lowAlarmPlayer;

            if (existing != null)
            {
                return existing;
            }

            using Stream assetStream = await FileSystem.OpenAppPackageFileAsync(fileName);
            using var memoryStream = new MemoryStream();
            await assetStream.CopyToAsync(memoryStream);
            memoryStream.Position = 0;

            IAudioPlayer created = AudioManager.Current.CreatePlayer(memoryStream);

            if (fileName == "MediumPriorityAlarm.wav")
            {
                _mediumAlarmPlayer = created;
            }
            else
            {
                _lowAlarmPlayer = created;
            }

            return created;
        }

        private static string ResolveSoundFile(AlarmPriority priority) => priority switch
        {
            AlarmPriority.Medium => "MediumPriorityAlarm.wav",
            _ => "LowPriorityAlarm.wav"
        };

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
                int currentIndex = Rooms.IndexOf(sorted[targetIndex]);
                if (currentIndex != targetIndex)
                {
                    Rooms.Move(currentIndex, targetIndex);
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

        private void StartAlarmSound(string fileName, int volume, int repeatIntervalMs)
        {
            if (_alarmLoopCts != null && _activeAlarmFile == fileName)
            {
                return;
            }

            StopAlarmSound();
            _activeAlarmFile = fileName;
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
            catch (TaskCanceledException) { }
        }

        private async Task PlayAlarmBurstAsync(string fileName, int volume)
        {
            try
            {
                IAudioPlayer? player = await GetOrCreatePlayerAsync(fileName);
                if (player == null) return;

                _alarmPlayer = player;
                _alarmPlayer.Stop();
                _alarmPlayer.Seek(0);
                _alarmPlayer.Volume = Math.Clamp(volume / 100.0, 0.0, 1.0);
                _alarmPlayer.Play();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AUDIO FEJL] {fileName}: {ex}");
            }
        }

        private void StopAlarmSound()
        {
            _activeAlarmFile = null;
            _alarmLoopCts?.Cancel();
            _alarmLoopCts?.Dispose();
            _alarmLoopCts = null;

            if (_alarmPlayer != null)
            {
                _alarmPlayer.Stop();
                _alarmPlayer = null;
            }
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
                 e.PropertyName == nameof(PatientRoomViewModel.HasAlarm)) &&
                (room.IsAcknowledged || !room.HasAlarm))
            {
                StopAlarmSoundIfNoUnacknowledgedAlarms();
            }
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}