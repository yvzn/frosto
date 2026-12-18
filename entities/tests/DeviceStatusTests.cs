using Xunit;
using Frosto.Entities;

namespace entities_tests;

public class DeviceStatusTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-06-01T12:00:00Z");

    [Fact]
    public void RecentlySeenWithPushId_IsActive()
    {
        var device = new DeviceEntity { fcmToken = "fid-synthetic", lastSeen = Now.AddDays(-1) };

        Assert.Equal(DeviceStatus.Active, device.GetStatus(Now));
        Assert.True(device.IsActive(Now));
    }

    [Fact]
    public void SeenExactlyAtEndOfActivePeriod_IsActive()
    {
        var device = new DeviceEntity { fcmToken = "fid-synthetic", lastSeen = Now - DeviceEntity.ActivePeriod };

        Assert.Equal(DeviceStatus.Active, device.GetStatus(Now));
    }

    [Fact]
    public void NotSeenForLongerThanActivePeriod_IsStale()
    {
        var device = new DeviceEntity { fcmToken = "fid-synthetic", lastSeen = Now - DeviceEntity.ActivePeriod - TimeSpan.FromSeconds(1) };

        Assert.Equal(DeviceStatus.Stale, device.GetStatus(Now));
        Assert.False(device.IsActive(Now));
    }

    [Fact]
    public void PushIdWithoutLastSeen_IsStale()
    {
        var device = new DeviceEntity { fcmToken = "fid-synthetic" };

        Assert.Equal(DeviceStatus.Stale, device.GetStatus(Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithoutPushId_IsNoPush(string? fcmToken)
    {
        var device = new DeviceEntity { fcmToken = fcmToken, lastSeen = Now };

        Assert.Equal(DeviceStatus.NoPush, device.GetStatus(Now));
        Assert.False(device.IsActive(Now));
    }
}
