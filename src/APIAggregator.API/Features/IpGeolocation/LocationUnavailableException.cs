namespace APIAggregator.API.Features.IpGeolocation;

/// <summary>
/// The geolocation API failed or returned no location for the IP address.
/// </summary>
public class LocationUnavailableException() : Exception("Could not determine location from IP.");
