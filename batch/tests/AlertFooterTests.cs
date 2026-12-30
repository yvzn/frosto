using batch.Services;

namespace batch.Tests;

public class AlertFooterTests
{
	[Fact]
	public void HtmlInvite_LinksToTheTestPageOfTheSite()
	{
		Assert.Equal(
			"Have an Android phone? <a href=\"https://en.example/android-test.html\" target=\"_blank\" rel=\"noopener noreferrer\">Help us test the app</a>",
			AlertFooter.FormatHtmlInvite("en", "https://en.example/"));
		Assert.Equal(
			"Vous avez un téléphone Android ? <a href=\"https://fr.example/android-test.html\" target=\"_blank\" rel=\"noopener noreferrer\">Aidez-nous à tester l'application</a>",
			AlertFooter.FormatHtmlInvite("fr", "https://fr.example/"));
	}

	[Fact]
	public void TextInvite_ShowsTheUrl()
	{
		Assert.Equal(
			"Have an Android phone? Help us test the app: https://en.example/android-test.html",
			AlertFooter.FormatTextInvite("en", "https://en.example/"));
		Assert.Equal(
			"Vous avez un téléphone Android ? Aidez-nous à tester l'application : https://fr.example/android-test.html",
			AlertFooter.FormatTextInvite("fr", "https://fr.example/"));
	}
}
