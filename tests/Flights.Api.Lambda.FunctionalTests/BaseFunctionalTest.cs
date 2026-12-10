using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Shared.HttpApiLambdaDefaults.Extensions;

namespace Flights.Api.Lambda.FunctionalTests;

public abstract class BaseFunctionalTest : IClassFixture<FunctionalTestWebAppFactory>
{
    protected BaseFunctionalTest(FunctionalTestWebAppFactory factory) => HttpClient = factory.CreateClient();
    protected HttpClient HttpClient { get; }
    protected static async Task AssertProblemDetailsAsync(HttpResponseMessage response,
                                                          HttpStatusCode expectedStatusCode,
                                                          string detail,
                                                          CancellationToken ct)
    {
        response.StatusCode.Should().Be(expectedStatusCode);
        var expected = expectedStatusCode.CreateExpectedProblemDetails(detail);
        var actual = await DeserializeAsync<ProblemDetails>(response, ct);
        actual.Should().BeEquivalentTo(expected, options => options.Excluding(p => p.Extensions));
    }
    protected static async Task AssertProblemDetailsWithDetailPrefixAsync(HttpResponseMessage response,
                                                                                       HttpStatusCode expectedStatusCode,
                                                                                       string expectedDetailPrefix,
                                                                                       CancellationToken ct)
    {
        response.StatusCode.Should().Be(expectedStatusCode);
        var expected = expectedStatusCode.CreateExpectedProblemDetails(expectedDetailPrefix);
        var actual = await DeserializeAsync<ProblemDetails>(response, ct);
        actual.Should().BeEquivalentTo(expected, options => options.Excluding(p => p.Extensions).Excluding(p => p.Detail));
        actual.Detail.Should().StartWith(expectedDetailPrefix);
    }
    protected static async Task<T> DeserializeAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        var result = await response.Content.ReadFromJsonAsync<T>(ct);
        if (result is null)
        {
            throw new JsonException($"Deserialisation of HTTP response content to type {typeof(T).FullName} returned null.");
        }
        return result;
    }
}
