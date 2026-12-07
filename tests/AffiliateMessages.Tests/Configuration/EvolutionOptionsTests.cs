using AffiliateMessages.Configuration;
using Microsoft.Extensions.Configuration;

namespace AffiliateMessages.Tests.Configuration;

public class EvolutionOptionsTests
{
    [Fact]
    public void DefaultsAllowNonLiveExecutionWithoutEvolutionCredentials()
    {
        var options = new EvolutionOptions();

        options.Validate(requireLiveSend: false);

        Assert.Equal(10, options.MinDelaySeconds);
        Assert.Equal(15, options.MaxDelaySeconds);
        Assert.Null(options.ApiKey);
    }

    [Fact]
    public void InvalidEvolutionSettingsDoNotBlockDryRunOrLegacyModes()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Evolution:ApiBaseUrl"] = "not-a-uri",
                ["Evolution:MinDelaySeconds"] = "invalid",
                ["Evolution:MaxDelaySeconds"] = "0"
            })
            .Build();

        var options = EvolutionConfigurationLoader.Load(
            configuration,
            requireLiveSend: false,
            userSecretApiKey: null,
            environmentApiKey: null);

        Assert.Equal("not-a-uri", options.ApiBaseUrl);
        Assert.Equal(10, options.MinDelaySeconds);
        Assert.Equal(15, options.MaxDelaySeconds);
    }

    [Theory]
    [InlineData(9, 15)]
    [InlineData(12, 11)]
    public void InvalidDelayRangeIsRejected(int minDelaySeconds, int maxDelaySeconds)
    {
        var options = CreateValidOptions();
        options.MinDelaySeconds = minDelaySeconds;
        options.MaxDelaySeconds = maxDelaySeconds;

        Assert.Throws<InvalidOperationException>(() => options.Validate(requireLiveSend: true));
    }

    [Fact]
    public void LiveSendRequiresAbsoluteUrlInstanceGroupAndApiKey()
    {
        var options = new EvolutionOptions
        {
            ApiBaseUrl = "relative",
            InstanceName = "",
            GroupId = "",
            ApiKey = ""
        };

        Assert.Throws<InvalidOperationException>(() => options.Validate(requireLiveSend: true));
    }

    [Fact]
    public void EnvironmentApiKeyTakesPrecedenceOverUserSecretsAndGenericConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Evolution:ApiBaseUrl"] = "https://evolution.test",
                ["Evolution:InstanceName"] = "instance",
                ["Evolution:GroupId"] = "group@g.us",
                ["Evolution:ApiKey"] = "generic-provider-value"
            })
            .Build();

        var options = EvolutionConfigurationLoader.Load(
            configuration,
            requireLiveSend: true,
            userSecretApiKey: "user-secret-value",
            environmentApiKey: "environment-value");

        Assert.Equal("environment-value", options.ApiKey);
    }

    [Fact]
    public void GenericConfigurationCannotSupplyApiKey()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Evolution:ApiBaseUrl"] = "https://evolution.test",
                ["Evolution:InstanceName"] = "instance",
                ["Evolution:GroupId"] = "group@g.us",
                ["Evolution:ApiKey"] = "not-an-approved-source"
            })
            .Build();

        var options = EvolutionConfigurationLoader.Load(
            configuration,
            requireLiveSend: false,
            userSecretApiKey: null,
            environmentApiKey: null);

        Assert.Null(options.ApiKey);
    }

    private static EvolutionOptions CreateValidOptions()
    {
        return new EvolutionOptions
        {
            ApiBaseUrl = "https://evolution.test",
            InstanceName = "instance",
            GroupId = "group@g.us",
            ApiKey = "test-key"
        };
    }
}
