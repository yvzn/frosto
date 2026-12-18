using batch.Services;
using batch.Services.SendPush;
using Frosto.Entities;

namespace batch.Tests;

public class PushOnlyChannelTests
{
	private static AppRecipient Recipient(string email, string? channels, int activeDevices)
		=> new(
			email,
			channels is null ? null : new AppUserEntity { PartitionKey = email, RowKey = AppUserEntity.RowKeyValue, channels = channels },
			[.. Enumerable.Range(0, activeDevices).Select(i => new DeviceEntity { PartitionKey = email, RowKey = $"install-{i}" })]);

	[Fact]
	public void ExcludePushOnlyUsers_RemovesOnlyPushOnlyUsersReachedByPush()
	{
		var mailUsers = NotifyAtLocation2.ExcludePushOnlyUsers(
			["Pushed@Example.com", "no-device@example.com", "both@example.com", "website@example.com"],
			[
				Recipient("pushed@example.com", AppUserEntity.ChannelsPush, activeDevices: 1),
				Recipient("no-device@example.com", AppUserEntity.ChannelsPush, activeDevices: 0),
				Recipient("both@example.com", AppUserEntity.ChannelsBoth, activeDevices: 2),
				Recipient("website@example.com", null, activeDevices: 0),
			]);

		Assert.Equal(["no-device@example.com", "both@example.com", "website@example.com"], mailUsers);
	}

	[Theory]
	[InlineData("fr", "Vos alertes gel arrivent désormais par e-mail", "Lyon")]
	[InlineData("en", "Your frost alerts now come by email", "Lyon")]
	public void DeviceLostMail_IsInTheLanguageOfTheLocation_WithAnUnsubscribeLink(string lang, string subject, string city)
	{
		var (actualSubject, html, text) = DeviceLostFormatter.Format(lang, new LocationEntity { city = city });

		Assert.Equal(subject, actualSubject);
		Assert.Contains(city, html);
		Assert.Contains(city, text);
		Assert.Contains("<|unsubscribe_link|>", html);
		Assert.Contains("<|unsubscribe_link|>", text);
	}

	[Fact]
	public void DeviceLostMail_EncodesTheCityInHtml()
	{
		var (_, html, text) = DeviceLostFormatter.Format("fr", new LocationEntity { city = "<b>Paris</b>" });

		Assert.Contains("&lt;b&gt;Paris&lt;/b&gt;", html);
		Assert.Contains("<b>Paris</b>", text);
	}
}
