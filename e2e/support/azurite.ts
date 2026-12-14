// Reads the local Azurite tables (the stack runs with UseDevelopmentStorage=true).

import { odata, TableClient } from '@azure/data-tables';

const table = (name: string) =>
	TableClient.fromConnectionString('UseDevelopmentStorage=true', name, { allowInsecureConnection: true });

/**
 * Slot and day where admin's "Create Batches" put a valid location.
 * locationbatch rows are keyed by batch ("{day}-{slot}") and location id ("{PartitionKey}|{RowKey}"),
 * so the row of a location is found by RowKey across partitions.
 */
export async function batchSlotOf(partitionKey: string, rowKey: string): Promise<{ slotIndex: number; dayIndex: number }> {
	const entities = table('locationbatch').listEntities<{ slot_index: number; day_index: number }>({
		queryOptions: { filter: odata`RowKey eq ${`${partitionKey}|${rowKey}`}` },
	});
	for await (const entity of entities) {
		return { slotIndex: entity.slot_index, dayIndex: entity.day_index };
	}
	throw new Error(`No batch assignment for location ${partitionKey}|${rowKey}`);
}
