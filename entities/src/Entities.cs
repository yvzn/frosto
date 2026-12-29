using Azure;
using Azure.Data.Tables;
using System.Globalization;

namespace Frosto.Entities;

public interface ILocation
{
    string? coordinates { get; }
    string? timezone { get; }
    string? weatherApiUrl { get; }
    double? minThreshold { get; }
    double? minTemperatureAdjustment { get; }
}

public abstract class EntityBase : ITableEntity
{
    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

public class LocationEntity : ILocation, ITableEntity
{
    public string? city { get; set; }
    public string? country { get; set; }
    public string? coordinates { get; set; }
    public string? timezone { get; set; }
    public string? offset { get; set; }
    public string? users { get; set; }
    public bool? uat { get; set; }
    public bool? disabled { get; set; }
    public string? channel { get; set; }
    public string? lang { get; set; }
    public string? temperatureUnit { get; set; }
    public double? minThreshold { get; set; }
    public double? minTemperatureAdjustment { get; set; }
    public string? weatherApiUrl { get; set; }
    public bool? appEnabled { get; set; }
    public int? utc_offset_minutes { get; set; }
    public int? preferred_local_time_minutes { get; set; }
    public string? hemisphere { get; set; }
    public string? zipCode { get; set; }
    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

/// <summary>
/// One row per location assigned to a batch.
/// PartitionKey is the batch ("{day_index}-{slot_index}", see <see cref="ToPartitionKey"/>),
/// RowKey is the location id ("{location PartitionKey}|{location RowKey}").
/// day_index and slot_index are kept as properties for stats and diagnostics.
/// </summary>
public class LocationBatchEntity : ITableEntity
{
    public static string ToPartitionKey(int dayIndex, int slotIndex) => $"{dayIndex}-{slotIndex}";

    public int slot_index { get; set; }
    public int day_index { get; set; }
    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

public class MonitoringEntity : ITableEntity
{
    public string? coordinates { get; set; }
    public int? daysUntilNextFrost { get; set; }
    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

public class BatchEntity : ITableEntity
{
    public string? locations { get; set; }
    public string PartitionKey { get; set; } = string.Empty;
    public string RowKey { get; set; } = string.Empty;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }
}

public class UserEntity : EntityBase
{
    public string? email { get; set; }
    public bool? disabled { get; set; }
    public string? created { get; set; }
    public string? userConsent { get; set; }
    public string? lang { get; set; }
}

public class SignUpEntity : EntityBase
{
    public string? city { get; set; }
    public string? country { get; set; }
    public string? lang { get; set; }
    public string? temperatureUnit { get; set; }
    public string? comment { get; set; }
    public int? duration { get; set; }
}

public class CheckSubscriptionEntity : EntityBase
{
    public string? email { get; set; }
    public string? userConsent { get; set; }
    public string? lang { get; set; }
    public string? source { get; set; }
    public string? reason { get; set; }
    public int? duration { get; set; }
}

public class UnsubscribeEntity : EntityBase
{
    public string? token { get; set; }
    public string? user { get; set; }
    public string? email { get; set; }
    public string? locid { get; set; }
    public string? all { get; set; }
    public string? reason { get; set; }
    public string? origin { get; set; }
    public string? lang { get; set; }
}

public class FeedbackEntity : EntityBase
{
    public string? sentiment { get; set; }
    public string? text { get; set; }
    public string? email { get; set; }
    public bool consent { get; set; }
    public string? lang { get; set; }
    public string? source { get; set; }
    public string? locationPartitionKey { get; set; }
    public string? locationRowKey { get; set; }
    public int? duration { get; set; }
    public DateTimeOffset? submittedAt { get; set; }
    public string? triageStatus { get; set; }
    public string? replyStatus { get; set; }
    public string? ideaStatus { get; set; }
    public bool? archived { get; set; }
}

public class RestrictedEmailDomainEntity : EntityBase
{
    public string? domain { get; set; }
    public string? reason { get; set; }
    public DateTimeOffset? startedAt { get; set; }
    public DateTimeOffset? reviewAt { get; set; }
}

public static class RestrictedEmailDomains
{
    public const string PartitionKey = "restricted";
    private static readonly IdnMapping Idn = new();

