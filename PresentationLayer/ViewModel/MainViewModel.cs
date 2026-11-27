using BusinessLogic;
using Microsoft.Maui.ApplicationModel;
using Plugin.Maui.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Diagnostics;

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
        private IAudioPlayer? _lowAlarmPlayer;
        private IAudioPlayer? _mediumAlarmPlayer;
        private string? _activeAlarmFile;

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
                
                Debug.WriteLine(
                    $"[AUDITIVE ALARM] Room={roomNumber} | Priority={auditive.Priority} | " +
                    $"File={soundFile} | Volume={auditive.Volume} | IntervalMs={auditive.RepeatIntervalMs}");
                StartAlarmSound(soundFile, auditive.Volume, auditive.RepeatIntervalMs);

            }
        }
        private async Task<IAudioPlayer?> GetOrCreatePlayerAsync(string fileName)
        {
            if (fileName == "LowPriorityAlarm.wav")
            {
                if (_lowAlarmPlayer == null)
                {
                    using Stream assetStream = await FileSystem.OpenAppPackageFileAsync(fileName);
                    var memoryStream = new MemoryStream();
                    await assetStream.CopyToAsync(memoryStream);
                    memoryStream.Position = 0;
                    _lowAlarmPlayer = AudioManager.Current.CreatePlayer(memoryStream);
                }
                return _lowAlarmPlayer;
            }

            if (_mediumAlarmPlayer == null)
            {
                using Stream assetStream = await FileSystem.OpenAppPackageFileAsync(fileName);
                var memoryStream = new MemoryStream();
                await assetStream.CopyToAsync(memoryStream);
                memoryStream.Position = 0;
                _mediumAlarmPlayer = AudioManager.Current.CreatePlayer(memoryStream);
            }
            return _mediumAlarmPlayer;
        }

        private static string ResolveSoundFile(AlarmPriority priority) => priority switch
        {
            AlarmPriority.Low => "LowPriorityAlarm.wav",
            AlarmPriority.Medium => "MediumPriorityAlarm.wav",
            _ => "LowPriorityAlarm.wav"
        };

        private void StopAlarmSoundIfNoUnacknowledgedAlarms()
        {
            if (!Rooms.Any(r => r.HasAlarm && !r.IsAcknowledged))
            {
                StopAlarmSound();
            }
        }

        private void StartAlarmSound(string fileName, int volume, int repeatIntervalMs)
        {
            // Genstart ikke loopet, hvis præcis denne alarmlyd allerede kører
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
            catch (TaskCanceledException)
            {
                // Forventet når alarmen kvitteres eller stoppes
            }
        }

        private async Task PlayAlarmBurstAsync(string fileName, int volume)
        {
            try
            {
                IAudioPlayer? player = await GetOrCreatePlayerAsync(fileName);
                if (player == null)
                {
                    return;
                }

                _alarmPlayer = player;
                _alarmPlayer.Stop();
                _alarmPlayer.Seek(0);
                _alarmPlayer.Volume = Math.Clamp(volume / 100.0, 0.0, 1.0);
                _alarmPlayer.Play();
                Debug.WriteLine($"[AUDIO] Afspiller nu: {fileName} (IsPlaying={_alarmPlayer.IsPlaying}, Duration={_alarmPlayer.Duration})");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AUDIO FEJL] {fileName}: {ex}");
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

        private int _pendingUiUpdates = 0;

        public void Update(MonitoringData data)
        {
            int queueDepth = Interlocked.Increment(ref _pendingUiUpdates);
            long queuedAtMs = Stopwatch.GetTimestamp();

            if (MainThread.IsMainThread)
            {
                SetValues(data, queueDepth, queuedAtMs);
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() => SetValues(data, queueDepth, queuedAtMs));
            }
        }

        private void SetValues(MonitoringData data, int queueDepth, long queuedAtMs)
        {
            PatientRoomViewModel? room = GetRoom(data.RoomNumber);
            if (room is null)
            {
                Interlocked.Decrement(ref _pendingUiUpdates);
                return;
            }

            double waitMs = Stopwatch.GetElapsedTime(queuedAtMs).TotalMilliseconds;
            long startWork = Stopwatch.GetTimestamp();

            room.CurrentPrv = data.PrvMs;
            room.CurrentHeartRate = data.HeartRateBpm;
            room.AlarmPriority = data.Priority;
            SortRooms();

            if (data.Priority == AlarmPriority.None)
            {
                bool hadAlarm = room.HasAlarm;
                room.HasAlarm = false;
                room.IsSnoozed = data.IsSnoozed;
                if (hadAlarm)
                {
                    StopAlarmSoundIfNoUnacknowledgedAlarms();
                }
            }

            UpdateDeviceCounts();

            Debug.WriteLine($"[UI SET] {DateTime.Now:HH:mm:ss.fff} | R{data.RoomNumber} | PRV={data.PrvMs:F1} | HR={data.HeartRateBpm:F1} | Prio={data.Priority}");
            double workMs = Stopwatch.GetElapsedTime(startWork).TotalMilliseconds;
            int remaining = Interlocked.Decrement(ref _pendingUiUpdates);

            if (waitMs > 50 || workMs > 20 || remaining > 2)
            {
                Debug.WriteLine($"[UI LAG Stue {data.RoomNumber}] Ventetid={waitMs:F1} ms | UI-tid={workMs:F1} ms | Kø={remaining}");
            }

            Debug.WriteLine($"[DATA] Stue {data.RoomNumber} | PRV={data.PrvMs:F1} | Puls={data.HeartRateBpm:F1} | Prio={data.Priority} | Snooze={data.IsSnoozed}");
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
        private void StopAlarmSound()
        {
            Debug.WriteLine($"[AUDIO STOP] Stopper aktiv lyd: {_activeAlarmFile}");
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
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}