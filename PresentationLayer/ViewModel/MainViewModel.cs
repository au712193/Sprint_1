using Microsoft.Maui.ApplicationModel;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using BusinessLogic;

namespace PresentationLayer.ViewModel
{
    public class MainViewModel : IObserver, INotifyPropertyChanged
    {
        private const int ConnectedRoomNumber = 2;

        private string _departmentName = "Afsnit [NAVN]";
        private string _loggedInUser = "Afdelingslogin";
        private string _currentTime = DateTime.Now.ToString("HH:mm");

        public MainViewModel()
        {
            Rooms = new ObservableCollection<PatientRoomViewModel>
            {
                new PatientRoomViewModel(2)
                {
                    PatientName = "Patient [NAVN]",
                    IsConnected = true,
                    CurrentPrv = 34.5,
                    HasAlarm = true,
                    IsAcknowledged = false
                },

                new PatientRoomViewModel(3)
                {
                    PatientName = "Patient [NAVN]",
                    IsConnected = true,
                    CurrentPrv = 38.2,
                    HasAlarm = true,
                    IsAcknowledged = true
                },

                new PatientRoomViewModel(4)
                {
                    PatientName = "Patient [NAVN]",
                    IsConnected = false,
                    ConnectionDetails = "siden 12:41"
                },

                new PatientRoomViewModel(1)
                {
                    PatientName = "Patient [NAVN]",
                    IsConnected = true,
                    CurrentPrv = 51.1
                },

                new PatientRoomViewModel(5)
                {
                    PatientName = "Patient [NAVN]",
                    IsConnected = true,
                    CurrentPrv = 46.8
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

        public ObservableCollection<PatientRoomViewModel> Rooms
        {
            get;
        }

        public int ActiveDeviceCount =>
            Rooms.Count(room =>
                room.HasPatient && room.IsConnected);

        public int InactiveDeviceCount =>
            Rooms.Count(room => !room.IsConnected);

        public void Update(string status, double prv)
        {
            if (MainThread.IsMainThread)
            {
                SetValues(status, prv);
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    SetValues(status, prv);
                });
            }
        }

        private void SetValues(
            string newStatus,
            double newPrv)
        {
            PatientRoomViewModel? room =
                Rooms.FirstOrDefault(room =>
                    room.RoomNumber == ConnectedRoomNumber);

            if (room is null)
            {
                return;
            }

            room.CurrentPrv = newPrv;
            room.IsConnected = true;
            room.ConnectionDetails = string.Empty;

            bool alarmTriggered =
                newStatus.Equals(
                    "Alarm",
                    StringComparison.OrdinalIgnoreCase) ||
                newStatus.Equals(
                    "Tærskel overskredet",
                    StringComparison.OrdinalIgnoreCase);

            if (alarmTriggered && !room.HasAlarm)
            {
                room.HasAlarm = true;
                room.IsAcknowledged = false;
            }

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
                OnPropertyChanged(nameof(ActiveDeviceCount));
                OnPropertyChanged(nameof(InactiveDeviceCount));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}