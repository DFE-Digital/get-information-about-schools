using System;
using Edubase.Common.Config;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Edubase.Common;
using Edubase.Common.Spatial;
using Edubase.Services.Geo;
using Edubase.Services.IntegrationEndPoints;
using Edubase.Services.IntegrationEndPoints.AzureMaps;
using Edubase.Services.IntegrationEndPoints.AzureMaps.Models;
using Newtonsoft.Json;
using Polly;


public class AzureMapsService : IAzureMapsService
{
    private readonly IApplicationConfiguration _configuration;

    private readonly HttpClient _azureMapsClient;

    private const string AzureMapServiceTimeoutKey = "AzureMapService_Timeout";

    private readonly IAsyncPolicy<HttpResponseMessage> RetryPolicy;

    public AzureMapsService(HttpClient httpClient, IApplicationConfiguration configuration)
    {
        _azureMapsClient = httpClient;
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        RetryPolicy = PollyUtil.CreateRetryPolicy(
            PollyUtil.CsvSecondsToTimeSpans(configuration.Get("AzureMapService_RetryIntervals")),
            AzureMapServiceTimeoutKey, configuration);
    }

    public async Task<PlaceDto[]> SearchAsync(string text, bool isTypeahead,
        CancellationToken cancellationToken = default)
    {
        text = text.Clean();

        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<PlaceDto>();
        }

        var apiKey = _configuration.Get("AzureMapsApiKey");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("The AzureMapsApiKey configuration setting is required.");
        }

        using (var response = await RetryPolicy.ExecuteAsync(async () =>
               {
                   using (var request = new HttpRequestMessage(
                              HttpMethod.Get,
                              $"/search/address/json?api-version=1.0&countrySet=GB&typeahead={(isTypeahead ? "true" : "false")}&limit=10&query={text}&subscription-key={apiKey}"))
                   {
                       return await _azureMapsClient.SendAsync(
                           request,
                           HttpCompletionOption.ResponseHeadersRead,
                           cancellationToken);
                   }
               }))
        {
            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<PlaceDto>();
            }

            using (var stream = await response.Content.ReadAsStreamAsync())
            using (var sr = new StreamReader(stream))
            using (JsonReader reader = new JsonTextReader(sr))
            {
                var serializer = new JsonSerializer();
                var azureMapsResponse = serializer.Deserialize<AzureMapsSearchResponseDto>(reader);
                var results = azureMapsResponse.results
                    .Where(result => result.type != "Cross Street"
                                     && !(result.entityType != null &&
                                          result.entityType == "CountrySecondarySubdivision"))
                    .ToList();

                var municipalities = results.Where(x => x.entityType == "Municipality").ToList();
                var subMunicipalities = results.Where(x => x.entityType == "MunicipalitySubdivision").ToList();

                // If the response contains a "MunicipalitySubdivision" with the same name as a returned Municipality (town),
                // use the coordinates of that result for the position of the town and remove it from the result set.
                // This addresses an issue where a small number of towns have inaccurate coordinates associated with them.
                foreach (var municipality in municipalities)
                {
                    var child = subMunicipalities.FirstOrDefault(x =>
                        x.address.municipality == municipality.address.municipality
                        && x.address.municipalitySubdivision == municipality.address.municipality);
                    if (child == null)
                    {
                        continue;
                    }

                    municipality.position.lat = child.position.lat;
                    municipality.position.lon = child.position.lon;
                    results.Remove(child);
                }

                var parsedResults = results.Select(x =>
                    new PlaceDto(GetAddressDescription(x, text),
                        new LatLon(x.position.lat, x.position.lon))).ToArray();

                // If the search string is a postcode and none of the returned results contain the given post code, then return zero results, so that the search is deferred to OS places.
                if (text.IsUkPostCode())
                {
                    var postCode = text.Remove(" ").ToLower();
                    if (!parsedResults.Any(x =>
                            (x.Name ?? "").ToLower().Remove(" ").Contains("," + postCode.Remove(" "))))
                    {
                        return Array.Empty<PlaceDto>();
                    }
                }

                return parsedResults;
            }
        }
    }

    private string GetAddressDescription(Result locationResult, string text)
    {
        var output = "";

        if (locationResult.entityType != null && locationResult.entityType == "MunicipalitySubdivision")
        {
            output = $"{locationResult.address.municipalitySubdivision}, {locationResult.address.municipality}";
        }
        else
        {
            output = locationResult.address.freeformAddress;
        }

        // if a location shares multiple postcodes, azure does not include it within the normal freeformaddress. So we need to build the appropriate address.
        if (locationResult.address.postalCode != null &&
            !output.Contains(locationResult.address.postalCode.Split(',')[0]))
        {
            if (text.IsUkPostCode())
            {
                if (locationResult.address.extendedPostalCode.ToLower().Remove(" ")
                    .Contains(text.ToLower().Remove(" ")))
                {
                    output += $", {text.ToUpper()}";
                }
                else
                {
                    output += $", {locationResult.address.postalCode.Split(',')[0]}";
                }
            }
        }

        return $"{output}, {locationResult.address.countrySecondarySubdivision}";
    }
}

