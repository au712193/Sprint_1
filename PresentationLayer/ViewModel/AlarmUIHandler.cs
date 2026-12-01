using BusinessLogic;

namespace PresentationLayer.ViewModel
{
    public class AlarmUiHandler : IAlarmUiHandler
    {
        public void ApplyVisualAlarm(MainViewModel viewModel, int roomNumber, IAlarm alarm)
        {
            PatientRoomViewModel? room = viewModel.FindRoom(roomNumber);
            if (room is null) return;

            if (!alarm.IsActive)
            {
                room.HasAlarm = false;
                room.AlarmPriority = AlarmController.AlarmPriority.None;
                viewModel.SortRoomsList();
                return;
            }

            room.AlarmPriority = alarm.Priority;
            room.HasAlarm = true;
            room.IsAcknowledged = false;
            room.IsSnoozed = false;
            viewModel.SortRoomsList();
        }

        public void ApplyAuditiveAlarm(MainViewModel viewModel, int roomNumber, IAlarm alarm)
        {
            if (!alarm.IsActive)
            {
                viewModel.StopSoundIfNoUnacknowledgedAlarms();
                return;
            }

            if (alarm is AuditiveAlarm auditive)
            {
                string soundFile = auditive.Priority == AlarmController.AlarmPriority.Medium
                    ? "MediumPriorityAlarm.wav"
                    : "LowPriorityAlarm.wav";

                viewModel.PlayAlarmSound(soundFile, auditive.Volume, auditive.RepeatIntervalMs);
            }
        }
    }
}