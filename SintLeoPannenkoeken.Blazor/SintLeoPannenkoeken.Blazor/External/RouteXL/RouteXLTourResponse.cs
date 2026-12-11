using DocumentFormat.OpenXml.VariantTypes;
using DocumentFormat.OpenXml.Wordprocessing;
using System.Text.Json.Serialization;

namespace SintLeoPannenkoeken.Blazor.External.RouteXL
{
    public class RouteXLTourResponse
    {
        /// <summary>
        /// The optimized tour holding the fastest route. Waypoints are returned in an array in the optimized order. Start and finish are first and last locations from the input.
        /// Each waypoint returns the name as a string, the arrival time in minutes(integer) and the cumulative distance in kilometers(float).
        /// </summary>
        [JsonPropertyName("route")]
        public IDictionary<string, RouteXLRouteWaypoint> Route { get; init; } = new Dictionary<string, RouteXLRouteWaypoint>();
    }
}
