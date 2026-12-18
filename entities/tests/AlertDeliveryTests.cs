using Xunit;
using Frosto.Entities;

namespace entities_tests;

public class AlertDeliveryTests
{
    [Fact]
    public void PushOnlyUserWithActiveDevice_GetsPushOnly()
        => Assert.Equal(AlertDelivery.Push, AppUserEntity.GetDelivery(AppUserEntity.ChannelsPush, hasActiveDevice: true));

    [Fact]
    public void PushOnlyUserWithoutActiveDevice_GetsEmail()
        => Assert.Equal(AlertDelivery.Email, AppUserEntity.GetDelivery(AppUserEntity.ChannelsPush, hasActiveDevice: false));

    [Fact]
    public void BothUserWithActiveDevice_GetsEmailAndPush()
        => Assert.Equal(AlertDelivery.EmailAndPush, AppUserEntity.GetDelivery(AppUserEntity.ChannelsBoth, hasActiveDevice: true));

    [Fact]
    public void BothUserWithoutActiveDevice_GetsEmail()
        => Assert.Equal(AlertDelivery.Email, AppUserEntity.GetDelivery(AppUserEntity.ChannelsBoth, hasActiveDevice: false));

    [Fact]
    public void WebsiteUser_GetsEmail()
        => Assert.Equal(AlertDelivery.Email, AppUserEntity.GetDelivery(null, hasActiveDevice: false));
}
