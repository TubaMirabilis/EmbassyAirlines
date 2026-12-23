using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Shared.Contracts;

namespace Aircraft.Api.Lambda.FunctionalTests;

public class AircraftTests : BaseFunctionalTest
{
    public AircraftTests(FunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Create_Should_ReturnNotFound_WhenSeatLayoutDefinitionDoesNotExist()
    {
        // Arrange
        var situation = new AircraftSituationDto("Parked", "CYVR");
        var request = new CreateAircraftDto("C-FZTY", "B38M", 42045, 82190, 69308, 65952, 20826, situation, TimeSpan.FromHours(0));
        var error = "Seat layout definition for B38M not found";

        // Act
        var response = await HttpClient.PostAsJsonAsync("aircraft", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_Should_ReturnBadRequest_WhenRequestIsInvalid()
    {
        // Arrange
        var situation = new AircraftSituationDto("Parked", "CYVR");
        var request = new CreateAircraftDto("C-FJRO", "B78X", 135500, 0, 201848, 192777, 101522, situation, TimeSpan.FromHours(0));
        var error = "Maximum takeoff weight must be greater than zero.";

        // Act
        var response = await HttpClient.PostAsJsonAsync("aircraft", request, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetById_Should_ReturnNotFound_WhenAircraftDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        var error = $"Aircraft with ID {id} not found";

        // Act
        var uri = new Uri($"aircraft/{id}", UriKind.Relative);
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task List_Should_ReturnBadRequest_WhenFilteringByParkedAtAndEnRouteTo()
    {
        // Arrange
        var error = "Cannot filter by both parkedAt and enRouteTo simultaneously.";

        // Act
        var uri = new Uri("aircraft?parkedAt=CYVR&enRouteTo=CYYZ", UriKind.Relative);
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);

        // Assert
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, error, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Aircraft_Lifecycle_Should_Succeed()
    {
        // List should return empty list when no aircraft match
        var emptyListUri = new Uri("aircraft", UriKind.Relative);
        var emptyListResponse = await HttpClient.GetAsync(emptyListUri, TestContext.Current.CancellationToken);
        emptyListResponse.EnsureSuccessStatusCode();
        var emptyAircraftList = await DeserializeAsync<AircraftListDto>(emptyListResponse, TestContext.Current.CancellationToken);
        emptyAircraftList.Should().BeEquivalentTo(new AircraftListDto([], 1, 50, 0, false));

        // Create
        var situation = new AircraftSituationDto("Parked", "CYVR");
        var request = new CreateAircraftDto("C-FJRN", "B78X", 135500, 254011, 201848, 192777, 101522, situation, TimeSpan.FromHours(0));
        var aircraft = await CreateAircraftAsync(request, TestContext.Current.CancellationToken);
        aircraft.Should().Match<AircraftDto>(x =>
            x.TailNumber == request.TailNumber &&
            x.EquipmentCode == request.EquipmentCode &&
            x.DryOperatingWeight == request.DryOperatingWeight &&
            x.MaximumFuelWeight == request.MaximumFuelWeight &&
            x.MaximumLandingWeight == request.MaximumLandingWeight &&
            x.MaximumTakeoffWeight == request.MaximumTakeoffWeight &&
            x.MaximumZeroFuelWeight == request.MaximumZeroFuelWeight &&
            x.Situation == request.Situation &&
            x.Seats == 337);

        // Get by ID
        var getUri = new Uri($"aircraft/{aircraft.Id}", UriKind.Relative);
        var getResponse = await HttpClient.GetAsync(getUri, TestContext.Current.CancellationToken);
        getResponse.EnsureSuccessStatusCode();
        var retrievedAircraft = await DeserializeAsync<AircraftDto>(getResponse, TestContext.Current.CancellationToken);
        retrievedAircraft.Should().BeEquivalentTo(aircraft);

        // List flights should return empty list
        var emptyFlightListUri = new Uri($"aircraft/{aircraft.Id}/flights", UriKind.Relative);
        var emptyFlightListResponse = await HttpClient.GetAsync(emptyFlightListUri, TestContext.Current.CancellationToken);
        emptyFlightListResponse.EnsureSuccessStatusCode();
        var emptyFlightList = await DeserializeAsync<CompletedFlightListDto>(emptyFlightListResponse, TestContext.Current.CancellationToken);
        emptyFlightList.Should().BeEquivalentTo(new CompletedFlightListDto([], 1, 50, 0, false));

        // Create should return conflict when creating aircraft with same tail number
        var conflictError = $"Aircraft with tail number {request.TailNumber} already exists";
        var conflictResponse = await HttpClient.PostAsJsonAsync("aircraft", request, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(conflictResponse, HttpStatusCode.Conflict, conflictError, TestContext.Current.CancellationToken);

        // List
        var expected = new AircraftListDto([aircraft], 1, 50, 1, false);
        var listUri = new Uri("aircraft", UriKind.Relative);
        var listResponse = await HttpClient.GetAsync(listUri, TestContext.Current.CancellationToken);
        listResponse.EnsureSuccessStatusCode();
        var aircraftList = await DeserializeAsync<AircraftListDto>(listResponse, TestContext.Current.CancellationToken);
        aircraftList.Should().BeEquivalentTo(expected);

        // List filtered by parkedAt
        var listFilterUri = new Uri($"aircraft?parkedAt={request.Situation.AirportIcaoCode}", UriKind.Relative);
        var listFilterResponse = await HttpClient.GetAsync(listFilterUri, TestContext.Current.CancellationToken);
        listFilterResponse.EnsureSuccessStatusCode();
        var aircraftListFilter = await DeserializeAsync<AircraftListDto>(listFilterResponse, TestContext.Current.CancellationToken);
        aircraftListFilter.Should().BeEquivalentTo(expected);

        // List should return last page when requested page exceeds available pages
        var listExceedPageUri = new Uri("aircraft?page=2", UriKind.Relative);
        var listExceedPageResponse = await HttpClient.GetAsync(listExceedPageUri, TestContext.Current.CancellationToken);
        listExceedPageResponse.EnsureSuccessStatusCode();
        var aircraftListExceedPage = await DeserializeAsync<AircraftListDto>(listExceedPageResponse, TestContext.Current.CancellationToken);
        aircraftListExceedPage.Should().BeEquivalentTo(expected);

        // List filtered by enRouteTo
        var req2 = request with { TailNumber = "C-FJRO", Situation = new AircraftSituationDto("EnRoute", "CYYZ") };
        var aircraft2 = await CreateAircraftAsync(req2, TestContext.Current.CancellationToken);
        var expected2 = new AircraftListDto([aircraft2], 1, 50, 1, false);
        var listFilterUri2 = new Uri($"aircraft?enRouteTo={req2.Situation.AirportIcaoCode}", UriKind.Relative);
        var listFilterResponse2 = await HttpClient.GetAsync(listFilterUri2, TestContext.Current.CancellationToken);
        listFilterResponse2.EnsureSuccessStatusCode();
        var aircraftListFilter2 = await DeserializeAsync<AircraftListDto>(listFilterResponse2, TestContext.Current.CancellationToken);
        aircraftListFilter2.Should().BeEquivalentTo(expected2);
    }

    private async Task<AircraftDto> CreateAircraftAsync(CreateAircraftDto request, CancellationToken ct)
    {
        var response = await HttpClient.PostAsJsonAsync("aircraft", request, ct);
        return await DeserializeAsync<AircraftDto>(response, ct);
    }
}
