using admin.Models;
using admin.Services;

namespace admin.Tests.Services;

public class LocationDuplicateValidatorTests
{
    [Fact]
    public void RequiresDuplicateConfirmation_WhenDuplicateExistsAndUnconfirmed_ReturnsTrue()
    {
        var location = new Location { city = "Paris", country = "France" };

        var result = LocationDuplicateValidator.RequiresDuplicateConfirmation(location, "FR-PARIS", false);

        Assert.True(result);
    }

    [Fact]
    public void RequiresDuplicateConfirmation_WhenConfirmed_ReturnsFalse()
    {
        var location = new Location { city = "Paris", country = "France" };

        var result = LocationDuplicateValidator.RequiresDuplicateConfirmation(location, "FR-PARIS", true);

        Assert.False(result);
    }

    [Fact]
    public void RequiresDuplicateConfirmation_WhenMissingLocationData_ReturnsFalse()
    {
        var location = new Location { city = "", country = "France" };

        var result = LocationDuplicateValidator.RequiresDuplicateConfirmation(location, "FR-PARIS", false);

        Assert.False(result);
    }

    [Fact]
    public void GetDuplicateMessage_UsesNormalizedCityAndCountry()
    {
        var location = new Location { city = " PARIS ", country = " france " };

        var message = LocationDuplicateValidator.GetDuplicateMessage(location, "FR-PARIS", existingLocationDisabled: false);

        Assert.Contains("Paris", message);
        Assert.Contains("France", message);
        Assert.Contains("FR-PARIS", message);
        Assert.DoesNotContain("disabled", message);
    }

    [Fact]
    public void GetDuplicateMessage_WhenExistingLocationIsDisabled_ExplainsHowToSendAlerts()
    {
        var location = new Location { city = "Paris", country = "France" };

        var message = LocationDuplicateValidator.GetDuplicateMessage(location, "FR-PARIS", existingLocationDisabled: true);

        Assert.Contains("FR-PARIS", message);
        Assert.Contains("is disabled", message);
        Assert.Contains("enabled on the Edit page", message);
        Assert.Contains("restarts alerts for every email", message);
    }
}
