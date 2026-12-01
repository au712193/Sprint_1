using BusinessLogic;

namespace PresentationLayer.ViewModel
{
    public interface IAlarmUiHandler
    {
        void ApplyVisualAlarm(MainViewModel viewModel, int roomNumber, IAlarm alarm);
        void ApplyAuditiveAlarm(MainViewModel viewModel, int roomNumber, IAlarm alarm);
    }
}