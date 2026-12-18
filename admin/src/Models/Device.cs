namespace admin.Models;

/// <summary>
/// A mobile app installation, as shown to the admin. Read-only: never carries the push id or the device token hash.
/// </summary>
public record Device(
	string Email,
	string ShortInstallId,
	string? Lang,
	string? AppVersion,
	DateTimeOffset? CreatedAt,
	DateTimeOffset? LastSeen,
	DeviceStatus Status);

/// <summary>Counts shown above the device list.</summary>
public record DeviceSummary(
	int Total,
	IReadOnlyList<KeyValuePair<DeviceStatus, int>> ByStatus,
	IReadOnlyList<KeyValuePair<string, int>> ByAppVersion,
	IReadOnlyList<KeyValuePair<string, int>> ByLang);
