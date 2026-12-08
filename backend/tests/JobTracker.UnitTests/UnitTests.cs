using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Import;
using JobTracker.Application.Features.JobOffers;
using Xunit;

namespace JobTracker.UnitTests;

public class UrlNormalizerTests
{
    [Theory]
    [InlineData("https://example.com/jobs/123?utm_source=linkedin&fbclid=abc&id=9",
                "https://example.com/jobs/123?id=9")]
    [InlineData("https://Example.com/Jobs/123/", "https://example.com/Jobs/123")]
    [InlineData("https://example.com/jobs/1#section", "https://example.com/jobs/1")]
    public void Normalize_RemovesTrackingParams_AndNormalizes(string input, string expected)
    {
        Assert.Equal(expected, UrlNormalizer.Normalize(input));
    }

    [Fact]
    public void NormalizeText_LowercasesAndCollapsesSpaces()
    {
        Assert.Equal("senior c# developer", UrlNormalizer.NormalizeText("  Senior   C#   Developer "));
    }
}

public class DuplicateDetectorTests
{
    private static DuplicateDetector.Candidate C(
        string url = "https://portal.com/job/1", string app = "", string ext = "", string portal = "Portal",
        string title = "developer", string company = "acme", string? location = "Buenos Aires")
        => new(url, app, ext, portal, title, company, location);

    [Fact]
    public void SameNormalizedUrl_IsConfirmed()
    {
        Assert.Equal(DuplicateDetector.MatchKind.Confirmed, DuplicateDetector.Match(C(), C()));
    }

    [Fact]
    public void SameExternalIdAndPortal_IsConfirmed()
    {
        var existing = C(url: "https://portal.com/other/1", ext: "abc");
        var incoming = C(url: "https://portal.com/job/9", ext: "abc");
        Assert.Equal(DuplicateDetector.MatchKind.Confirmed, DuplicateDetector.Match(existing, incoming));
    }

    [Fact]
    public void SameTitleCompanyLocation_DifferentUrl_IsPossibleDuplicate()
    {
        var existing = C(url: "https://portal.com/job/1");
        var incoming = C(url: "https://other-portal.com/job/xyz");
        Assert.Equal(DuplicateDetector.MatchKind.Possible, DuplicateDetector.Match(existing, incoming));
    }

    [Fact]
    public void DifferentTitle_IsNone()
    {
        var existing = C(title: "developer");
        var incoming = C(title: "designer", url: "https://other.com/2");
        Assert.Equal(DuplicateDetector.MatchKind.None, DuplicateDetector.Match(existing, incoming));
    }
}

public class IngestValidationTests
{
    [Fact]
    public void Rejects_MissingTitle()
    {
        var dto = new JobOfferSubmissionDto { Company = "Acme", Portal = "P", OriginalUrl = "https://x.com/1" };
        Assert.NotNull(IngestService.ValidateSubmission(dto));
    }

    [Fact]
    public void Rejects_RelativeUrl()
    {
        var dto = new JobOfferSubmissionDto { Title = "T", Company = "C", Portal = "P", OriginalUrl = "/jobs/1" };
        Assert.NotNull(IngestService.ValidateSubmission(dto));
    }

    [Fact]
    public void Rejects_CompatibilityOutOfRange()
    {
        var dto = new JobOfferSubmissionDto { Title = "T", Company = "C", Portal = "P", OriginalUrl = "https://x.com/1", CompatibilityScore = 150 };
        Assert.NotNull(IngestService.ValidateSubmission(dto));
    }

    [Fact]
    public void Accepts_ValidSubmission()
    {
        var dto = new JobOfferSubmissionDto { Title = "Dev", Company = "C", Portal = "P", OriginalUrl = "https://x.com/1" };
        Assert.Null(IngestService.ValidateSubmission(dto));
    }
}

public class ImportJsonParserTests
{
    [Fact]
    public void Parses_RawArray()
    {
        var json = """[{"title":"Dev","company":"Acme","portal":"Portal","originalUrl":"https://x.com/1"}]""";
        var (records, errors) = ImportJsonParser.Parse(json);
        Assert.Empty(errors);
        Assert.Single(records);
        Assert.Equal("Dev", records[0].Title);
    }

    [Fact]
    public void Parses_BatchEnvelope()
    {
        var json = """{"externalExecutionId":"e1","offers":[{"title":"Dev","company":"Acme","portal":"P","originalUrl":"https://x.com/1"}]}""";
        var (records, errors) = ImportJsonParser.Parse(json);
        Assert.Empty(errors);
        Assert.Single(records);
    }

    [Fact]
    public void Rejects_InvalidJson()
    {
        var (records, errors) = ImportJsonParser.Parse("{not json");
        Assert.Empty(records);
        Assert.NotEmpty(errors);
    }
}

public class MediatorTests
{
    public record Ping(string Message) : IRequest<string>;

    public class PingHandler : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken ct) => Task.FromResult($"pong:{request.Message}");
    }

    [Fact]
    public async Task Mediator_Dispatches_ToRegisteredHandler()
    {
        var services = new ServiceCollection();
        services.AddMediator(typeof(MediatorTests).Assembly);
        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new Ping("hello"));
        Assert.Equal("pong:hello", result);
    }
}

public class ApiKeyServiceTests
{
    [Fact]
    public void GeneratedKeys_AreUnique_AndVerifiable()
    {
        var service = new JobTracker.Infrastructure.Services.ApiKeyService(
            new Microsoft.AspNetCore.Identity.PasswordHasher<object>());
        var (raw1, prefix1, hash1) = service.Generate();
        var (raw2, _, _) = service.Generate();

        Assert.NotEqual(raw1, raw2);
        Assert.StartsWith("jtk_", raw1);
        Assert.Equal(prefix1, raw1[..12]);
        Assert.True(service.Verify(raw1, hash1));
        Assert.False(service.Verify(raw2, hash1));
    }
}

public class TokenHashTests
{
    [Fact]
    public void TokenHash_IsDeterministicSha256()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "unit-test-signing-key-0123456789abcdef-0123456789abcdef",
                ["Jwt:AccessTokenMinutes"] = "15"
            }).Build();
        var service = new JobTracker.Infrastructure.Services.TokenService(config);
        var (token, expires) = service.GenerateAccessToken(Guid.NewGuid(), "a@b.com", Array.Empty<string>());
        Assert.NotEmpty(token);
        Assert.True(expires > DateTime.UtcNow);
        var h1 = service.HashToken(token);
        var h2 = service.HashToken(token);
        Assert.Equal(h1, h2);
        Assert.Equal(64, h1.Length);
    }
}
