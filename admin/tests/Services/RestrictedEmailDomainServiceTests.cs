using admin.Services;
using Azure;
using Azure.Data.Tables;
using Azure.Data.Tables.Models;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Moq;

namespace admin.Tests.Services;

public class RestrictedEmailDomainServiceTests
{
	[Fact]
	public async Task AddAsync_NormalizesDomainAndRecordsReviewMetadata()
	{
		var client = new Mock<TableClient>();
		RestrictedEmailDomainEntity? saved = null;
		client.Setup(x => x.CreateIfNotExistsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(Mock.Of<Response<TableItem>>());
		client.Setup(x => x.UpsertEntityAsync(
				It.IsAny<RestrictedEmailDomainEntity>(),
				TableUpdateMode.Replace,
				It.IsAny<CancellationToken>()))
			.Callback<RestrictedEmailDomainEntity, TableUpdateMode, CancellationToken>(
				(entity, _, _) => saved = entity)
			.ReturnsAsync(Mock.Of<Response>());
		var service = CreateService(client);

		var result = await service.AddAsync(
			" Example.COM ",
			"  550 spam detected  ",
			new DateOnly(2026, 12, 8),
			CancellationToken.None);

		Assert.True(result);
		Assert.NotNull(saved);
		Assert.Equal("example.com", saved.RowKey);
		Assert.Equal("example.com", saved.domain);
		Assert.Equal("550 spam detected", saved.reason);
		Assert.Equal(new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero), saved.reviewAt);
		Assert.NotNull(saved.startedAt);
	}

	[Fact]
	public async Task AddAsync_RejectsInvalidDomainWithoutWriting()
	{
		var client = new Mock<TableClient>();
		var service = CreateService(client);

		var result = await service.AddAsync(
			"user@example.com",
			"spam response",
			new DateOnly(2026, 12, 8),
			CancellationToken.None);

		Assert.False(result);
		client.Verify(x => x.UpsertEntityAsync(
			It.IsAny<RestrictedEmailDomainEntity>(),
			It.IsAny<TableUpdateMode>(),
			It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task UnblockAsync_RequiresExplicitReview()
	{
		var client = new Mock<TableClient>();
		var service = CreateService(client);

		var result = await service.UnblockAsync("example.com", false, CancellationToken.None);

		Assert.False(result);
		client.Verify(x => x.DeleteEntityAsync(
			It.IsAny<string>(),
			It.IsAny<string>(),
			It.IsAny<ETag>(),
			It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task UnblockAsync_DeletesNormalizedDomainAfterReview()
	{
		var client = new Mock<TableClient>();
		client.Setup(x => x.DeleteEntityAsync(
				"restricted",
				"example.com",
			It.IsAny<ETag>(),
				It.IsAny<CancellationToken>()))
			.ReturnsAsync(Mock.Of<Response>());
		var service = CreateService(client);

		var result = await service.UnblockAsync("EXAMPLE.com", true, CancellationToken.None);

		Assert.True(result);
		client.VerifyAll();
	}

	private static RestrictedEmailDomainService CreateService(Mock<TableClient> client)
	{
		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient("restricteddomainTableClient"))
			.Returns(client.Object);
		return new RestrictedEmailDomainService(factory.Object);
	}
}