    public static bool TryNormalizeDomain(string? value, out string domain)
    {
        domain = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim();
        if (candidate.Contains('@') || candidate.Contains('/') || candidate.EndsWith('.'))
        {
            return false;
        }

        try
        {
            candidate = Idn.GetAscii(candidate).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (!candidate.Contains('.') ||
            Uri.CheckHostName(candidate) != UriHostNameType.Dns ||
            candidate.Length > 253 ||
            candidate.Split('.').Any(label => label.Length is 0 or > 63))
        {
            return false;
        }

        domain = candidate;
        return true;
    }

    public static bool IsRestricted(string email, IReadOnlySet<string> restrictedDomains)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(restrictedDomains);

        var separator = email.LastIndexOf('@');
        return separator > 0 &&
            TryNormalizeDomain(email[(separator + 1)..], out var domain) &&
            restrictedDomains.Contains(domain);
    }

    public static string[] ExcludeRestricted(
        IEnumerable<string> recipients,
        IReadOnlySet<string> restrictedDomains) =>
        recipients.Where(email => !IsRestricted(email, restrictedDomains)).ToArray();

    public static async Task<HashSet<string>> ReadAsync(
        TableClient tableClient,
        CancellationToken cancellationToken)
    {
        var entries = await ReadEntriesAsync(tableClient, cancellationToken);
        return new HashSet<string>(
            entries.Select(entry => entry.domain!),
            StringComparer.Ordinal);
    }

    public static async Task<List<RestrictedEmailDomainEntity>> ReadEntriesAsync(
        TableClient tableClient,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tableClient);

        var result = new List<RestrictedEmailDomainEntity>();
        await foreach (var entity in tableClient.QueryAsync<RestrictedEmailDomainEntity>(
            filter: entity => entity.PartitionKey == PartitionKey,
            cancellationToken: cancellationToken))
        {
            if (TryNormalizeDomain(entity.domain ?? entity.RowKey, out var domain))
            {
                entity.domain = domain;
                result.Add(entity);
            }
        }

        return result;
    }
}

public static class EntityTableExtensions
{
    public static TableEntity ToTableEntity(this ITableEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var properties = entity.GetType()
            .GetProperties()
            .Where(p => p.Name is not ("PartitionKey" or "RowKey" or "Timestamp" or "ETag"));

        var dictionary = new Dictionary<string, object?>();
        foreach (var property in properties)
        {
            var value = property.GetValue(entity);
            if (value is not null)
            {
                dictionary[property.Name] = value;
            }
        }

        return new TableEntity(dictionary);
    }
}

/// <summary>Pending 6-digit code sent to verify an email (mobile app). PK = SHA-256 of the normalized email, RK = code id.</summary>
public class AuthCodeEntity : EntityBase
{
    /// <summary>PartitionKey of the codes of an email: SHA-256 (hex, lowercase) of the normalized email. Shared by mobile-api and admin.</summary>
    public static string PartitionKeyFor(string normalizedEmail)
        => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalizedEmail)));

    public string? codeHash { get; set; }
    public DateTimeOffset? expiresAt { get; set; }
    public int attempts { get; set; }
    public string? lang { get; set; }
}

/// <summary>Mobile app installation linked to a verified email. PK = normalized email, RK = install id.</summary>
public class DeviceEntity : EntityBase
{
    public string? tokenHash { get; set; }
    /// <summary>Firebase installation id (FID), which replaces the former FCM registration tokens.</summary>
    public string? fcmToken { get; set; }
    public string? lang { get; set; }
    public string? appVersion { get; set; }
    public DateTimeOffset? createdAt { get; set; }
    public DateTimeOffset? lastSeen { get; set; }

    /// <summary>The app registers its device again every month: no news for longer means it is not used anymore.</summary>
    public static readonly TimeSpan ActivePeriod = TimeSpan.FromDays(60);

    /// <summary>Can receive a push. Same rule for batch (alerts) and admin (activation, device pages).</summary>
    public bool IsActive(DateTimeOffset utcNow) => GetStatus(utcNow) == DeviceStatus.Active;

