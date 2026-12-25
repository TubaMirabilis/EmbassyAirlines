using NodaTime;
using Shared.Contracts;
using SmokeTests;

var baseAddress = args.Length > 0 ? args[0] : "https://embassyairlines.com/api/";
using var client = new HttpClient
{
    BaseAddress = new Uri(baseAddress)
};
await ServiceReadiness.EnsureReadyAsync(client, "airports");
var req1 = new CreateOrUpdateAirportDto("RKSI", "ICN", "Incheon International Airport", "Asia/Seoul");
var req2 = new CreateOrUpdateAirportDto("EHAM", "AMS", "Schiphol Airport", "Europe/Amsterdam");
var req3 = new CreateOrUpdateAirportDto("EGLL", "LHR", "Heathrow Airport", "Europe/London");
var airport1 = await AirportsSmokeTestActions.AttemptPostAsync(client, req1);
var airport2 = await AirportsSmokeTestActions.AttemptPostAsync(client, req2);
var airport3 = await AirportsSmokeTestActions.AttemptPostAsync(client, req3);
await ServiceReadiness.EnsureReadyAsync(client, "aircraft");
await AircraftSmokeTestActions.PrepareS3Async("Resources/Layouts/B78X.json", "seat-layouts/B78X.json");
var situation1 = new AircraftSituationDto("Parked", "RKSI");
var req4 = new CreateAircraftDto("HL8535", "B78X", 135500, 254011, 201848, 192777, 101522, situation1, TimeSpan.FromHours(0));
var aircraft1 = await AircraftSmokeTestActions.AttemptPostAsync(client, req4);
var situation2 = new AircraftSituationDto("Parked", "EGLL");
var req5 = new CreateAircraftDto("HL8536", "B78X", 135500, 254011, 201848, 192777, 101522, situation2, TimeSpan.FromHours(0));
var aircraft2 = await AircraftSmokeTestActions.AttemptPostAsync(client, req5);
await ServiceReadiness.EnsureReadyAsync(client, "flights");
var flight1 = await FlightsSmokeTestActions.ScheduleFlightAsync(client, new FlightSchedulingRequest
{
    Aircraft = aircraft1,
    ArrivalAirport = airport2,
    DepartureAirport = airport1,
    FlightDuration = Duration.FromHours(10).Plus(Duration.FromMinutes(30)),
    FlightNumberIata = "EB901",
    FlightNumberIcao = "EBY901"
});
var flight2 = await FlightsSmokeTestActions.ScheduleFlightAsync(client, new FlightSchedulingRequest
{
    Aircraft = aircraft2,
    ArrivalAirport = airport1,
    DepartureAirport = airport3,
    FlightDuration = Duration.FromHours(12).Plus(Duration.FromMinutes(13)),
    FlightNumberIata = "EB905",
    FlightNumberIcao = "EBY905"
});
await FlightsSmokeTestActions.AttemptPatchMilestoneAsync(client, flight1.Id, "OffBlock");
await FlightsSmokeTestActions.AttemptPatchMilestoneAsync(client, flight2.Id, "OffBlock");
await AircraftSmokeTestActions.EnsureStatusAsync(client, aircraft1.Id, "EnRoute");
await AircraftSmokeTestActions.EnsureStatusAsync(client, aircraft2.Id, "EnRoute");
