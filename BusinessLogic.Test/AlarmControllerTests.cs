using BusinessLogic;
using NUnit.Framework;

namespace BusinessLogic.Test;

[TestFixture]
public class AlarmControllerTests
{
    private AlarmController _controller;

    [SetUp]
    public void Setup()
    {
        _controller = new AlarmController();

        _controller.SetReferenceBaseline(
            referenceRmssdMs: 100,
            referenceHeartRateBpm: 60);
    }

    [Test]
    public void Evaluate_NormalValues_DoesNotTriggerAlarm()
    {
        _controller.Evaluate(currentSample: 6000, currentPrv: 80, currentHeartRate: 65);
        Assert.That(_controller.IsAlarmTriggered, Is.False);
        Assert.That(_controller.CurrentPriority, Is.EqualTo(AlarmController.AlarmPriority.None));
    }

    [Test]
    public void Evaluate_LowPrvOnly_TriggersLowAlarm()
    {
        _controller.Evaluate(0, 50, 60);

        _controller.Evaluate(6000, 50, 60);

        Assert.That(_controller.IsAlarmTriggered, Is.True);
        Assert.That(_controller.CurrentPriority,Is.EqualTo(AlarmController.AlarmPriority.Low));
    }


    [Test]
    public void Evaluate_HighHeartRateOnly_TriggersLowAlarm()
    {
        _controller.Evaluate(0, 100, 80);

        _controller.Evaluate(6000, 100, 80);

        Assert.That(_controller.IsAlarmTriggered, Is.True);
        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Low));
    }

    [Test]
    public void Evaluate_PrvAndHeartRateExceeded_TriggersMediumAlarm()
    {
        _controller.Evaluate(0, 50, 80);

        _controller.Evaluate(6000, 50, 80);

        Assert.That(_controller.IsAlarmTriggered, Is.True);
        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Medium));
    }

    [Test]
    public void Evaluate_UpgradesFromLowToMedium()
    {
        // RMSSD starter alarmen
        _controller.Evaluate(0, 50, 60);
        _controller.Evaluate(6000, 50, 60);

        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Low));

        // Puls bliver også forhøjet
        _controller.Evaluate(6001, 50, 80);

        // 30 sekunder senere
        _controller.Evaluate(12001, 50, 80);

        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Medium));
    }

    [Test]
    public void Evaluate_PrvBecomesNormal_TimerResets()
    {
        // Afvigelse starter
        _controller.Evaluate(0, 50, 60);

        // Stadig under grænse efter 25 sekunder
        _controller.Evaluate(5000, 50, 60);

        Assert.That(_controller.IsAlarmTriggered, Is.False);

        // Normal værdi => timer nulstilles
        _controller.Evaluate(5001, 80, 60);

        // Under grænse igen
        _controller.Evaluate(5002, 50, 60);

        // Kun ca. 20 sekunder efter genstart
        _controller.Evaluate(9000, 50, 60);

        Assert.That(_controller.IsAlarmTriggered, Is.False);

        // Først efter nye 30 sekunder må alarmen komme
        _controller.Evaluate(11002, 50, 60);

        Assert.That(_controller.IsAlarmTriggered, Is.True);
        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Low));
    }

    [Test]
    public void Evaluate_MediumAlarm_DoesNotDowngradeToLow()
    {
        // Begge parametre overskrider grænserne
        _controller.Evaluate(0, 50, 80); //Puls på 80 og PRV på 50

        // 30 sekunder senere -> Medium alarm
        _controller.Evaluate(6000, 50, 80);

        Assert.That(_controller.CurrentPriority,
            Is.EqualTo(AlarmController.AlarmPriority.Medium));

        // Pulsen bliver normal igen
        _controller.Evaluate(6001, 50, 60); //Puls på 60, normal igen.

        // RMSSD er stadig under grænsen
        _controller.Evaluate(12001, 50, 60); // RMSSD er stadig under grænsen.

        Assert.That(_controller.CurrentPriority, Is.EqualTo(AlarmController.AlarmPriority.Medium));

        Assert.That(_controller.IsAlarmTriggered, Is.True);
    }
}