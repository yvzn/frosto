using admin.Models;
using admin.Pages.Shared;
using Frosto.Entities;

namespace admin.Tests.Pages;

public class AlertDeliveryTextTests
{
	[Theory]
	[InlineData(AppUserEntity.ChannelsPush, "push only")]
	[InlineData(AppUserEntity.ChannelsBoth, "email + push")]
	[InlineData(null, "—")]
	public void ChannelsLabel_NamesTheChannel(string? channels, string label)
		=> Assert.Equal(label, AlertDeliveryText.ChannelsLabel(channels));

	[Theory]
	[InlineData(AlertDelivery.Push, "push only")]
	[InlineData(AlertDelivery.EmailAndPush, "email + push")]
	[InlineData(AlertDelivery.Email, "email only")]
	[InlineData(AlertDelivery.None, "none")]
	public void Label_NamesTheDelivery(AlertDelivery delivery, string label)
		=> Assert.Equal(label, AlertDeliveryText.Label(delivery));

	[Fact]
	public void Summary_AnswersHowAlertsGoOut()
	{
		var push = new AppUser(AppUserEntity.ChannelsPush, null, null);
		var both = new AppUser(AppUserEntity.ChannelsBoth, null, null);

		Assert.Equal("Alerts go by push only, to 1 active device.", AlertDeliveryText.Summary(push, AlertDelivery.Push, 1));
		Assert.Equal("Alerts go by email and by push, to 2 active devices.", AlertDeliveryText.Summary(both, AlertDelivery.EmailAndPush, 2));
		Assert.Equal("Alerts go by email only: no active device.", AlertDeliveryText.Summary(push, AlertDelivery.Email, 0));
		Assert.Equal("Alerts go by email only: no app account.", AlertDeliveryText.Summary(null, AlertDelivery.Email, 0));
	}

	[Fact]
	public void Summary_SaysWhenDeletionIsRequested()
	{
		var push = new AppUser(AppUserEntity.ChannelsPush, null, null, DateTimeOffset.UnixEpoch);
		var both = new AppUser(AppUserEntity.ChannelsBoth, null, null, DateTimeOffset.UnixEpoch);

		Assert.Equal(
			"No alerts: account deletion requested in the app, waiting for the unsubscribe request to be processed.",
			AlertDeliveryText.Summary(push, AlertDelivery.None, 0));
		Assert.Equal(
			"Alerts go by email only until the unsubscribe request is processed: account deletion requested in the app.",
			AlertDeliveryText.Summary(both, AlertDelivery.Email, 1));
	}

	[Fact]
	public void DeviceCount_ShowsActiveOfTotal()
		=> Assert.Equal("1 of 2 active", AlertDeliveryText.DeviceCount(1, 2));
}
