using admin.Services;

namespace admin.Tests.Services;

public class SignUpDiscardServiceTests
{
	[Fact]
	public void GetCleanUpEmails_NormalizesAndDeduplicatesUsers()
	{
		var result = SignUpDiscardService.GetCleanUpEmails(" First@Example.com , first@example.com,second@example.com ");

		Assert.Equal(["first@example.com", "second@example.com"], result);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData(" , ")]
	public void GetCleanUpEmails_ReturnsEmptyWhenNoUser(string? users)
	{
		Assert.Empty(SignUpDiscardService.GetCleanUpEmails(users));
	}
}