    public DeviceStatus GetStatus(DateTimeOffset utcNow)
    {
        if (string.IsNullOrWhiteSpace(fcmToken))
        {
            return DeviceStatus.NoPush;
        }
        return lastSeen >= utcNow - ActivePeriod ? DeviceStatus.Active : DeviceStatus.Stale;
    }
}

/// <summary>
/// Whether a device gets pushes. A logout deletes the device row, so it has no status.
/// </summary>
public enum DeviceStatus
{
    /// <summary>Push id registered and seen within <see cref="DeviceEntity.ActivePeriod"/>: gets pushes.</summary>
    Active,
    /// <summary>Push id registered but not seen for longer than <see cref="DeviceEntity.ActivePeriod"/>: no pushes.</summary>
    Stale,
    /// <summary>Email verified but no push id registered yet: no pushes.</summary>
    NoPush,
}

/// <summary>Mobile app user. PK = normalized email, RK = <see cref="RowKeyValue"/>.</summary>
public class AppUserEntity : EntityBase
{
    public const string RowKeyValue = "appuser";
    public const string ChannelsPush = "push";
    public const string ChannelsBoth = "both";

    public string? channels { get; set; }
    public DateTimeOffset? createdAt { get; set; }
    /// <summary>When batch told a push-only user that alerts now come by email, because no device is active. Set once, never repeated.</summary>
    public DateTimeOffset? deviceLostMailAt { get; set; }
    /// <summary>
    /// When the user deleted their account in the app. The row is kept as a marker until the admin processes
    /// the unsubscribe request, so that batch does not fall back to emails for a push-only user (spec 3.6).
    /// </summary>
    public DateTimeOffset? deletionRequestedAt { get; set; }

    /// <summary>
    /// How batch sends the frost alerts of this user (spec 5.1). Same rule for batch (sending) and admin (display).
    /// Push goes to every active device; the email is kept unless the user is push only and a device is active.
    /// Once the account deletion is requested, no push; push-only users get no email either, the others keep it
    /// until the admin processes the request (spec 3.6).
    /// </summary>
    /// <param name="channels"><see cref="channels"/> of the app user row; null for website users, who have none.</param>
    /// <param name="deletionRequested">The app user row has <see cref="deletionRequestedAt"/>.</param>
    public static AlertDelivery GetDelivery(string? channels, bool hasActiveDevice, bool deletionRequested = false)
    {
        if (deletionRequested)
        {
            return channels == ChannelsPush ? AlertDelivery.None : AlertDelivery.Email;
        }
        if (!hasActiveDevice)
        {
            return AlertDelivery.Email;
        }
        return channels == ChannelsPush ? AlertDelivery.Push : AlertDelivery.EmailAndPush;
    }
}

/// <summary>How a user receives the frost alerts. See <see cref="AppUserEntity.GetDelivery"/>.</summary>
public enum AlertDelivery
{
    /// <summary>No active device: email only, whatever the channels. Also email + push users who requested account deletion.</summary>
    Email,
    /// <summary>Active device and channels <c>both</c> (or no app user row): email and push.</summary>
    EmailAndPush,
    /// <summary>Active device and channels <c>push</c> (signed up in the app): push only, no email.</summary>
    Push,
    /// <summary>Push-only user who requested account deletion: nothing until the admin processes the request.</summary>
    None,
}

/// <summary>Request counter for a time window. PK = <c>email:&lt;hash&gt;</c>, <c>signup:&lt;hash&gt;</c> or <c>ip:&lt;keyed hash&gt;</c>, RK = window (yyyyMMddHH, UTC).</summary>
public class RateLimitEntity : EntityBase
{
    public int count { get; set; }
}

public static partial class EmailAddress
{
    /// <summary>Normalization shared by mobile-api, batch and admin: trimmed, lowercased.</summary>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    /// <summary>
    /// Hides the addresses of a text before it is logged: mail servers and HTTP services often quote the recipient.
    /// </summary>
    public static string? Redact(string? text) => text is null ? null : Addresses().Replace(text, "(email)");

    // Also the URL-encoded form (%40). Rather hides too much than too little around the address.
    [System.Text.RegularExpressions.GeneratedRegex("""[^\s<>"\[\](),;:]+(?:@|%40)[^\s<>"\[\](),;:'/?&#]+""")]
    private static partial System.Text.RegularExpressions.Regex Addresses();
}
