using System.Globalization;
using APIAggregator.API.Features.AirQuality;
using APIAggregator.API.Features.Weather;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace APIAggregator.API.Tests.Features;

public class CoordinateFormattingTests : IDisposable
{
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public CoordinateFormattingTests()
    {
        // Same decimal separator as Greek, without depending on the cultures installed on the machine
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        CultureInfo.CurrentCulture = culture;
    }

    public void Dispose() => CultureInfo.CurrentCulture = _originalCulture;

    [Fact]
    public void WeatherUrl_UsesDotInAnyCulture()
    {
        var client = new WeatherApiClient(
            new HttpClient(),
            Options.Create(new WeatherApiOptions { ApiKey = "key", BaseUrl = "https://test/" }),
            NullLogger<WeatherApiClient>.Instance);

        Assert.Contains("lat=37.98&lon=23.73", client.BuildWeatherUrl(37.98, 23.73));
    }

    [Fact]
    public void AirQualityUrl_UsesDotInAnyCulture()
    {
        var client = new AirQualityApiClient(
            new HttpClient(),
            Options.Create(new AirQualityApiOptions { ApiKey = "key", BaseUrl = "https://test/" }),
            NullLogger<AirQualityApiClient>.Instance);

        Assert.Contains("lat=37.98&lon=23.73", client.BuildAirQualityUrl(37.98, 23.73));
    }
}
