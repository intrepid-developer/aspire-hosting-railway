var builder = WebApplication.CreateBuilder(args);
if (int.TryParse(builder.Configuration["PORT"], out var port))
{
    builder.WebHost.UseUrls($"http://+:{port}");
}

builder.AddMySqlDataSource("mysql");
builder.AddMongoDBClient("mongo");
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapGet("/", () => "Check /health for MySQL and MongoDB connectivity.");
app.MapHealthChecks("/health");
app.Run();
