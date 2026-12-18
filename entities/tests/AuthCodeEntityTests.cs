using Xunit;
using Frosto.Entities;

namespace entities_tests;

public class AuthCodeEntityTests
{
    [Fact]
    public void PartitionKeyFor_IsTheLowercaseHexSha256OfTheEmail()
        => Assert.Equal(
            "b4c9a289323b21a01c3e940f150eb9b8c542587f1abfd8f0e1cc1ffc5e475514",
            AuthCodeEntity.PartitionKeyFor("user@example.com"));
}
