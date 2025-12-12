using FileAnalysisService.Data;
using FileAnalysisService.Models;
using FileAnalysisService.Services;
using FileAnalysisService.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var isDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
var defaultHost = isDocker ? "postgres" : "localhost";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString =
        $"Host={defaultHost};Port=5432;Database=analysisdb;Username=postgres;Password=mysecretpassword;";
}
else if (!isDocker && connectionString.Contains("Host=postgres", StringComparison.OrdinalIgnoreCase))
{
    connectionString = connectionString.Replace("Host=postgres", $"Host={defaultHost}", StringComparison.OrdinalIgnoreCase);
}

builder.Services.AddDbContext<AnalysisDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<IFileAnalysisService, FileAnalysisService.Services.FileAnalysisService>();
builder.Services.AddHttpClient();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AnalysisDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    const int maxAttempts = 10;
    const int delaySeconds = 2;
    var attempt = 0;
    while (true)
    {
        try
        {
            dbContext.Database.EnsureCreated();
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts - 1)
        {
            attempt++;
            logger.LogWarning(ex, "Database not ready, retrying in {Delay}s (attempt {Attempt}/{Max})", delaySeconds, attempt, maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
        }
    }
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseRouting();
app.UseAuthorization();
app.MapControllers();

var port = Environment.GetEnvironmentVariable("PORT") ?? "8081";
app.Urls.Add($"http://0.0.0.0:{port}");

app.Run();