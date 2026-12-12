using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Railway;

namespace Aspire.Hosting;

/// <summary>Publishes official Aspire MongoDB servers using the Railway template.</summary>
public static class RailwayMongoDBExtensions
{
    /// <summary>The official Railway MongoDB template code.</summary>
    public const string TemplateCode = "mongo";

    /// <summary>The private connection URI supplied by the template.</summary>
    public const string PrivateReferenceVariable = "MONGO_URL";

    /// <summary>
    /// Uses Railway's MongoDB template during deployment. Local runs keep
    /// the official Aspire server. Configure a compute region to override
    /// the project default on first creation.
    /// </summary>
    public static IResourceBuilder<MongoDBServerResource> PublishAsRailwayMongoDB(
        this IResourceBuilder<MongoDBServerResource> builder,
        Action<RailwayMongoDBSettings>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var settings = new RailwayMongoDBSettings();
        configure?.Invoke(settings);
        return RailwayDatabasePublisher.Publish(builder, TemplateCode, PrivateReferenceVariable, settings.Region);
    }
}
