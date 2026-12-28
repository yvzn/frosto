using admin.Models;
using admin.Services;

namespace admin.Tests.Services;

public class UnsubscribeAutomationServiceTests
{
	private static Location Loc(string lang = "fr") => new() { lang = lang };

	[Fact]
	public void BuildPlan_SingleMatchPerType_IsPossible_AndPrefersValidLocationLang()
	{
		var plan = UnsubscribeAutomationService.BuildPlan("a@b.c", "en", [Loc("fr")], [Loc()], [new User()]);

		Assert.True(plan.IsPossible);
		Assert.Equal("fr", plan.Lang);
		Assert.Single(plan.Users);
	}

	[Fact]
	public void BuildPlan_FallsBackToRequestLang()
	{
		var plan = UnsubscribeAutomationService.BuildPlan("a@b.c", "en", [], [Loc()], []);

		Assert.True(plan.IsPossible);
		Assert.Equal("en", plan.Lang);
	}

	[Fact]
	public void BuildPlan_Ambiguous_IsNotPossible()
	{
		var plan = UnsubscribeAutomationService.BuildPlan("a@b.c", null, [Loc(), Loc()], [], []);

		Assert.False(plan.IsPossible);
	}

	[Fact]
	public void BuildPlan_AllCities_TakesEveryMatch()
	{
		var plan = UnsubscribeAutomationService.BuildPlan("a@b.c", null, [Loc(), Loc()], [Loc(), Loc()], [], allCities: true);

		Assert.True(plan.IsPossible);
		Assert.Equal(2, plan.ValidLocations.Count);
		Assert.Equal(2, plan.Locations.Count);
	}

	[Fact]
	public void BuildPlan_NoMatch_IsNotPossible()
	{
		var plan = UnsubscribeAutomationService.BuildPlan("a@b.c", null, [], [], []);

		Assert.False(plan.IsPossible);
	}
}
