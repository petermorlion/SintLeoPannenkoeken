namespace SintLeoPannenkoeken.Blazor.Models
{
    /// <summary>
    /// Een instelling in het systeem.
    /// </summary>
    public class Instelling
    {
        public Instelling() { }

        public Instelling(string key, string value)
        {
            Key = key;
            Value = value;
        }

        public int Id { get; set; }
        public string Key { get; set; }
        public string Value { get; set; }
    }
}
