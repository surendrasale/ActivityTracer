using AgentTracing.Core.Models;
using FluentAssertions;
using Xunit;

namespace AgentTracing.Tests.Core;

public class UserContextTests
{
    [Fact]
    public void UserContext_Anonymize_ShouldHashUserId()
    {
        var context = new UserContext
        {
            UserId = "user123",
            TenantId = "tenant456"
        };

        var anonymized = context.Anonymize();

        anonymized.UserId.Should().NotBe("user123");
        anonymized.UserId.Should().HaveLength(16); // Hashed and truncated
        anonymized.TenantId.Should().Be("tenant456"); // Not anonymized
    }

    [Fact]
    public void UserContext_Anonymize_ShouldRemoveDisplayName()
    {
        var context = new UserContext
        {
            UserId = "user123",
            DisplayName = "John Doe"
        };

        var anonymized = context.Anonymize();

        anonymized.DisplayName.Should().BeNull();
    }

    [Fact]
    public void UserContext_Anonymize_ShouldHashEmail()
    {
        var context = new UserContext
        {
            UserId = "user123",
            Email = "john@example.com"
        };

        var anonymized = context.Anonymize();

        anonymized.Email.Should().NotBe("john@example.com");
        anonymized.Email.Should().HaveLength(16);
    }

    [Fact]
    public void UserContext_Anonymize_ShouldMaskIPv4Address()
    {
        var context = new UserContext
        {
            UserId = "user123",
            IpAddress = "192.168.1.100"
        };

        var anonymized = context.Anonymize();

        anonymized.IpAddress.Should().Be("192.168.1.xxx");
    }

    [Fact]
    public void UserContext_Anonymize_ShouldPreserveRoles()
    {
        var context = new UserContext
        {
            UserId = "user123",
            Roles = new List<string> { "Admin", "User" }
        };

        var anonymized = context.Anonymize();

        anonymized.Roles.Should().BeEquivalentTo(context.Roles);
    }

    [Fact]
    public void UserContext_Anonymize_ConsistentHashing()
    {
        var context = new UserContext
        {
            UserId = "user123"
        };

        var anonymized1 = context.Anonymize();
        var anonymized2 = context.Anonymize();

        anonymized1.UserId.Should().Be(anonymized2.UserId);
    }
}
