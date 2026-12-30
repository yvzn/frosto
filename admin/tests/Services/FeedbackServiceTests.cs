using admin.Models;
using admin.Services;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Moq;

namespace admin.Tests.Services;

public class FeedbackServiceTests
{
	[Fact]
	public async Task List_MapsLegacyCommentFreeFeedbackToArchive()
	{
		var client = new Mock<TableClient>();
		var entities = new[]
		{
			new FeedbackEntity { PartitionKey = "p", RowKey = "1", text = "  " },
			new FeedbackEntity { PartitionKey = "p", RowKey = "2", text = "A comment" },
			new FeedbackEntity { PartitionKey = "p", RowKey = "3", text = "", archived = false, triageStatus = "new" },
		};
		client.Setup(x => x.QueryAsync(It.IsAny<System.Linq.Expressions.Expression<Func<FeedbackEntity, bool>>>(), null, null, It.IsAny<CancellationToken>()))
			.Returns(AsyncPageable<FeedbackEntity>.FromPages([Page<FeedbackEntity>.FromValues(entities, null, Mock.Of<Response>())]));
		var feedback = await CreateService(client).GetFeedbackAsync(CancellationToken.None);
		Assert.True(feedback[0].Archived);
		Assert.True(feedback[1].NeedsTriage);
		Assert.True(feedback[2].NeedsTriage);
		Assert.Equal(2, feedback.Count(x => x.NeedsAttention));
	}

	[Fact]
	public async Task Update_PreservesLegacyDateAndUsesETagWithMerge()
	{
		var date = DateTimeOffset.UtcNow.AddDays(-12);
		var etag = new ETag("test-etag");
		var entity = new FeedbackEntity { PartitionKey = "p", RowKey = "r", text = "comment", email = "test@example.com", consent = true, Timestamp = date, ETag = etag };
		var client = new Mock<TableClient>();
		client.Setup(x => x.GetEntityAsync<FeedbackEntity>("p", "r", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Response.FromValue(entity, Mock.Of<Response>()));
		TableEntity? saved = null;
		client.Setup(x => x.UpdateEntityAsync(It.IsAny<TableEntity>(), etag, TableUpdateMode.Merge, It.IsAny<CancellationToken>()))
			.Callback<TableEntity, ETag, TableUpdateMode, CancellationToken>((value, _, _, _) => saved = value)
			.ReturnsAsync(Mock.Of<Response>());
		var feedback = new Feedback { Id = ("p", "r").ToId() };
		await CreateService(client).UpdateAsync(feedback.Id, "triage", true, true, CancellationToken.None);

		Assert.NotNull(saved);
		Assert.Equal(date, saved.GetDateTimeOffset("submittedAt"));
		Assert.Equal("NeedsReply", saved.GetString("replyStatus"));
		Assert.Equal("Saved", saved.GetString("ideaStatus"));
		Assert.False(saved.ContainsKey("email"));
		client.VerifyAll();
	}

	[Fact]
	public async Task Update_SurfacesConcurrentModification()
	{
		var etag = new ETag("original");
		var client = new Mock<TableClient>();
		client.Setup(x => x.GetEntityAsync<FeedbackEntity>("p", "r", null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(Response.FromValue(new FeedbackEntity
			{
				PartitionKey = "p", RowKey = "r", text = "comment", email = "test@example.com", consent = true, Timestamp = DateTimeOffset.UtcNow, ETag = etag,
			}, Mock.Of<Response>()));
		client.Setup(x => x.UpdateEntityAsync(It.IsAny<TableEntity>(), etag, TableUpdateMode.Merge, It.IsAny<CancellationToken>()))
			.ThrowsAsync(new RequestFailedException(412, "Changed"));
		var exception = await Assert.ThrowsAsync<RequestFailedException>(() =>
			CreateService(client).UpdateAsync(("p", "r").ToId(), "triage", true, false, CancellationToken.None));
		Assert.Equal(412, exception.Status);
	}

	[Fact]
	public async Task Restore_DoesNotOverwriteExistingFeedback()
	{
		var client = new Mock<TableClient>();
		client.Setup(x => x.AddEntityAsync(It.IsAny<FeedbackEntity>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new RequestFailedException(409, "Already exists"));
		var feedback = new Feedback { Id = ("p", "r").ToId(), SubmittedAt = DateTimeOffset.UtcNow };
		var exception = await Assert.ThrowsAsync<RequestFailedException>(() =>
			CreateService(client).RestoreAsync(feedback, CancellationToken.None));
		Assert.Equal(409, exception.Status);
	}

	[Theory]
	[InlineData(-31, false)]
	[InlineData(-1, true)]
	public async Task Restore_DoesNotResurrectExpiredEmail(int days, bool keepsEmail)
	{
		var client = new Mock<TableClient>();
		FeedbackEntity? saved = null;
		client.Setup(x => x.AddEntityAsync(It.IsAny<FeedbackEntity>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackEntity, CancellationToken>((value, _) => saved = value)
			.ReturnsAsync(Mock.Of<Response>());
		var feedback = new Feedback { Id = ("p", "r").ToId(), Email = "test@example.com", Consent = true, SubmittedAt = DateTimeOffset.UtcNow.AddDays(days), Duration = 600, Triaged = true, Reply = ReplyState.Replied, Idea = IdeaState.Done, Archived = true };
		await CreateService(client).RestoreAsync(feedback, CancellationToken.None);

		Assert.NotNull(saved);
		Assert.Equal(keepsEmail ? "test@example.com" : null, saved.email);
		Assert.Equal(600, saved.duration);
		Assert.Equal("Replied", saved.replyStatus);
		Assert.True(saved.archived);
	}

	private static FeedbackService CreateService(Mock<TableClient> client)
	{
		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient("feedbackTableClient")).Returns(client.Object);
		return new FeedbackService(factory.Object);
	}
}
