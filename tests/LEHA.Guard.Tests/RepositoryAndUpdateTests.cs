using LEHA.Guard.Core.Models;
using LEHA.Guard.Core.Services;
using LEHA.Guard.Core.Storage;
using Xunit;

namespace LEHA.Guard.Tests;

public sealed class RepositoryAndUpdateTests
{
    [Fact]
    public void SettingsAndEvidencePersistence_RoundTripsCleanly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "leha-guard-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var db = new DatabaseContext(Path.Combine(tempDir, "test.db"));
            var settingsRepo = new SettingsRepository(db);
            var settings = settingsRepo.Load();
            settings.GracePeriodSeconds = 9;
            settings.RetentionDays = 45;
            settingsRepo.Save(settings);

            var loaded = settingsRepo.Load();
            Assert.Equal(9, loaded.GracePeriodSeconds);
            Assert.Equal(45, loaded.RetentionDays);

            var evRepo = new EvidenceRepository(db);
            var session = new ProtectionSession { Mode = OperatingMode.DesktopGuard };
            evRepo.StartSession(session);
            long id = evRepo.AddEvent(new IntrusionEvent
            {
                SessionId = session.SessionId,
                TriggerType = "Mouse Activity",
                Details = "Mouse Click",
                DeviceState = "TEST-HOST"
            });
            Assert.True(id > 0);
            var events = evRepo.GetEvents(triggerFilter: "Mouse Activity");
            Assert.Single(events);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void UpdateService_VersionComparison_Works()
    {
        Assert.True(UpdateService.IsNewerVersion("1.0.0", "1.0.1", 100, 101));
        Assert.False(UpdateService.IsNewerVersion("1.0.0", "1.0.0", 100, 100));
        Assert.False(UpdateService.IsNewerVersion("1.2.0", "1.1.9", 120, 119));
    }
}
