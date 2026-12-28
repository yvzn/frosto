using admin.Models;

namespace admin.Services;

public class UnsubscribeAutomationService(
	LocationService locationService,
	UserService userService,
	UnsubscribeEmailService unsubscribeEmailService,
	UnsubscribeRequestService unsubscribeRequestService,
	SmtpMailSender mailSender,
	MailTemplates mailTemplates)
{
	public async Task<AutoUnsubscribePlan> ResolveAsync(string email, string? requestLang, bool allCities, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(email))
		{
			return AutoUnsubscribePlan.NotPossible("Email is empty.");
		}

		var normalizedEmail = email.Trim();
		var validLocations = await locationService.FindValidLocationsByUserAsync(normalizedEmail, cancellationToken);
		var locations = await locationService.FindLocationsByUserAsync(normalizedEmail, cancellationToken);
		var users = await userService.FindUsersByEmailAsync(normalizedEmail, cancellationToken);

		return BuildPlan(normalizedEmail, requestLang, validLocations, locations, users, allCities);
	}

	public static AutoUnsubscribePlan BuildPlan(
		string email,
		string? requestLang,
		IList<Location> validLocations,
		IList<Location> locations,
		IList<User> users,
		bool allCities = false)
	{
		if (!allCities && (validLocations.Count > 1 || locations.Count > 1 || users.Count > 1))
		{
			return AutoUnsubscribePlan.NotPossible(
				$"Ambiguous match: {validLocations.Count} valid location(s), {locations.Count} location(s), {users.Count} user(s). Use the manual flow.");
		}

		if (validLocations.Count + locations.Count + users.Count == 0)
		{
			return AutoUnsubscribePlan.NotPossible("No matching valid location, location or user found.");
		}

		var validLocation = validLocations.FirstOrDefault();
		var lang = validLocation?.lang is { Length: > 0 } validLang ? validLang : requestLang;

		return new AutoUnsubscribePlan(true, null, email, [.. validLocations], [.. locations], [.. users], lang);
	}

	public async Task<AutoUnsubscribeResult> ExecuteAsync(string requestId, AutoUnsubscribePlan plan, CancellationToken cancellationToken)
	{
		if (!plan.IsPossible)
		{
			return new AutoUnsubscribeResult(false, plan.Reason ?? "Automatic unsubscribe is not possible.", [], false, null, false);
		}

		var unsubscribe = await unsubscribeEmailService.UnsubscribeAsync(plan.Email, plan.ValidLocations, plan.Locations, plan.Users, cancellationToken);
		if (!unsubscribe.Success)
		{
			return new AutoUnsubscribeResult(false, unsubscribe.Message, [], false, null, false);
		}

		var (subject, htmlBody, textBody) = mailTemplates.For(plan.Lang).UnsubscribeConfirmation();
		var (mailSent, mailError) = await mailSender.SendMailAsync(plan.Email, subject, textBody, htmlBody, cancellationToken);
		if (!mailSent)
		{
			// Keep the request so the operator can retry the confirmation mail
			return new AutoUnsubscribeResult(true, unsubscribe.Message, unsubscribe.Changes, false, mailError ?? "Failed to send mail.", false);
		}

		await unsubscribeRequestService.DeleteUnsubscribeRequestAsync(requestId, cancellationToken);

		return new AutoUnsubscribeResult(true, unsubscribe.Message, unsubscribe.Changes, true, null, true);
	}
}

public record AutoUnsubscribePlan(
	bool IsPossible,
	string? Reason,
	string Email,
	IReadOnlyList<Location> ValidLocations,
	IReadOnlyList<Location> Locations,
	IReadOnlyList<User> Users,
	string? Lang)
{
	public static AutoUnsubscribePlan NotPossible(string reason) => new(false, reason, "", [], [], [], null);
}

public record AutoUnsubscribeResult(
	bool UnsubscribeSucceeded,
	string Message,
	IReadOnlyList<UnsubscribeChange> Changes,
	bool MailSent,
	string? MailError,
	bool RequestDiscarded);
