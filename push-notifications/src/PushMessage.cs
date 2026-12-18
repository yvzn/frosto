namespace Frosto.PushNotifications;

/// <summary>Notification for one device.</summary>
public sealed class PushMessage
{
	/// <summary>Firebase installation id of the app on the phone. Never log it.</summary>
	public required string Fid { get; init; }
	public required string Title { get; init; }
	public required string Body { get; init; }

	/// <summary>Android notification channel, created by the app: see <see cref="PushChannels"/>.</summary>
	public required string ChannelId { get; init; }

	/// <summary>A notification replaces the previous one with the same tag.</summary>
	public string? Tag { get; init; }

	/// <summary>Values read by the app when the notification is opened.</summary>
	public IReadOnlyDictionary<string, string>? Data { get; init; }

	/// <summary>How long Firebase keeps the message for a phone that is off or offline.</summary>
	public TimeSpan TimeToLive { get; init; } = TimeSpan.FromDays(1);
}

/// <summary>Same ids as in the Android app (<c>Notifications.kt</c>).</summary>
public static class PushChannels
{
	public const string FrostAlerts = "frost_alerts";
	public const string Account = "account";
}

/// <summary>Keys of <see cref="PushMessage.Data"/>, read by the Android app (<c>Notifications.kt</c>).</summary>
public static class PushData
{
	/// <summary>Signup validated: opening the notification shows the locations list.</summary>
	public const string Activated = "activated";
}

public enum PushStatus
{
	Sent,

	/// <summary>The app was uninstalled or its id replaced: the device must be removed.</summary>
	Unregistered,

	Failed,
}

/// <param name="Error">HTTP status and FCM error code, safe to log.</param>
public sealed record PushResult(PushStatus Status, string? Error = null);
