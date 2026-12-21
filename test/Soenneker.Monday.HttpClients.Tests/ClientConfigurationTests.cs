using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Monday.HttpClients.Tests;

public sealed class ClientConfigurationTests
{
    [Test]
    public async Task CachedClientAndNewProviderUseIndependentSettings(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Monday:ApiKey"] = "sample";

        await using var first = new MondayGraphQlHttpClient(cache, config);
        var original = await first.Get(cancellationToken);
        if (original.BaseAddress != new Uri("https://api.monday.com/v2"))
            throw new InvalidOperationException("Unexpected initial endpoint.");
        if (original.DefaultRequestHeaders.GetValues("Authorization").Single() != "sample")
            throw new InvalidOperationException("Unexpected default header.");

        config["Monday:ClientBaseUrl"] = "https://override.invalid/api/";
        config["Monday:AuthHeaderName"] = "X-Example";
        config["Monday:AuthHeaderValueTemplate"] = "key-{token}-{token}";
        if (!ReferenceEquals(original, await first.Get(cancellationToken)))
            throw new InvalidOperationException("The cached client changed.");

        await using var second = new MondayGraphQlHttpClient(cache, config);
        var client = await second.Get(cancellationToken);
        if (ReferenceEquals(original, client) || client.BaseAddress != new Uri("https://override.invalid/api/"))
            throw new InvalidOperationException("New provider did not use the configured endpoint.");
        if (client.DefaultRequestHeaders.GetValues("X-Example").Single() != "key-sample-sample")
            throw new InvalidOperationException("Custom token substitution failed.");
        var other = await second.Get("other", cancellationToken);
        if (ReferenceEquals(client, other) || other.DefaultRequestHeaders.GetValues("X-Example").Single() != "key-other-other")
            throw new InvalidOperationException("Credentials shared a client.");

        var alternate = await second.Get("other", "https://alternate.invalid/", cancellationToken);
        if (ReferenceEquals(other, alternate) || alternate.BaseAddress != new Uri("https://alternate.invalid/"))
            throw new InvalidOperationException("Endpoints shared a client.");

        if (!ReferenceEquals(other, await second.Get("other", cancellationToken)))
            throw new InvalidOperationException("The configured client was lost.");
    }
}
