using System.Net;

namespace batch.Services;

/// <summary>
/// One-time mail to a push-only user (signed up in the app) who has no active device left (spec 5.1):
/// their alerts now come by mail, nothing to do to keep them, or they can unsubscribe.
/// The unsubscribe link is filled in by the mail senders, as in the alerts.
/// </summary>
internal static class DeviceLostFormatter
{
	private static readonly string frenchHtmlTemplate =
	@"<p>Bonjour,

<p>Votre téléphone ne semble plus recevoir les notifications de l'application AlerteGelee. Pour ne pas manquer une gelée, vos alertes pour {0} vous sont désormais envoyées par e-mail.

<p>Vous n'avez rien à faire pour continuer à les recevoir. Si vous réinstallez l'application et vous reconnectez avec cette adresse, les alertes arriveront de nouveau sur votre téléphone.

<p>Si vous ne souhaitez plus recevoir d'alertes, vous pouvez vous désinscrire avec le lien ci-dessous.

<p>Cordialement,
<br>Yvan de Alertegelee.fr

<hr>

<p style=""font-size:12px""><|unsubscribe_link|> ou répondez STOP";

	private static readonly string frenchTextTemplate =
	@"Bonjour,

Votre téléphone ne semble plus recevoir les notifications de l'application AlerteGelee. Pour ne pas manquer une gelée, vos alertes pour {0} vous sont désormais envoyées par e-mail.

Vous n'avez rien à faire pour continuer à les recevoir. Si vous réinstallez l'application et vous reconnectez avec cette adresse, les alertes arriveront de nouveau sur votre téléphone.

Si vous ne souhaitez plus recevoir d'alertes, vous pouvez vous désinscrire avec le lien ci-dessous.

Cordialement,
Yvan de Alertegelee.fr

__________

<|unsubscribe_link|> ou répondez STOP";

	private static readonly string englishHtmlTemplate =
	@"<p>Hello,

<p>Your phone no longer seems to receive the notifications of the FrostAlert app. So that you do not miss a frost, your alerts for {0} are now sent to you by email.

<p>You have nothing to do to keep receiving them. If you reinstall the app and sign in again with this address, the alerts will come to your phone again.

<p>If you no longer wish to receive alerts, you can unsubscribe with the link below.

<p>Best regards,
<br>Yvan from FrostAlert.net

<hr>

<p style=""font-size:12px""><|unsubscribe_link|> or reply STOP";

	private static readonly string englishTextTemplate =
	@"Hello,

Your phone no longer seems to receive the notifications of the FrostAlert app. So that you do not miss a frost, your alerts for {0} are now sent to you by email.

You have nothing to do to keep receiving them. If you reinstall the app and sign in again with this address, the alerts will come to your phone again.

If you no longer wish to receive alerts, you can unsubscribe with the link below.

Best regards,
Yvan from FrostAlert.net

__________

<|unsubscribe_link|> or reply STOP";

	public static (string subject, string html, string text) Format(string? lang, LocationEntity location)
	{
		var english = lang == "en";
		var place = string.IsNullOrWhiteSpace(location.city)
			? (english ? "your location" : "votre commune")
			: location.city.Trim();

		return english
			? ("Your frost alerts now come by email",
				string.Format(englishHtmlTemplate, WebUtility.HtmlEncode(place)),
				string.Format(englishTextTemplate, place))
			: ("Vos alertes gel arrivent désormais par e-mail",
				string.Format(frenchHtmlTemplate, WebUtility.HtmlEncode(place)),
				string.Format(frenchTextTemplate, place));
	}
}
