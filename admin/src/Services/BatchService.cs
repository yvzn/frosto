using admin.Models;
using Azure;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace admin.Services;

public class BatchService(
	IAzureClientFactory<TableClient> azureClientFactory,
	ILogger<BatchService> logger)
{
	private readonly TableClient _locationBatchTableClient = azureClientFactory.CreateClient("locationbatchTableClient");
	private readonly TableClient _validLocationTableClient = azureClientFactory.CreateClient("validlocationTableClient");

	private const int SlotsPerDay = 72;

	// Azure Table Storage limit: at most 100 operations per transaction, all in the same partition.
	private const int MaxTransactionSize = 100;
	private const int MaxParallelTransactions = 8;

	internal async Task<int> CreateBatches(int periodInDays, double capacityGuardMultiplier, CancellationToken cancellationToken)
	{
		return (await BuildBatches(
			periodInDays,
			capacityGuardMultiplier,
			rebuildAllBatches: false,
			cancellationToken)).AssignedCount;
	}

	/// <summary>
	/// Assigns valid locations to a (day, slot) batch. Assignments are computed in memory, then only the
	/// differences with the stored batches are written, in transactions grouped by batch partition.
	/// With <paramref name="rebuildAllBatches"/>, every location is reassigned and the rows that are no longer
	/// needed (including rows in the legacy one-partition-per-country format) are deleted.
	/// </summary>
	internal async Task<BatchBuildResult> BuildBatches(
		int periodInDays,
		double capacityGuardMultiplier,
		bool rebuildAllBatches,
		CancellationToken cancellationToken)
	{
		var totalStopwatch = Stopwatch.StartNew();
		List<BatchBuildStepTiming> timings = [];

		var stopwatch = Stopwatch.StartNew();
		var allLocations = await GetValidLocationsAsync(cancellationToken);
		timings.Add(new("Load valid locations", stopwatch.Elapsed.TotalMilliseconds));

		if (allLocations.Count == 0 && !rebuildAllBatches)
		{
			return CompleteBatchBuildResult(0, rebuildAllBatches, timings, totalStopwatch);
		}

		stopwatch.Restart();
		var existingRows = await GetExistingBatchRowsAsync(cancellationToken);
		timings.Add(new("Load existing batches", stopwatch.Elapsed.TotalMilliseconds));

		stopwatch.Restart();
		// On rebuild, start from empty batches; otherwise keep the current assignments and their load.
		// Legacy rows (keyed by location instead of batch) are not kept: the batch function no longer reads them.
		List<LocationBatchEntity> keptRows = rebuildAllBatches
			? []
			: existingRows.Where(IsCurrentFormat).ToList();
		var newRows = AssignLocations(allLocations, keptRows, periodInDays, capacityGuardMultiplier);
		timings.Add(new("Assign locations to batches", stopwatch.Elapsed.TotalMilliseconds));

		stopwatch.Restart();
		var actions = GetChanges(existingRows, newRows, deleteUnmatchedRows: rebuildAllBatches);
		await SubmitTransactionsAsync(actions, cancellationToken);
		timings.Add(new("Save batches", stopwatch.Elapsed.TotalMilliseconds));

		return CompleteBatchBuildResult(newRows.Count, rebuildAllBatches, timings, totalStopwatch);
	}

	private List<LocationBatchEntity> AssignLocations(
		List<LocationWithBatchInfo> allLocations,
		List<LocationBatchEntity> keptRows,
		int periodInDays,
		double capacityGuardMultiplier)
	{
		var assignedIds = keptRows.Select(row => row.RowKey).ToHashSet(StringComparer.Ordinal);

		var unassigned = allLocations
			.Where(l => !assignedIds.Contains(l.Id))
			.OrderBy(l => l.Id)
			.ToList();

		// Pre-fill bucket load from kept assignments per day
		var bucketLoads = new int[periodInDays][];
		for (int d = 0; d < periodInDays; d++)
		{
			bucketLoads[d] = new int[SlotsPerDay];
		}

		foreach (var row in keptRows)
		{
			if (row.day_index >= 0 && row.day_index < periodInDays
				&& row.slot_index >= 0 && row.slot_index < SlotsPerDay)
			{
				bucketLoads[row.day_index][row.slot_index]++;
			}
		}

		int capacityLimit = (int)Math.Ceiling((double)allLocations.Count / (SlotsPerDay * (double)periodInDays));

		List<LocationBatchEntity> newRows = [];
		foreach (var location in unassigned)
		{
			var dayIndex = (int)(StableHash(location.Id) % (uint)periodInDays);

			int targetLocalMinutes = CalculateTargetLocalMinutes(location.Id, location.PreferredLocalTimeMinutes);
			int targetUtcMinutes = targetLocalMinutes - (location.UtcOffsetMinutes ?? 0);
			targetUtcMinutes = ((targetUtcMinutes % 1440) + 1440) % 1440;
			int targetSlotIndex = targetUtcMinutes / 20;

			int? bestSlot = null;
			double bestScore = double.NegativeInfinity;

			// Try offset 0 first, then prefer earlier slots (negative offsets) over later ones
			int[] offsets = [0, -1, +1, -2, +2, -3, -4, -5, -6, -7, -8, -9, -10, -11, -12];
			foreach (int offset in offsets)
			{
				int slot = ((targetSlotIndex + offset) % SlotsPerDay + SlotsPerDay) % SlotsPerDay;

				if (bucketLoads[dayIndex][slot] >= capacityLimit * capacityGuardMultiplier)
					continue;

				double loadScore = 1.0 - ((double)bucketLoads[dayIndex][slot] / capacityLimit);

				if (loadScore > bestScore)
				{
					bestScore = loadScore;
					bestSlot = slot;
				}
			}

			if (bestSlot is null)
			{
				logger.LogWarning(
					"All candidate slots over capacity for location {Id}. " +
					"Consider increasing N. Falling back to least-loaded slot.", location.Id);

				bestSlot = Enumerable.Range(0, SlotsPerDay)
					.OrderBy(s => bucketLoads[dayIndex][s])
					.First();
			}

			newRows.Add(new LocationBatchEntity
			{
				PartitionKey = LocationBatchEntity.ToPartitionKey(dayIndex, bestSlot.Value),
				RowKey = location.Id,
				slot_index = bestSlot.Value,
				day_index = dayIndex,
			});

			bucketLoads[dayIndex][bestSlot.Value]++;
		}

		return newRows;
	}

	/// <summary>
	/// Upserts the new rows that are not already stored (the batch is part of the key, so an existing
	/// row with the same keys is unchanged) and, when asked, deletes the stored rows that were not reassigned.
	/// </summary>
	private static List<TableTransactionAction> GetChanges(
		List<LocationBatchEntity> existingRows,
		List<LocationBatchEntity> newRows,
		bool deleteUnmatchedRows)
	{
		var existingKeys = existingRows.Select(row => (row.PartitionKey, row.RowKey)).ToHashSet();
		var newKeys = newRows.Select(row => (row.PartitionKey, row.RowKey)).ToHashSet();

		List<TableTransactionAction> actions = [];
		actions.AddRange(newRows
			.Where(row => !existingKeys.Contains((row.PartitionKey, row.RowKey)))
			.Select(row => new TableTransactionAction(TableTransactionActionType.UpsertReplace, row)));

		if (deleteUnmatchedRows)
		{
			actions.AddRange(existingRows
				.Where(row => !newKeys.Contains((row.PartitionKey, row.RowKey)))
				.Select(row => new TableTransactionAction(
					TableTransactionActionType.Delete,
					new TableEntity(row.PartitionKey, row.RowKey),
					ETag.All)));
		}

		return actions;
	}

	private async Task SubmitTransactionsAsync(List<TableTransactionAction> actions, CancellationToken cancellationToken)
	{
		var transactions = actions
			.GroupBy(action => action.Entity.PartitionKey, StringComparer.Ordinal)
			.SelectMany(partition => partition.Chunk(MaxTransactionSize));

		await Parallel.ForEachAsync(
			transactions,
			new ParallelOptions { MaxDegreeOfParallelism = MaxParallelTransactions, CancellationToken = cancellationToken },
			async (transaction, token) => await _locationBatchTableClient.SubmitTransactionAsync(transaction, token));
	}

	private static bool IsCurrentFormat(LocationBatchEntity row) =>
		row.PartitionKey == LocationBatchEntity.ToPartitionKey(row.day_index, row.slot_index);

	private static BatchBuildResult CompleteBatchBuildResult(
		int assignedCount,
		bool rebuildAllBatches,
		List<BatchBuildStepTiming> timings,
		Stopwatch totalStopwatch)
	{
		totalStopwatch.Stop();
		return new(assignedCount, new()
		{
			RebuildAllBatches = rebuildAllBatches,
			Steps = timings,
			TotalMilliseconds = totalStopwatch.Elapsed.TotalMilliseconds,
		});
	}

	private async Task<List<LocationWithBatchInfo>> GetValidLocationsAsync(CancellationToken cancellationToken)
	{
		var results = new List<LocationWithBatchInfo>();
		await foreach (var entity in _validLocationTableClient.QueryAsync<LocationEntity>(
			select: ["PartitionKey", "RowKey", "utc_offset_minutes", "preferred_local_time_minutes"],
			cancellationToken: cancellationToken))
		{
			results.Add(new LocationWithBatchInfo(
				(entity.PartitionKey, entity.RowKey).ToId(),
				entity.utc_offset_minutes,
				entity.preferred_local_time_minutes));
		}
		return results;
	}

	private async Task<List<LocationBatchEntity>> GetExistingBatchRowsAsync(CancellationToken cancellationToken)
	{
		var rows = new List<LocationBatchEntity>();
		await foreach (var row in _locationBatchTableClient.QueryAsync<LocationBatchEntity>(
			select: ["PartitionKey", "RowKey", "slot_index", "day_index"],
			cancellationToken: cancellationToken))
		{
			rows.Add(row);
		}
		return rows;
	}

	internal async Task<BatchStats> GetBatchStatsAsync(CancellationToken cancellationToken)
	{
		const int slotsPerDay = 72;
		const int slotMinutes = 20;
		const int sampleSize = 5;

		// Load location info keyed by "PartitionKey|RowKey"
		var locationLookup = new Dictionary<string, (string? City, string? Country, string? Hemisphere, int? UtcOffset)>();
		await foreach (var entity in _validLocationTableClient.QueryAsync<LocationEntity>(
			select: ["PartitionKey", "RowKey", "city", "country", "hemisphere", "utc_offset_minutes"],
			cancellationToken: cancellationToken))
		{
			locationLookup[(entity.PartitionKey, entity.RowKey).ToId()] =
				(entity.city, entity.country, entity.hemisphere, entity.utc_offset_minutes);
		}

		// Load all batch assignments
		var batchEntries = new List<LocationBatchEntity>();
		await foreach (var entry in _locationBatchTableClient.QueryAsync<LocationBatchEntity>(
			cancellationToken: cancellationToken))
		{
			batchEntries.Add(entry);
		}

		var stats = new BatchStats { Total = batchEntries.Count };

		foreach (var e in batchEntries)
		{
			if (e.slot_index >= 0 && e.slot_index < slotsPerDay)
				stats.SlotCounts[e.slot_index]++;

			stats.DayCounts[e.day_index] = stats.DayCounts.GetValueOrDefault(e.day_index) + 1;
		}

		foreach (var entry in batchEntries)
		{
			// RowKey is the location id
			locationLookup.TryGetValue(entry.RowKey, out var loc);

			if (loc.UtcOffset is null)
				stats.MissingOffset++;

			int utcOffset = loc.UtcOffset ?? 0;
			int slotUtcMinutes = entry.slot_index * slotMinutes;
			int localMinutes = ((slotUtcMinutes + utcOffset) % 1440 + 1440) % 1440;

			// Check if local time is between 4:00 and 7:00
			if (localMinutes >= 240 && localMinutes < 420)
			{
				stats.InTimeWindow++;
			}
			else
			{
				stats.OutOfWindow.Add(new OutOfWindowLocation(
					loc.City ?? "(unknown)",
					loc.Country ?? CountryOf(entry),
					entry.slot_index,
					localMinutes));
			}
		}

		// Random sample
		var rng = new Random();
		foreach (var entry in batchEntries.OrderBy(_ => rng.Next()).Take(sampleSize))
		{
			locationLookup.TryGetValue(entry.RowKey, out var loc);
			stats.RandomSamples.Add(new BatchSampleLocation(
				loc.City ?? "(unknown)",
				loc.Country ?? CountryOf(entry),
				loc.Hemisphere ?? "?",
				entry.day_index,
				entry.slot_index,
				loc.UtcOffset ?? 0));
		}

		return stats;
	}

	// Location PartitionKey is the country
	private static string CountryOf(LocationBatchEntity entry) =>
		entry.RowKey.ToKeys().PartitionKey ?? entry.PartitionKey ?? string.Empty;

	internal static uint StableHash(string locationId)
	{
		const uint fnvPrime = 16777619;
		const uint fnvOffset = 2166136261;
		uint hash = fnvOffset;
		foreach (char c in locationId)
		{
			hash ^= (byte)c;
			hash *= fnvPrime;
		}
		return hash;
	}

	internal static int CalculateTargetLocalMinutes(string locationId, int? preferredLocalTimeMinutes)
	{
		if (preferredLocalTimeMinutes.HasValue)
		{
			return preferredLocalTimeMinutes.Value;
		}

		uint jitterHash = StableHash(locationId + ":slot");
		int jitterMinutes = (int)(jitterHash % 120);
		return 7 * 60 - jitterMinutes;
	}

	private record LocationWithBatchInfo(string Id, int? UtcOffsetMinutes, int? PreferredLocalTimeMinutes);
}

internal sealed record BatchBuildResult(int AssignedCount, BatchBuildDiagnostics Diagnostics);
