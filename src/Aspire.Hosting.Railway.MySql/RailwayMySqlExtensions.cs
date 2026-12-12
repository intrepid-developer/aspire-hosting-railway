using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Railway;

namespace Aspire.Hosting;

/// <summary>Publishes official Aspire MySQL servers using the Railway template.</summary>
public static class RailwayMySqlExtensions
{
    /// <summary>The official Railway MySQL template code.</summary>
    public const string TemplateCode = "mysql";

    /// <summary>The private connection URI supplied by the template.</summary>
    public const string PrivateReferenceVariable = "MYSQL_URL";

    /// <summary>
    /// Uses Railway's MySQL template during deployment. Local runs keep
    /// the official Aspire server. Configure a compute region to override
    /// the project default on first creation.
    /// </summary>
    public static IResourceBuilder<MySqlServerResource> PublishAsRailwayMySql(
        this IResourceBuilder<MySqlServerResource> builder,
        Action<RailwayMySqlSettings>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var settings = new RailwayMySqlSettings();
        configure?.Invoke(settings);
        return RailwayDatabasePublisher.Publish(builder, TemplateCode, PrivateReferenceVariable, settings.Region);
    }
}
