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
			client => client.QueryAsync<LocationBatchEntity>(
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
		Assert.Equal("0-21", assignment.PartitionKey);
		Assert.Equal("FR|Paris", assignment.RowKey);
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
		// One day, capacity 1 per slot, same target slot (21): the first processed location gets
		// the target slot, the second the earlier slot, the third the later slot.
		var fixture = new BatchServiceFixture(
		[
			Location("B", "1", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60),
			Location("A", "2", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60),
			Location("A", "1", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60),
		]);

		await fixture.Service.CreateBatches(1, 1.0, CancellationToken.None);

		var slots = fixture.UpsertedAssignments.ToDictionary(assignment => assignment.RowKey, assignment => assignment.slot_index);
		Assert.Equal(21, slots["A|1"]);
		Assert.Equal(20, slots["A|2"]);
		Assert.Equal(22, slots["B|1"]);
	}

	[Fact]
	public async Task CreateBatches_IgnoresLegacyRowsForAssignmentsAndLoads()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)],
			[LegacyAssignment("FR", "Paris", slotIndex: 21, dayIndex: 0)]);

		var result = await fixture.Service.CreateBatches(3, 1.0, CancellationToken.None);

		Assert.Equal(1, result);
		var assignment = Assert.Single(fixture.UpsertedAssignments);
		Assert.Equal(("0-21", "FR|Paris"), (assignment.PartitionKey, assignment.RowKey));
		Assert.Empty(fixture.DeletedKeys);
	}

	[Fact]
	public async Task BuildBatches_OnRebuild_KeepsUnchangedRowsAndDeletesStaleAndLegacyRows()
	{
		var fixture = new BatchServiceFixture(
			[Location("FR", "Paris", utcOffsetMinutes: 60, preferredLocalTimeMinutes: 8 * 60)],
			[
				Assignment("FR|Paris", slotIndex: 21, dayIndex: 0),
				Assignment("FR|Gone", slotIndex: 5, dayIndex: 0),
				LegacyAssignment("FR", "Old", slotIndex: 3, dayIndex: 0),
			]);

		var result = await fixture.Service.BuildBatches(1, 1.2, rebuildAllBatches: true, CancellationToken.None);

		Assert.Equal(1, result.AssignedCount);
		Assert.Empty(fixture.UpsertedAssignments);
		Assert.Equal(
			[("0-5", "FR|Gone"), ("FR", "Old")],
			fixture.DeletedKeys.Order());
	}

	[Fact]
	public async Task BuildBatches_OnRebuild_WithNoLocations_DeletesAllRows()
	{
		var fixture = new BatchServiceFixture(
			assignments: [Assignment("FR|Gone", slotIndex: 5, dayIndex: 0)]);

		var result = await fixture.Service.BuildBatches(1, 1.2, rebuildAllBatches: true, CancellationToken.None);

		Assert.Equal(0, result.AssignedCount);
		Assert.Equal([("0-5", "FR|Gone")], fixture.DeletedKeys);
	}

	[Fact]
	public async Task BuildBatches_WritesTransactionsOfAtMost100RowsInOnePartition()
	{
		// 250 stale rows in one batch partition, 3 locations spread over other partitions
		var fixture = new BatchServiceFixture(
			[Location("FR", "A"), Location("FR", "B"), Location("FR", "C")],
			Enumerable.Range(0, 250).Select(i => Assignment($"FR|Gone{i}", slotIndex: 5, dayIndex: 0)));

		await fixture.Service.BuildBatches(1, 1.2, rebuildAllBatches: true, CancellationToken.None);

		Assert.Equal(250, fixture.DeletedKeys.Count);
		Assert.Equal(3, fixture.UpsertedAssignments.Count);
		Assert.All(fixture.Transactions, transaction =>
		{
			Assert.InRange(transaction.Count, 1, 100);
			Assert.Single(transaction.Select(action => action.Entity.PartitionKey).Distinct());
		});
		Assert.Equal(
			[50, 100, 100],
			fixture.Transactions
				.Where(transaction => transaction[0].Entity.PartitionKey == "0-5")
				.Select(transaction => transaction.Count)
				.Order());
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
				new("Load existing batches", 100),
				new("Assign locations to batches", 1100),
			],
		};

		var result = JsonSerializer.Deserialize<BatchBuildDiagnostics>(JsonSerializer.Serialize(diagnostics));

		Assert.NotNull(result);
		Assert.True(result.RebuildAllBatches);
		Assert.Equal(diagnostics.TotalMilliseconds, result.TotalMilliseconds);
		Assert.Collection(
			result.Steps,
			step => Assert.Equal("Load existing batches", step.Name),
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

	private static LocationBatchEntity Assignment(string id, int slotIndex, int dayIndex) =>
		new()
		{
			PartitionKey = LocationBatchEntity.ToPartitionKey(dayIndex, slotIndex),
			RowKey = id,
			slot_index = slotIndex,
			day_index = dayIndex,
		};

	// Format before batches were keyed by "{day}-{slot}": one row per location, keyed like the location
	private static LocationBatchEntity LegacyAssignment(string partitionKey, string rowKey, int slotIndex, int dayIndex) =>
		new()
		{
			PartitionKey = partitionKey,
			RowKey = rowKey,
			slot_index = slotIndex,
			day_index = dayIndex,
		};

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
				.Setup(client => client.QueryAsync<LocationBatchEntity>(
					It.IsAny<string>(),
					It.IsAny<int?>(),
					It.IsAny<IEnumerable<string>>(),
					It.IsAny<CancellationToken>()))
				.Returns(AsAsyncPageable(assignmentRows));

			LocationBatchClient
				.Setup(client => client.SubmitTransactionAsync(
					It.IsAny<IEnumerable<TableTransactionAction>>(),
					It.IsAny<CancellationToken>()))
				.Callback<IEnumerable<TableTransactionAction>, CancellationToken>((actions, _) =>
				{
					lock (Transactions)
					{
						Transactions.Add(actions.ToList());
					}
				})
				.ReturnsAsync(Response.FromValue<IReadOnlyList<Response>>([], Mock.Of<Response>()));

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
		public List<List<TableTransactionAction>> Transactions { get; } = [];

		public List<LocationBatchEntity> UpsertedAssignments => Transactions
			.SelectMany(transaction => transaction)
			.Where(action => action.ActionType == TableTransactionActionType.UpsertReplace)
			.Select(action => (LocationBatchEntity)action.Entity)
			.ToList();

		public List<(string PartitionKey, string RowKey)> DeletedKeys => Transactions
			.SelectMany(transaction => transaction)
			.Where(action => action.ActionType == TableTransactionActionType.Delete)
			.Select(action => (action.Entity.PartitionKey, action.Entity.RowKey))
			.ToList();
		public RecordingLogger<BatchService> Logger { get; } = new();
		public BatchService Service { get; }

		private static AsyncPageable<T> AsAsyncPageable<T>(IEnumerable<T> values) where T : notnull =>
			AsyncPageable<T>.FromPages([
				Page<T>.FromValues(values.ToList(), null, Mock.Of<Response>()),
			]);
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
