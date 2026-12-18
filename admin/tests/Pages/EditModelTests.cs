using admin.Models;
using admin.Pages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace admin.Tests.Pages;

public class EditModelTests
{
    [Theory]
    [InlineData(null, "https://www.alertegelee.fr")]
    [InlineData("", "https://www.alertegelee.fr")]
    [InlineData("fr", "https://www.alertegelee.fr")]
    [InlineData("FR", "https://www.alertegelee.fr")]
    [InlineData("en", "https://www.frostalert.net")]
    [InlineData("EN", "https://www.frostalert.net")]
    [InlineData("other", "https://www.alertegelee.fr")]
    public void WeatherForecastUrl_UsesSiteMatchingDisplayedLanguage(string? language, string expectedSite)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SiteFrUrl"] = "https://www.alertegelee.fr",
            ["SiteEnUrl"] = "https://www.frostalert.net/"
        }).Build();
        var model = new EditModel(null!, null!, null!, configuration, NullLogger<EditModel>.Instance)
        {
            ValidLocation = new Location { Id = "France|7c97a2c1-2e2a-41c9-9283-fa64b77c630c", lang = language }
        };

        Assert.Equal($"{expectedSite}/app/weather-forecast/France/7c97a2c1-2e2a-41c9-9283-fa64b77c630c", model.WeatherForecastUrl);
    }
}
