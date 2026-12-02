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
		SetupMissingDomain(client);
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
			DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
			CancellationToken.None);

		Assert.Equal("example.com", result);
		Assert.NotNull(saved);
		Assert.Equal("example.com", saved.RowKey);
		Assert.Equal("example.com", saved.domain);
		Assert.Equal("550 spam detected", saved.reason);
		Assert.True(saved.reviewAt > DateTimeOffset.UtcNow);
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
			DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
			CancellationToken.None);

		Assert.Null(result);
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

		Assert.Null(result);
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

		Assert.Equal("example.com", result);
		client.VerifyAll();
	}

	[Fact]
	public async Task AddAsync_RejectsPastReviewDateWithoutWriting()
	{
		var client = new Mock<TableClient>();
		var service = CreateService(client);

		var result = await service.AddAsync(
			"example.com",
			"spam response",
			DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
			CancellationToken.None);

		Assert.Null(result);
		client.Verify(x => x.UpsertEntityAsync(
			It.IsAny<RestrictedEmailDomainEntity>(),
			It.IsAny<TableUpdateMode>(),
			It.IsAny<CancellationToken>()), Times.Never);
	}

	[Fact]
	public async Task AddAsync_WhenDomainExists_PreservesOriginalStartDate()
	{
		var originalStartedAt = DateTimeOffset.UtcNow.AddDays(-10);
		var client = new Mock<TableClient>();
		RestrictedEmailDomainEntity? saved = null;
		client.Setup(x => x.CreateIfNotExistsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(Mock.Of<Response<TableItem>>());
		client.Setup(x => x.GetEntityAsync<RestrictedEmailDomainEntity>(
				RestrictedEmailDomains.PartitionKey,
				"example.com",
				null,
				It.IsAny<CancellationToken>()))
			.ReturnsAsync(Response.FromValue(
				new RestrictedEmailDomainEntity
				{
					PartitionKey = RestrictedEmailDomains.PartitionKey,
					RowKey = "example.com",
					startedAt = originalStartedAt,
				},
				Mock.Of<Response>()));
		client.Setup(x => x.UpsertEntityAsync(
				It.IsAny<RestrictedEmailDomainEntity>(),
				TableUpdateMode.Replace,
				It.IsAny<CancellationToken>()))
			.Callback<RestrictedEmailDomainEntity, TableUpdateMode, CancellationToken>(
				(entity, _, _) => saved = entity)
			.ReturnsAsync(Mock.Of<Response>());
		var service = CreateService(client);

		var result = await service.AddAsync(
			"EXAMPLE.COM",
			"updated reason",
			DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7),
			CancellationToken.None);

		Assert.Equal("example.com", result);
		Assert.NotNull(saved);
		Assert.Equal(originalStartedAt, saved.startedAt);
	}

	private static RestrictedEmailDomainService CreateService(Mock<TableClient> client)
	{
		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient("restricteddomainTableClient"))
			.Returns(client.Object);
		return new RestrictedEmailDomainService(factory.Object);
	}

	private static void SetupMissingDomain(Mock<TableClient> client) =>
		client.Setup(x => x.GetEntityAsync<RestrictedEmailDomainEntity>(
				RestrictedEmailDomains.PartitionKey,
				"example.com",
				null,
				It.IsAny<CancellationToken>()))
			.ThrowsAsync(new RequestFailedException(404, "Not found"));
}
