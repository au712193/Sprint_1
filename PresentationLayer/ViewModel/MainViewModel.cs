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
        private const int LowAlarmVolume = 90;
        private const int LowAlarmIntervalMs = 20000;
        private const int MediumAlarmVolume = 90;
        private const int MediumAlarmIntervalMs = 10000;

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

            PatientRoomViewModel? room = FindRoom(roomNumber);
            if (room is not null)
            {
                room.AlarmStopped += () =>
                {
                    StopSoundIfNoUnacknowledgedAlarms();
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
                    PatientRoomViewModel? targetRoom = FindRoom(roomNumber);
                    if (targetRoom is null) return;

                    targetRoom.IsConnected = isConnected;
                    targetRoom.PatientName = isConnected ? GetPatientNameForRoom(roomNumber) : "Ledig stue";
                    targetRoom.ConnectionDetails = isConnected ? string.Empty : $"afbrudt {DateTime.Now:HH:mm}";

                    SortRoomsList();
                    UpdateDeviceCounts();
                });
            };

            session.AlarmTriggered += alarm =>
            {
                MainThread.BeginInvokeOnMainThread(() => HandleAlarm(roomNumber, alarm));
            };

            session.ReferenceCompleted += (targetRoomNumber, rmssdMs, heartRateBpm) =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    FindRoom(targetRoomNumber)?.SetReferenceValues(rmssdMs, heartRateBpm);
                });
            };
        }

        public void Update(int roomNumber, double prvMs, double heartRateBpm, AlarmPriority priority, bool isSnoozed)
        {
            if (MainThread.IsMainThread)
            {
                SetValues(roomNumber, prvMs, heartRateBpm, priority, isSnoozed);
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() =>
                    SetValues(roomNumber, prvMs, heartRateBpm, priority, isSnoozed));
            }
        }

        private void HandleAlarm(int roomNumber, IAlarm alarm)
        {
            if (alarm is VisualAlarm)
            {
                PatientRoomViewModel? room = FindRoom(roomNumber);
                if (room is null) return;

                if (!alarm.IsActive)
                {
                    room.HasAlarm = false;
                    room.AlarmPriority = AlarmPriority.None;
                    SortRoomsList();
                    return;
                }

                room.AlarmPriority = alarm.Priority;
                room.HasAlarm = true;
                room.IsAcknowledged = false;
                room.IsSnoozed = false;
                SortRoomsList();
            }
            else if (alarm is AuditiveAlarm)
            {
                if (!alarm.IsActive)
                {
                    StopSoundIfNoUnacknowledgedAlarms();
                    return;
                }

                if (alarm.Priority == AlarmPriority.Medium)
                {
                    PlayAlarmSound("MediumPriorityAlarm.wav", MediumAlarmVolume, MediumAlarmIntervalMs);
                }
                else if (alarm.Priority == AlarmPriority.Low)
                {
                    PlayAlarmSound("LowPriorityAlarm.wav", LowAlarmVolume, LowAlarmIntervalMs);
                }
            }
        }

        private PatientRoomViewModel? FindRoom(int roomNumber) =>
            Rooms.FirstOrDefault(r => r.RoomNumber == roomNumber);

        private void SortRoomsList()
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

        private void StopSoundIfNoUnacknowledgedAlarms()
        {
            if (!Rooms.Any(r => r.HasAlarm && !r.IsAcknowledged))
            {
                StopAlarmSound();
            }
        }

        private void PlayAlarmSound(string fileName, int volume, int repeatIntervalMs)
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

        private void SetValues(int roomNumber, double prvMs, double heartRateBpm, AlarmPriority priority, bool isSnoozed)
        {
            PatientRoomViewModel? room = FindRoom(roomNumber);
            if (room is null) return;

            bool sortNeeded =
                room.AlarmPriority != priority ||
                room.IsSnoozed != isSnoozed ||
                (priority == AlarmPriority.None && room.HasAlarm);

            room.CurrentPrv = prvMs;
            room.CurrentHeartRate = heartRateBpm;
            room.AlarmPriority = priority;
            room.IsSnoozed = isSnoozed;

            if (priority == AlarmPriority.None)
            {
                room.HasAlarm = false;
            }

            if (sortNeeded)
            {
                SortRoomsList();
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
            var memoryStream = new MemoryStream();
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

        private static string GetPatientNameForRoom(int roomNumber) => roomNumber switch
        {
            2 => "Patient (Armbånd)",
            3 => "Patient (MockTest 1)",
            4 => "Patient (MockTest 2)",
            _ => $"Patient (Stue {roomNumber})"
        };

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
                _alarmPlayer?.Dispose();
                _alarmPlayer = null;

                using Stream assetStream = await FileSystem.OpenAppPackageFileAsync(fileName);
                var stream = new MemoryStream();
                await assetStream.CopyToAsync(stream);
                stream.Position = 0;

                _alarmPlayer = AudioManager.Current.CreatePlayer(stream);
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
                _alarmPlayer.Dispose();
                _alarmPlayer = null;
            }

            _lowAlarmPlayer?.Dispose();
            _lowAlarmPlayer = null;

            _mediumAlarmPlayer?.Dispose();
            _mediumAlarmPlayer = null;
        }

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
                StopSoundIfNoUnacknowledgedAlarms();
            }
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}