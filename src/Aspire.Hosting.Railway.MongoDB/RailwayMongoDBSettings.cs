namespace Aspire.Hosting.Railway;

/// <summary>Railway deployment settings for an official Aspire MongoDB server.</summary>
public sealed class RailwayMongoDBSettings
{
    /// <summary>Optional compute region for the single volume-backed instance.</summary>
    public RailwayRegion? Region { get; set; }
}
