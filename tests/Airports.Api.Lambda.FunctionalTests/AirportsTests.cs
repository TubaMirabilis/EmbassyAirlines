using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Shared.Contracts;

namespace Airports.Api.Lambda.FunctionalTests;

public class AirportsTests : BaseFunctionalTest
{
    public AirportsTests(FunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIcaoCodeIsEmpty()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("", "YVR", "Vancouver International Airport", "America/Vancouver");
        var error = "ICAO Code must consist of 4 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIcodeCodeIsTooLong()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto(LongString, "YVR", "Vancouver International Airport", "America/Vancouver");
        var error = "ICAO Code must consist of 4 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIcaoCodeIsInvalid()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("3/a.", "YVR", "Vancouver International Airport", "America/Vancouver");
        var error = "ICAO Code must consist of 4 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIataCodeIsEmpty()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "", "Vancouver International Airport", "America/Vancouver");
        var error = "IATA Code must consist of 3 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIataCodeIsTooLong()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", LongString, "Vancouver International Airport", "America/Vancouver");
        var error = "IATA Code must consist of 3 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenIataCodeIsInvalid()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "3/a", "Vancouver International Airport", "America/Vancouver");
        var error = "IATA Code must consist of 3 uppercase letters only.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenNameIsEmpty()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", "", "America/Vancouver");
        var error = "Name is required.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenNameIsTooLong()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", LongString, "America/Vancouver");
        var error = "Name must not exceed 100 characters in length.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenTimeZoneIdIsEmpty()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", "Vancouver International Airport", "");
        var error = "Time zone is required.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenTimeZoneIdIsTooLong()
    {
        // Arrange
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", "Vancouver International Airport", LongString);
        var error = "Time zone must not exceed 100 characters in length.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetById_Should_ReturnNotFound_WhenAirportDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        var error = $"Airport with ID {id} not found";

        // Act
        var uri = new Uri($"airports/{id}", UriKind.Relative);
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Update_Should_ReturnNotFound_WhenAirportDoesNotExist()
    {
        var id = Guid.NewGuid();
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", "Vancouver Intercontinental Airport", "America/Vancouver");
        var uri = new Uri($"airports/{id}", UriKind.Relative);
        var response = await HttpClient.PutAsJsonAsync(uri, request, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Airport with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Airport_Lifecycle_Should_Succeed()
    {
        // Create
        var request = new CreateOrUpdateAirportDto("CYVR", "YVR", "Vancouver International Airport", "America/Vancouver");
        var response = await HttpClient.PostAsJsonAsync("airports", request, TestContext.Current.CancellationToken);
        var airport = await DeserializeAsync<AirportDto>(response, TestContext.Current.CancellationToken);
        airport.Should().Match<AirportDto>(x =>
            x.Name == request.Name &&
            x.IataCode == request.IataCode &&
            x.TimeZoneId == request.TimeZoneId);

        // Update should return BadRequest when IcaoCode is empty
        var updateRequestWithEmptyIcao = new CreateOrUpdateAirportDto("", "YVR", "Vancouver Intercontinental Airport", "America/Vancouver");
        var resourceUri = new Uri($"airports/{airport.Id}", UriKind.Relative);
        var updateError = "ICAO Code must consist of 4 uppercase letters only.";
        var updateResponseWithEmptyIcao = await HttpClient.PutAsJsonAsync(resourceUri, updateRequestWithEmptyIcao, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(updateResponseWithEmptyIcao, HttpStatusCode.BadRequest, updateError, TestContext.Current.CancellationToken);

        // Update
        var updateRequest = new CreateOrUpdateAirportDto("CYVR", "YVR", "Vancouver Intercontinental Airport", "America/Vancouver");
        var expected = new AirportDto(airport.Id, updateRequest.Name, updateRequest.IcaoCode, updateRequest.IataCode, updateRequest.TimeZoneId);
        var updateResponse = await HttpClient.PutAsJsonAsync(resourceUri, updateRequest, TestContext.Current.CancellationToken);
        var updatedAirport = await DeserializeAsync<AirportDto>(updateResponse, TestContext.Current.CancellationToken);
        updatedAirport.Should().BeEquivalentTo(expected);
    }
}
