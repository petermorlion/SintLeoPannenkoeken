namespace SintLeoPannenkoeken.Blazor.Client.Pages
{
    /// <summary>
    /// Static class containing all Instellingen (settings) keys used in the application.
    /// Use these constants instead of string literals when accessing settings.
    /// </summary>
    public static class InstellingenKeys
    {
        /// <summary>
        /// Setting key for the base street designation (used for marking base streets).
        /// Value should be the ID of the street.
        /// </summary>
        public const string AanduidingBasisInStraten = "AanduidingBasisInStraten";

        /// <summary>
        /// Setting key for the default lid to use when an online order has an empty Lid field.
        /// Value should be the ID of the lid to use as default.
        /// </summary>
        public const string OnlineBestelling_GeenLid = "OnlineBestelling_GeenLid";

        /// <summary>
        /// Setting key for the maximum number of stops to send to RouteXL API.
        /// Value should be an integer.
        /// </summary>
        public const string RouteXL_MaxStops = "RouteXL_MaxStops";
    }
}
