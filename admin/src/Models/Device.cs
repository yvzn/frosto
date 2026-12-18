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

/// <summary>
/// Mobile app account of an email, as shown to the admin (table written by mobile-api and batch).
/// </summary>
/// <param name="Channels"><see cref="AppUserEntity.ChannelsPush"/> or <see cref="AppUserEntity.ChannelsBoth"/>.</param>
/// <param name="DeviceLostMailAt">When batch emailed this push-only user that their alerts now come by email.</param>
/// <param name="DeletionRequestedAt">When the user deleted their account in the app; kept until the unsubscribe request is processed.</param>
public record AppUser(
	string? Channels,
	DateTimeOffset? CreatedAt,
	DateTimeOffset? DeviceLostMailAt,
	DateTimeOffset? DeletionRequestedAt = null)
{
	public bool DeletionRequested => DeletionRequestedAt is not null;
}
