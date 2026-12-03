using Azure;
using Azure.Data.Tables;
using admin.Models;
using admin.Services;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;
using Moq;
using System.Text.Json;

namespace admin.Tests.Services;

public class BatchServiceTests
{
	[Fact]
	public async Task CreateBatches_WithNoLocations_ReturnsZeroWithoutCreatingAssignments()
	{
		var fixture = new BatchServiceFixture();

		var result = await fixture.Service.CreateBatches(3, 1.2, CancellationToken.None);

		Assert.Equal(0, result);
		Assert.Empty(fixture.UpsertedAssignments);
		fixture.LocationBatchClient.Verify(
			client => client.QueryAsync<TableEntity>(
				It.IsAny<string>(),
				It.IsAny<int?>(),
				It.IsAny<IEnumerable<string>>(),
				It.IsAny<CancellationToken>()),
			Times.Never);
	}

	[Fact]
	public async Task CreateBatches_WhenPreferredLocalTimeIsSet_UsesItForTargetSlot()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)]);

		var result = await fixture.Service.CreateBatches(3, 1.2, CancellationToken.None);

		var assignment = Assert.Single(fixture.UpsertedAssignments);
		Assert.Equal(0, assignment.day_index);
		Assert.Equal(21, assignment.slot_index);
		Assert.Equal("FR", assignment.PartitionKey);
		Assert.Equal("Paris", assignment.RowKey);
		Assert.Equal(1, result);
	}

	[Fact]
	public async Task CreateBatches_WhenPreferredLocalTimeIsUnset_UsesHashJitterFallback()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris")]);

		await fixture.Service.CreateBatches(3, 1.2, CancellationToken.None);

		Assert.Equal(15, Assert.Single(fixture.UpsertedAssignments).slot_index);
	}

	[Fact]
	public async Task CreateBatches_NormalizesTargetUtcTimeAcrossMidnight()
	{
		var fixture = new BatchServiceFixture(
			[Location("US", "NewYork", utcOffsetMinutes: 300, preferredLocalTimeMinutes: 2 * 60)]);

		await fixture.Service.CreateBatches(2, 1.2, CancellationToken.None);

		Assert.Equal(63, Assert.Single(fixture.UpsertedAssignments).slot_index);
	}

	[Fact]
	public async Task CreateBatches_PrefersLessLoadedCandidateSlotForTheAssignedDay()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)],
			[Assignment("existing|location", slotIndex: 21, dayIndex: 0)]);

		await fixture.Service.CreateBatches(3, 1.2, CancellationToken.None);

		Assert.Equal(20, Assert.Single(fixture.UpsertedAssignments).slot_index);
	}

	[Fact]
	public async Task CreateBatches_WhenCandidateSlotsAreRestricted_DoesNotUseSlotsOutsideWindow()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)],
			Enumerable.Range(9, 15)
				.Select(slot => Assignment($"existing|{slot}", slot, 0)));

		await fixture.Service.CreateBatches(3, 1.0, CancellationToken.None);

		Assert.Equal(0, Assert.Single(fixture.UpsertedAssignments).slot_index);
		Assert.Contains(fixture.Logger.Entries, entry => entry.Level == LogLevel.Warning);
	}

	[Fact]
	public async Task CreateBatches_WhenAllCandidateSlotsAreOverloaded_FallsBackAndLogsWarning()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)],
			Enumerable.Range(3, 37)
				.Select(slot => Assignment($"existing|{slot}", slot, 0)));

		await fixture.Service.CreateBatches(3, 1.0, CancellationToken.None);

		Assert.Equal(0, Assert.Single(fixture.UpsertedAssignments).slot_index);
		Assert.Contains(fixture.Logger.Entries, entry =>
			entry.Level == LogLevel.Warning &&
			entry.Message.Contains("All candidate slots over capacity", StringComparison.Ordinal));
	}

	[Fact]
	public async Task CreateBatches_ProcessesUnassignedLocationsInStableIdOrder()
	{
		var fixture = new BatchServiceFixture(
		[
			Location("B", "1"),
			Location("A", "2"),
			Location("A", "1"),
		]);

		await fixture.Service.CreateBatches(2, 1.2, CancellationToken.None);

		Assert.Collection(
			fixture.UpsertedAssignments,
			assignment => Assert.Equal(("A", "1"), (assignment.PartitionKey, assignment.RowKey)),
			assignment => Assert.Equal(("A", "2"), (assignment.PartitionKey, assignment.RowKey)),
			assignment => Assert.Equal(("B", "1"), (assignment.PartitionKey, assignment.RowKey)));
	}

	[Fact]
	public async Task CreateBatches_OnRerun_DoesNotReplaceExistingAssignments()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris")],
			[Assignment("FR|Paris", slotIndex: 12, dayIndex: 0)]);

		var result = await fixture.Service.CreateBatches(3, 1.2, CancellationToken.None);

		Assert.Equal(0, result);
		Assert.Empty(fixture.UpsertedAssignments);
	}

	[Fact]
	public void CalculateTargetLocalMinutes_WhenPreferenceIsSet_ReturnsPreference()
	{
		var result = BatchService.CalculateTargetLocalMinutes("France|Paris", 510);

		Assert.Equal(510, result);
	}

	[Fact]
	public void CalculateTargetLocalMinutes_WhenPreferenceIsUnset_UsesHashJitterFallback()
	{
		const string locationId = "France|Paris";
		uint jitterHash = BatchService.StableHash(locationId + ":slot");
		int jitterMinutes = (int)(jitterHash % 120);

		var result = BatchService.CalculateTargetLocalMinutes(locationId, null);

		Assert.Equal(7 * 60 - jitterMinutes, result);
	}

	[Fact]
	public void BatchBuildDiagnostics_SurvivesTempDataSerialization()
	{
		BatchBuildDiagnostics diagnostics = new()
		{
			RebuildAllBatches = true,
			TotalMilliseconds = 1234.5,
			Steps =
			[
				new("Delete existing batches", 100),
				new("Assign locations to batches", 1100),
			],
		};

		var result = JsonSerializer.Deserialize<BatchBuildDiagnostics>(JsonSerializer.Serialize(diagnostics));

		Assert.NotNull(result);
		Assert.True(result.RebuildAllBatches);
		Assert.Equal(diagnostics.TotalMilliseconds, result.TotalMilliseconds);
		Assert.Collection(
			result.Steps,
			step => Assert.Equal("Delete existing batches", step.Name),
			step => Assert.Equal("Assign locations to batches", step.Name));
	}

	private static LocationEntity Location(
		string partitionKey,
		string rowKey,
		int? utcOffsetMinutes = null,
		int? preferredLocalTimeMinutes = null) =>
		new()
		{
			PartitionKey = partitionKey,
			RowKey = rowKey,
			utc_offset_minutes = utcOffsetMinutes,
			preferred_local_time_minutes = preferredLocalTimeMinutes,
		};

	private static LocationBatchEntity Assignment(string id, int slotIndex, int dayIndex)
	{
		var (partitionKey, rowKey) = id.Split('|', 2) is [var partition, var row]
			? (partition, row)
			: throw new ArgumentException("The assignment ID must contain '|'.", nameof(id));

		return new LocationBatchEntity
		{
			PartitionKey = partitionKey,
			RowKey = rowKey,
			slot_index = slotIndex,
			day_index = dayIndex,
		};
	}

	private sealed class BatchServiceFixture
	{
		public BatchServiceFixture(
			IEnumerable<LocationEntity>? locations = null,
			IEnumerable<LocationBatchEntity>? assignments = null)
		{
			var locationRows = locations?.ToList() ?? [];
			var assignmentRows = assignments?.ToList() ?? [];

			ValidLocationClient
				.Setup(client => client.QueryAsync<LocationEntity>(
					It.IsAny<string>(),
					It.IsAny<int?>(),
					It.IsAny<IEnumerable<string>>(),
					It.IsAny<CancellationToken>()))
				.Returns(AsAsyncPageable(locationRows));

			LocationBatchClient
				.Setup(client => client.QueryAsync<TableEntity>(
					It.IsAny<string>(),
					It.IsAny<int?>(),
					It.IsAny<IEnumerable<string>>(),
					It.IsAny<CancellationToken>()))
				.Returns(AsAsyncPageable<TableEntity>(assignmentRows.Select(row =>
					new TableEntity(row.PartitionKey, row.RowKey))));

			LocationBatchClient
				.Setup(client => client.QueryAsync<LocationBatchEntity>(
					It.IsAny<string>(),
					It.IsAny<int?>(),
					It.IsAny<IEnumerable<string>>(),
					It.IsAny<CancellationToken>()))
				.Returns(AsAsyncPageable(assignmentRows));

			LocationBatchClient
				.Setup(client => client.UpsertEntityAsync(
					It.IsAny<LocationBatchEntity>(),
					TableUpdateMode.Replace,
					It.IsAny<CancellationToken>()))
				.Callback<LocationBatchEntity, TableUpdateMode, CancellationToken>(
					(entity, _, _) => UpsertedAssignments.Add(Clone(entity)))
				.ReturnsAsync(Mock.Of<Response>());

			var factory = new Mock<IAzureClientFactory<TableClient>>();
			factory
				.Setup(clientFactory => clientFactory.CreateClient("validlocationTableClient"))
				.Returns(ValidLocationClient.Object);
			factory
				.Setup(clientFactory => clientFactory.CreateClient("locationbatchTableClient"))
				.Returns(LocationBatchClient.Object);

			Service = new BatchService(factory.Object, Logger);
		}

		public Mock<TableClient> ValidLocationClient { get; } = new();
		public Mock<TableClient> LocationBatchClient { get; } = new();
		public List<LocationBatchEntity> UpsertedAssignments { get; } = [];
		public RecordingLogger<BatchService> Logger { get; } = new();
		public BatchService Service { get; }

		private static AsyncPageable<T> AsAsyncPageable<T>(IEnumerable<T> values) where T : notnull =>
			AsyncPageable<T>.FromPages([
				Page<T>.FromValues(values.ToList(), null, Mock.Of<Response>()),
			]);

		private static LocationBatchEntity Clone(LocationBatchEntity entity) =>
			new()
			{
				PartitionKey = entity.PartitionKey,
				RowKey = entity.RowKey,
				slot_index = entity.slot_index,
				day_index = entity.day_index,
			};
	}

	private sealed class RecordingLogger<T> : ILogger<T>
	{
		public List<(LogLevel Level, string Message)> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(
			LogLevel logLevel,
			EventId eventId,
			TState state,
			Exception? exception,
			Func<TState, Exception?, string> formatter) =>
			Entries.Add((logLevel, formatter(state, exception)));
	}
}
