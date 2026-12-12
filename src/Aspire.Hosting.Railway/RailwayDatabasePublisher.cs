using Aspire.Hosting.ApplicationModel;

namespace Aspire.Hosting.Railway;

internal static class RailwayDatabasePublisher
{
    internal static IResourceBuilder<T> Publish<T>(
        IResourceBuilder<T> builder, string template, string variable, RailwayRegion? region)
        where T : IResourceWithConnectionString
    {
        builder.ApplicationBuilder.AddRailwayInfrastructureCore();
        var name = builder.Resource.Name;
        builder.WithAnnotation(new RailwayManagedServiceAnnotation(
            template, name, template, variable,
            region: region is { } value ? RailwayRegionMapper.ToRegionId(value) : null));

        if (builder.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            var expression = RailwayReferenceExpressions.PrivateServiceVariable(name, variable);
            builder.WithAnnotation(new ConnectionStringRedirectAnnotation(
                new RailwayReferenceConnectionStringResource(name, expression)));
        }

        return builder;
    }
}
