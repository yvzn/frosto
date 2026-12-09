using Azure.Data.Tables;

namespace batch.Tests;

public class PurgeFeedbackEmailTests
{
	[Fact]
	public void PrepareForPurge_UsesSubmissionDateAndPreservesOtherColumns()
	{
		var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
		var submitted = cutoff.AddDays(-1);
		var entity = new TableEntity("p", "r")
		{
			Timestamp = DateTimeOffset.UtcNow,
			["submittedAt"] = submitted,
			["email"] = "test@example.com",
			["futureColumn"] = "preserved",
		};
		Assert.True(PurgeFeedbackEmail.PrepareForPurge(entity, cutoff));
		Assert.False(entity.ContainsKey("email"));
		Assert.Equal(submitted, entity.GetDateTimeOffset("submittedAt"));
		Assert.Equal("preserved", entity.GetString("futureColumn"));
	}

	[Fact]
	public void PrepareForPurge_LegacyTimestampIsCapturedBeforeUpdate()
	{
		var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
		var entity = new TableEntity("p", "r") { Timestamp = cutoff.AddDays(-1), ["email"] = "test@example.com" };
		Assert.True(PurgeFeedbackEmail.PrepareForPurge(entity, cutoff));
		Assert.Equal(entity.Timestamp, entity.GetDateTimeOffset("submittedAt"));
	}

	[Fact]
	public void PrepareForPurge_LeavesRecentEmailUntouched()
	{
		var cutoff = DateTimeOffset.UtcNow.AddDays(-30);
		var entity = new TableEntity("p", "r") { Timestamp = cutoff.AddDays(-1), ["submittedAt"] = cutoff.AddDays(1), ["email"] = "test@example.com" };
		Assert.False(PurgeFeedbackEmail.PrepareForPurge(entity, cutoff));
		Assert.Equal("test@example.com", entity.GetString("email"));
	}
}
