using admin.Pages.Shared;
using admin.Services;
using Frosto.Entities;

namespace admin.Tests.Services;

public class AppDataServiceTests
{
	private readonly List<string> calls = [];

	private AppDataService CreateSut(int devices = 2, bool appUser = true, int codes = 1) => new(
		deleteDevices: (email, _) => { calls.Add($"devices:{email}"); return Task.FromResult(devices); },
		deleteAppUser: (email, _) => { calls.Add($"appuser:{email}"); return Task.FromResult(appUser); },
		deleteCodes: (email, _) => { calls.Add($"codes:{email}"); return Task.FromResult(codes); });

	[Fact]
	public async Task DeletesDevicesAppUserAndCodes_OfTheNormalizedEmail()
	{
		var deletion = await CreateSut().DeleteAsync(" App@Example.com ", CancellationToken.None);

		Assert.Equal(new AppDataDeletion(2, true, 1), deletion);
		Assert.Equal(["devices:app@example.com", "appuser:app@example.com", "codes:app@example.com"], calls);
		Assert.True(deletion.Any);
		Assert.Equal("2 devices, app account, 1 sign-in code", deletion.Describe());
	}

	[Fact]
	public async Task NothingToDelete_ForWebsiteUsers()
	{
		var deletion = await CreateSut(devices: 0, appUser: false, codes: 0).DeleteAsync("website@example.com", CancellationToken.None);

		Assert.False(deletion.Any);
		Assert.Equal("", deletion.Describe());
	}

	[Fact]
	public async Task NothingForAnEmptyEmail()
	{
		Assert.Equal(AppDataDeletion.Nothing, await CreateSut().DeleteAsync("  ", CancellationToken.None));
		Assert.Empty(calls);
	}

	[Theory]
	[InlineData(0, 0, false)]
	[InlineData(1, 0, true)]
	[InlineData(0, 1, true)]
	public void AppDataIsKept_WhileTheEmailIsInALocation(int validLocations, int locations, bool kept)
		=> Assert.Equal(kept, UnsubscribeEmailService.KeepsAppData(validLocations, locations));

	[Theory]
	[InlineData("app", "app")]
	[InlineData("site", "website")]
	[InlineData("post", "website")]
	[InlineData("", "—")]
	[InlineData(null, "—")]
	public void OriginLabel_TellsAppFromWebsite(string? origin, string label)
		=> Assert.Equal(label, UnsubscribeOrigin.Label(origin));
}
